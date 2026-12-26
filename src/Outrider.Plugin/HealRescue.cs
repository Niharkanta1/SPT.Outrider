using Outrider.Core;
using Outrider.Core.Recording;

namespace Outrider.Plugin;

/// <summary>
/// Frees bots from a treatment that was cancelled but never ended. The game cancels when a bot is hit. If the bot is still
/// putting its weapon away then, nothing reports the end: first aid blocks the bot for 30 s, surgery possibly for the rest of the raid.
/// </summary>
internal sealed class HealRescue(Action<BlackboxRecord> record)
{
    private readonly StuckWatch _watch = new();

    public int Rescued { get; private set; }

    /// <summary>Rescued bots that had no weapon ready, so they could not fight.</summary>
    public int Unarmed { get; private set; }

    /// <summary>About once a second for every bot.</summary>
    public void See(BotHandle bot, float now)
    {
        if (!_watch.IsStuck(bot.Id, bot.IsCancelledTreatmentRunning(), now))
        {
            return;
        }

        bool armed = bot.IsWeaponReady();
        bot.EndCancelledTreatment();
        Rescued++;
        Unarmed += armed ? 0 : 1;
        record(new NoteRecord(now, $"Bot {bot.Id}: ended a treatment that was cancelled but still running; weapon ready before: {armed}; still healing after: {bot.IsHealing()}"));
    }

    public void Remove(int bot) => _watch.Remove(bot);
}
