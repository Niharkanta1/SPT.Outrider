using Outrider.Core;
using UnityEngine;

namespace Outrider.Plugin;

/// <summary>
/// A bot with a clear line of fire that only holds, walks or searches starts shooting, with the game's own action for that:
/// its aiming, spread and trigger control stay as they are.
/// </summary>
internal sealed class SnapBehaviour : ICombatBehaviour
{
    private readonly Dictionary<int, State> _states = [];

    public int Started { get; private set; }

    /// <summary>Times the bot really pulled the trigger.</summary>
    public int Fired { get; private set; }

    /// <summary>What the bots were doing instead of shooting.</summary>
    public Dictionary<string, int> Before { get; } = [];

    public Dictionary<string, int> Ends { get; } = [];

    public string? Wants(BotHandle bot, in BotSnapshot snapshot)
    {
        if (!_states.TryGetValue(bot.Id, out State? state))
        {
            _states.Add(bot.Id, state = new State());
        }

        if (!snapshot.EnemyVisible || !bot.HasClearShot())
        {
            state.ClearSince = null;
            return null;
        }

        state.ClearSince ??= snapshot.Time;
        if (snapshot.Protected || snapshot.Time < state.NextTry)
        {
            return null;
        }

        var chance = new ShotChance(snapshot.Time - state.ClearSince.Value, bot.SinceTrigger(), snapshot.UnderFire, bot.Personality.Courage / 100, snapshot.NativeDecision);
        if (!SnapRules.ShouldShoot(chance, bot.ReactionTime) || bot.IsHealing() || bot.IsReloading() || !bot.IsWeaponReady())
        {
            return null;
        }

        state.Before = snapshot.NativeDecision!;
        return "shoot at once";
    }

    public void Start(BotHandle bot, float now)
    {
        State state = _states[bot.Id];
        state.Active = true;
        state.Started = state.LastClear = now;
        state.Trigger = bot.LastTrigger();
        Started++;
        Before[state.Before] = Before.GetValueOrDefault(state.Before) + 1;
        bot.StopRunning();
        bot.Halt();
        bot.BeginShooting();
    }

    public string? Interruption(BotHandle bot, in BotSnapshot snapshot) =>
        !snapshot.HasEnemy ? "target gone"
        : bot.SinceHit() < 0.3f ? "hit"
        : null;

    public string? Tick(BotHandle bot, float now)
    {
        State state = _states[bot.Id];
        if (bot.HasClearShot())
        {
            state.LastClear = now;
        }

        return now - state.LastClear > SnapRules.LostFor ? "lost sight"
            : bot.IsReloading() ? "reload"
            : now - state.Started < SnapRules.Longest ? null
            : HasFired(state, bot) ? "shot"
            : "did not fire";
    }

    public void Stop(BotHandle bot, string reason, float now)
    {
        State state = _states[bot.Id];
        bot.EndShooting();
        Fired += HasFired(state, bot) ? 1 : 0;
        Close(state, reason);
        state.NextTry = now + (reason == "did not fire" ? SnapRules.PauseAfterFailure : SnapRules.Pause);
    }

    public void Forget(BotHandle bot, string reason, float now)
    {
        if (_states.Remove(bot.Id, out State? state))
        {
            Close(state, reason);
        }
    }

    private static bool HasFired(State state, BotHandle bot) => bot.LastTrigger() > state.Trigger;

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
        public float? ClearSince;
        public string Before = "";
        public bool Active;
        public float Started;
        public float LastClear;
        public float Trigger;
        public float NextTry;
    }
}
