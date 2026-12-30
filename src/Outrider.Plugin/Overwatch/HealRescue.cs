using Outrider.Core;
using Outrider.Core.Recording;

namespace Outrider.Plugin;

/// <summary>
/// Frees bots from a treatment that never ends. The game cancels when a bot is hit. If the bot is still putting its weapon away
/// then, nothing reports the end: first aid blocks the bot for 30 s, surgery possibly for the rest of the raid.
/// First aid and surgery can also hang without a cancel, when the bot's hands were busy as it began.
/// </summary>
internal sealed class HealRescue(Action<BlackboxRecord> record)
{
    private readonly StuckWatch _watch = new(StuckWatch.CancelPatience);
    private readonly StuckWatch _slow = new(StuckWatch.FirstAidPatience);
    private readonly StuckWatch _surgery = new(StuckWatch.SurgeryPatience);

    private readonly HashSet<int> _waiting = [];
    private readonly HashSet<int> _fighting = [];

    public int Rescued { get; private set; }

    /// <summary>Cancelled treatments that were over but still counted as healing.</summary>
    public int Forgotten { get; private set; }

    /// <summary>Rescued bots that had no weapon ready, so they could not fight.</summary>
    public int Unarmed { get; private set; }

    /// <summary>Surgeries that went on without an end.</summary>
    public int Hung { get; private set; }

    /// <summary>Times a surgery had to wait until the hands were free. Begun too early, it is wasted.</summary>
    public int Waited { get; private set; }

    /// <summary>Times a surgery had to wait because an enemy was close a moment ago.</summary>
    public int WaitedForFight { get; private set; }

    /// <summary>About ten times a second for every bot.</summary>
    public void SeeHands(BotHandle bot, float now)
    {
        (bool hands, bool fight) = bot.WatchHands(now);
        Waited += Begins(_waiting, hands) ? 1 : 0;
        WaitedForFight += Begins(_fighting, fight) ? 1 : 0;

        bool Begins(HashSet<int> bots, bool waits) => waits ? bots.Add(bot.Id) : bots.Remove(bot.Id) && false;
    }

    /// <summary>About once a second for every bot.</summary>
    public void See(BotHandle bot, float now)
    {
        if (bot.ClearForgottenHealing())
        {
            Forgotten++;
            record(new NoteRecord(now, $"Bot {bot.Id}: the game still counted a cancelled first aid as healing; cleared"));
        }

        bool cancelled = _watch.IsStuck(bot.Id, bot.IsCancelledTreatmentRunning(), now);
        bool slow = _slow.IsStuck(bot.Id, bot.IsFirstAidRunning(), now);
        bool surgery = _surgery.IsStuck(bot.Id, bot.IsSurgeryRunning(), now);
        if (!cancelled && !slow && !surgery)
        {
            return;
        }

        bool armed = bot.IsWeaponReady();
        string flags = bot.TreatmentFlags();
        if (cancelled)
        {
            bot.EndCancelledTreatment();
        }
        else if (surgery)
        {
            bot.EndSurgery();
        }
        else
        {
            bot.EndFirstAid();
        }

        Rescued++;
        Hung += surgery && !cancelled ? 1 : 0;
        Unarmed += armed ? 0 : 1;
        record(new NoteRecord(now, $"Bot {bot.Id}: ended a treatment that {(cancelled ? "was cancelled but still running" : "took too long")} ({flags}); weapon ready before: {armed}; still healing after: {bot.IsHealing()}"));
    }

    public void Remove(int bot)
    {
        _watch.Remove(bot);
        _slow.Remove(bot);
        _surgery.Remove(bot);
        _waiting.Remove(bot);
        _fighting.Remove(bot);
    }
}
