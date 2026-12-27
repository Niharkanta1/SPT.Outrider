using Outrider.Core;

namespace Outrider.Plugin;

/// <summary>One pause of a bot to reload and to treat its wounds, with the game's own medicine. The bot must stand still.</summary>
/// <param name="below">Body parts with less health than this are treated.</param>
/// <param name="mostHeals">Treatments before it is enough.</param>
internal sealed class Recovery(float now, float below, int mostHeals)
{
    private const float ReloadBelow = 0.7f;
    private const float HealRetry = 0.5f;

    /// <summary>Medicine taken out during a sprint can hang, so the bot first comes to rest.</summary>
    private const float RestBeforeHealing = 0.8f;
    private const float LongestStop = 2;
    private const int MostRefusals = 10;
    private readonly float _restedAt = now + RestBeforeHealing;
    private bool _reloaded;
    private bool _healing;
    private readonly HashSet<EBodyPart> _given = [];
    private EBodyPart _part;
    private int _refusals;
    private float _nextHeal;
    private BotHandle.Treatment? _before;

    public bool Reloaded { get; private set; }

    public int Heals { get; private set; }

    /// <summary>Treatments that raised the health or stopped a bleeding. A cancelled one looks finished too.</summary>
    public int Helped { get; private set; }

    /// <summary>Times the game did not start a treatment.</summary>
    public int Refused { get; private set; }

    /// <summary>First the weapon, which takes seconds, then the wounds.</summary>
    /// <returns>True when nothing is left to do.</returns>
    public bool Tick(BotHandle bot, float time)
    {
        bot.StopRunning();
        if (time < _restedAt || (bot.IsRunning() && time < _restedAt + LongestStop) || bot.IsReloading() || bot.IsHealing())
        {
            return false;
        }

        if (!_reloaded)
        {
            _reloaded = true;
            if (bot.TryReload(ReloadBelow))
            {
                Reloaded = true;
                return false;
            }
        }

        if (_healing)
        {
            _healing = false;
            Heals++;
            if (_before!.HelpedBy(bot.ReadTreatment(_before)))
            {
                Helped++;
            }
            else
            {
                // Somewhere else the medicine may still help.
                _given.Add(_part);
            }
        }

        if (time < _nextHeal)
        {
            return false;
        }

        // The game refuses for a moment after a sprint, so one failure means nothing.
        _nextHeal = time + HealRetry;
        bot.ShortenPause();
        (HealStep step, _part) = bot.NextTreatment(below, _given);
        if (Heals >= mostHeals || step == HealStep.Done || _refusals == MostRefusals)
        {
            return true;
        }

        if (step == HealStep.Wait)
        {
            return false;
        }

        _healing = bot.TryTreat(step, _part);
        if (_healing)
        {
            _refusals = 0;
            _before = bot.ReadTreatment();
        }
        else
        {
            _refusals++;
            Refused++;
        }

        return false;
    }
}
