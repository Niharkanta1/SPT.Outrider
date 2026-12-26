using Outrider.Core;

namespace Outrider.Plugin;

/// <summary>
/// A hurt bot on patrol stops, crouches and treats itself. The game does that only in and shortly after a fight,
/// so its patrolling bots walk on with open wounds, sometimes until they die.
/// </summary>
internal sealed class TendBehaviour : ICombatBehaviour
{
    private readonly Dictionary<int, State> _states = [];

    public int Started { get; private set; }

    /// <summary>Times at least one treatment helped.</summary>
    public int Helped { get; private set; }

    public Dictionary<string, int> Ends { get; } = [];

    public string? Wants(BotHandle bot, in BotSnapshot snapshot)
    {
        if (!_states.TryGetValue(bot.Id, out State? state))
        {
            _states.Add(bot.Id, state = new State());
        }

        if (snapshot.Time < state.NextTry || !NativeLayers.IsPatrol(snapshot.NativeLayer))
        {
            return null;
        }

        state.NextTry = snapshot.Time + TendRules.CheckEvery;
        return TendRules.ShouldStart(bot.Health(), bot.IsBleeding(), bot.SinceHit()) && !bot.IsHealing() && bot.NextTreatment() != HealStep.Done
            ? "treat its wounds"
            : null;
    }

    public void Start(BotHandle bot, float now)
    {
        State state = _states[bot.Id];
        state.Recovery = new Recovery(now);
        state.Since = now;
        Started++;
        bot.Halt();
        bot.SetHeight(0);
    }

    public string? Interruption(BotHandle bot, in BotSnapshot snapshot) =>
        snapshot.HasEnemy ? "met an enemy"
        : snapshot.UnderFire || bot.SinceHit() < 0.5f ? "hit"
        : null;

    public string? Tick(BotHandle bot, float now)
    {
        State state = _states[bot.Id];
        return state.Recovery!.Tick(bot, now) ? "done"
            : now - state.Since > TendRules.Longest ? "took too long"
            : null;
    }

    public void Stop(BotHandle bot, string reason, float now)
    {
        State state = _states[bot.Id];
        if (reason != "done")
        {
            bot.CancelHealing();
        }

        bot.StandUp();
        state.NextTry = now + (state.Recovery is { Helped: > 0 } ? TendRules.PauseAfterSuccess : TendRules.PauseAfterFailure);
        Close(state, reason);
    }

    public void Forget(BotHandle bot, string reason, float now)
    {
        if (_states.Remove(bot.Id, out State? state))
        {
            Close(state, reason);
        }
    }

    private void Close(State state, string reason)
    {
        if (state.Recovery is not { } recovery)
        {
            return;
        }

        Helped += recovery.Helped > 0 ? 1 : 0;
        Ends[reason] = Ends.GetValueOrDefault(reason) + 1;
        state.Recovery = null;
    }

    private sealed class State
    {
        public Recovery? Recovery;
        public float Since;
        public float NextTry;
    }
}
