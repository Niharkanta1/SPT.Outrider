using Outrider.Core;
using UnityEngine;

namespace Outrider.Plugin;

/// <summary>
/// Short bursts at the place where the enemy hides, while a friend goes round it, pushes, or gets away. The game knows such an action
/// but hardly ever uses it.
/// </summary>
internal sealed class SuppressBehaviour(IReadOnlyDictionary<int, BotHandle> bots) : ICombatBehaviour
{
    private const string Reason = "keep its head down";
    private const float CheckInterval = 0.5f;
    private const float AimedWithin = 5;
    private const float Chest = 1.2f;
    private readonly Dictionary<int, State> _states = [];

    public int Started { get; private set; }

    /// <summary>Of <see cref="Started"/>: the weapon really fired.</summary>
    public int Fired { get; private set; }

    public int Bursts { get; private set; }

    public Dictionary<string, int> Ends { get; } = [];

    public string? Wants(BotHandle bot, in BotSnapshot snapshot)
    {
        if (snapshot.EnemyVisible || snapshot.UnderFire)
        {
            return null;
        }

        if (!_states.TryGetValue(bot.Id, out State? state))
        {
            _states.Add(bot.Id, state = new State());
        }

        if (snapshot.Time < state.NextTry)
        {
            return null;
        }

        state.NextTry = snapshot.Time + CheckInterval;
        if (bot.GroupSize() < 2 || bot.ReadGuess(snapshot.Time) is not { } known
            || !SuppressRules.Suits(snapshot.Position.DistanceTo(known.Believed), known.SinceGroup, bot.MagazineShare())
            || bot.HasSniperRifle() || !bot.IsWeaponReady() || bot.IsHealing() || bot.IsReloading() || bot.IsThrowing()
            || _states.Values.Any(other => other.Active && other.Target == known.Enemy)
            || !IsFriendMoving(bot, known.Enemy)
            || Aim(bot) is null)
        {
            return null;
        }

        state.Target = known.Enemy;
        return Reason;
    }

    public void Start(BotHandle bot, float now)
    {
        State state = _states[bot.Id];
        Started++;
        state.Active = true;
        state.Until = now + SuppressRules.Lasts;
        state.BurstUntil = 0;
        state.NextBurst = 0;
        state.Trigger = bot.LastTrigger();
        bot.StopRunning();
        bot.Halt();
    }

    public string? Interruption(BotHandle bot, in BotSnapshot snapshot) =>
        !snapshot.HasEnemy ? "target gone"
        : snapshot.EnemyVisible ? "saw the target"
        : snapshot.UnderFire || bot.SinceHit() < 0.3f ? "under fire"
        : bot.TargetId() != _states[bot.Id].Target ? "another target"
        : null;

    public string? Tick(BotHandle bot, float now)
    {
        State state = _states[bot.Id];
        if (now >= state.Until || bot.MagazineShare() < SuppressRules.StopsAt)
        {
            return "done";
        }

        // Again each time, because a friend may walk into the line.
        if (Aim(bot) is not { } aim)
        {
            Release(bot, state, now);
            return "no line";
        }

        bot.LookAt(aim);
        if (state.BurstUntil > 0)
        {
            if (now >= state.BurstUntil)
            {
                Release(bot, state, now);
                return null;
            }
        }
        else if (now < state.NextBurst || Vector3.Angle(bot.LookDirection(), aim - bot.HeadPoint()) > AimedWithin)
        {
            return null;
        }
        else
        {
            state.BurstUntil = now + SuppressRules.BurstTime;
            Bursts++;
        }

        bot.PullTrigger();
        return null;
    }

    public void Stop(BotHandle bot, string reason, float now)
    {
        State state = _states[bot.Id];
        if (reason != "saw the target")
        {
            Release(bot, state, now);
        }

        Fired += bot.LastTrigger() > state.Trigger ? 1 : 0;
        state.NextTry = now + SuppressRules.Pause;
        Close(state, reason);
    }

    public void Forget(BotHandle bot, string reason, float now)
    {
        if (_states.Remove(bot.Id, out State? state))
        {
            Close(state, reason);
        }
    }

    private static void Release(BotHandle bot, State state, float now)
    {
        if (state.BurstUntil > 0)
        {
            bot.ReleaseTrigger();
            state.BurstUntil = 0;
            state.NextBurst = now + SuppressRules.BurstPause;
        }
    }

    /// <summary>Where the enemy hides, or null when the bullets would end far from it or in a friend.</summary>
    private Vector3? Aim(BotHandle bot)
    {
        if (bot.Guess() is not { } guess)
        {
            return null;
        }

        Vector3 aim = guess.Place + (Vector3.up * Chest);
        Vector3 eyes = bot.HeadPoint();
        Vector3 line = aim - eyes;
        if (line.magnitude <= SuppressRules.WallWithin)
        {
            return null;
        }

        Vector3 before = eyes + (line.normalized * (line.magnitude - SuppressRules.WallWithin));
        if (Walls.Block(eyes, before) || AngleBehaviour.IsFriendBetween(bots, bot, eyes, aim))
        {
            return null;
        }

        return aim;
    }

    private bool IsFriendMoving(BotHandle bot, int enemy)
    {
        foreach (BotHandle other in bots.Values)
        {
            if (other != bot && other.IsAlive() && bot.IsWith(other) && SuppressRules.NeedsHelp(other.Mind.Lease?.Reason) && other.TargetId() == enemy
                && Vector3.Distance(other.Position(), bot.Position()) <= SuppressRules.FriendWithin)
            {
                return true;
            }
        }

        return false;
    }

    private void Close(State state, string reason)
    {
        if (state.Active)
        {
            state.Active = false;
            Ends[reason] = Ends.GetValueOrDefault(reason) + 1;
        }
    }

    private sealed class State
    {
        public bool Active;
        public int Target;
        public float Until;
        public float BurstUntil;
        public float NextBurst;
        public float NextTry;
        public float Trigger;
    }
}
