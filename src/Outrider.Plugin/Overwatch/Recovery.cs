using Outrider.Core;

namespace Outrider.Plugin;

/// <summary>One pause of a bot to reload and to treat its wounds, with the game's own medicine. The bot must stand still.</summary>
/// <param name="below">Body parts with less health than this are treated.</param>
/// <param name="mostHeals">Treatments before it is enough.</param>
/// <param name="patience">Seconds to ask again when the game suddenly has nothing to treat: its medicine works on for a moment
/// after a treatment and refuses new ones until then.</param>
/// <param name="hides">A badly hurt bot stays hidden until the fight is over and its surgery can begin.</param>
/// <param name="inject">In a fight: takes an injector if the bot has one and says whether it began.</param>
internal sealed class Recovery(float now, float below, int mostHeals, float patience, Func<BotHandle, float, bool>? inject = null, bool hides = false)
{
    private const float ReloadBelow = 0.7f;
    private const float HealRetry = 0.5f;

    /// <summary>Medicine taken out during a sprint can hang, so the bot first comes to rest.</summary>
    private const float RestBeforeHealing = 0.8f;
    private const float LongestStop = 2;
    private const int MostRefusals = 10;

    /// <summary>The health can rise a moment after the treatment has ended.</summary>
    private const float LateEffect = 2.5f;
    private const int TriesPerPart = 2;
    private readonly Dictionary<EBodyPart, int> _useless = [];
    private float? _judgeAt;
    private float? _nothingSince;
    private readonly float _restedAt = now + RestBeforeHealing;
    private bool _reloaded;
    private bool _healing;
    private bool _injected;
    private const float TooHurtToFight = 0.6f;
    private readonly HashSet<EBodyPart> _given = [];
    private EBodyPart _part;
    private int _refusals;
    private float _nextHeal;
    private BotHandle.Treatment? _before;

    public bool Reloaded { get; private set; }

    /// <summary>Stayed hidden only because surgery was not possible yet.</summary>
    public bool Waited { get; private set; }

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

        if (inject is not null && !_injected)
        {
            // Before the slow treatments: it works on while the bot already fights again.
            _injected = true;
            if (bot.HasDestroyedPart() && inject(bot, time))
            {
                return false;
            }
        }

        if (_healing)
        {
            bool helped = _before!.HelpedBy(bot.ReadTreatment(_before));
            _judgeAt ??= time + LateEffect;
            if (!helped && time < _judgeAt)
            {
                return false;
            }

            _healing = false;
            _judgeAt = null;
            Heals++;
            if (helped)
            {
                Helped++;
            }
            else if ((_useless[_part] = _useless.GetValueOrDefault(_part) + 1) >= TriesPerPart)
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
        if (Heals >= mostHeals || _refusals == MostRefusals)
        {
            return true;
        }

        if (step == HealStep.Done)
        {
            if (hides && bot.SurgeryWaits && bot.Health() < TooHurtToFight)
            {
                Waited = true;
                return false;
            }

            _nothingSince ??= time;
            return !PartRules.IsHurt(bot.ReadParts(), bot.Health()) || time - _nothingSince >= patience;
        }

        _nothingSince = null;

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
