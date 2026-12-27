using Outrider.Core;
using Outrider.Core.Recording;

namespace Outrider.Plugin;

/// <summary>
/// Makes bots fight on with a light wound while an enemy is in sight or shoots at them. Every behaviour of the game asks the same
/// question before first aid: is the pause since the last one over? So a longer pause is enough. Serious wounds are treated as before.
/// </summary>
internal sealed class WoundWatch(Action<BlackboxRecord> record)
{
    private readonly Dictionary<int, State> _states = [];

    /// <summary>Fights in which a bot had a light wound that it left alone.</summary>
    public int Postponed { get; private set; }

    /// <summary>Treatments of light wounds ended because an enemy showed up.</summary>
    public int Stopped { get; private set; }

    /// <summary>About ten times a second for every bot.</summary>
    public void See(BotHandle bot, float now)
    {
        _states.TryGetValue(bot.Id, out State? state);
        bool healing = bot.IsFirstAidUsed();
        if (state is null)
        {
            if (!healing && !bot.HasEnemy())
            {
                return;
            }

            _states.Add(bot.Id, state = new State());
        }

        state.HealingSince = healing ? state.HealingSince ?? now : null;

        // Modules that hold a bot decide themselves when it treats itself and when it stops.
        if (bot.Held || !bot.IsInSightOfEnemy())
        {
            if (bot.Held)
            {
                LiftPause(bot, state);
            }

            return;
        }

        if (healing)
        {
            Stop(bot, state, now);
            return;
        }

        if (now >= state.NextCheck)
        {
            state.NextCheck = now + WoundRules.CheckEvery;
            bot.FindWounds();
        }

        if (!bot.HasWound())
        {
            return;
        }

        if (!WoundRules.CanWait(bot.ReadWounds()))
        {
            LiftPause(bot, state);
            return;
        }

        if (now - state.LastPause > WoundRules.WaitAfterFight)
        {
            Postponed++;
        }

        state.LastPause = now;
        state.Pause = bot.ForbidFirstAid(WoundRules.WaitAfterFight) ?? state.Pause;
    }

    public void Remove(int bot) => _states.Remove(bot);

    private void Stop(BotHandle bot, State state, float now)
    {
        float running = now - (state.HealingSince ?? now);
        if (state.StoppedAt == state.HealingSince || !WoundRules.ShouldStop(bot.ReadWounds(), running))
        {
            return;
        }

        state.StoppedAt = state.HealingSince;
        Stopped++;
        bot.CancelHealing();
        record(new NoteRecord(now, FormattableString.Invariant($"Bot {bot.Id}: stopped treating a light wound after {running:F1} s, because of an enemy; health {bot.Health() * 100:F0} %")));
    }

    /// <summary>The wound became serious, or a module takes over: only the game's own pause counts.</summary>
    private static void LiftPause(BotHandle bot, State state)
    {
        if (state.Pause is { } pause)
        {
            bot.AllowFirstAid(pause);
            state.Pause = null;
        }
    }

    private sealed class State
    {
        public float? HealingSince;
        public float? StoppedAt;
        public float NextCheck;
        public float LastPause = float.MinValue;

        /// <summary>The time set by us, and the one that the game had set.</summary>
        public (float Ours, float Game)? Pause;
    }
}
