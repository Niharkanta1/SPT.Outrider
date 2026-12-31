using Outrider.Core;

namespace Outrider.Plugin;

/// <summary>
/// After a fight a hurt bot first treats all its wounds, before it loots, checks noises or goes on. The game does that only in and
/// shortly after a fight and only for some wounds, so its bots walk on hurt, sometimes until they die.
/// </summary>
internal sealed class TendBehaviour : ICombatBehaviour
{
    private const int MostHeals = 20;
    private const float Patience = 6;
    private const float TriesAgainAfter = 120;
    private readonly Dictionary<int, State> _states = [];

    public int Started { get; private set; }

    /// <summary>Times at least one treatment helped.</summary>
    public int Helped { get; private set; }

    public Dictionary<string, int> Ends { get; } = [];

    /// <summary>Times the game wanted to heal and did nothing, and how many of them Outrider treated itself.</summary>
    public (int Seen, int Treated) Stalls { get; private set; }

    /// <summary>Why, for the first few.</summary>
    public List<string> StallCauses { get; } = [];

    /// <summary>What the game looked at when it refused a treatment, for the first few.</summary>
    public List<string> Refusals { get; } = [];

    public string? Wants(BotHandle bot, in BotSnapshot snapshot)
    {
        if (!_states.TryGetValue(bot.Id, out State? state))
        {
            _states.Add(bot.Id, state = new State());
        }

        bool stalled = HasStalled(bot, state, snapshot);
        if (state.Useless > 0 && snapshot.Time - bot.SinceHit() > state.EndedAt)
        {
            // A new wound, so the last failures say nothing about it.
            state.Useless = 0;
            state.NextTry = 0;
        }

        if ((snapshot.Time < state.NextTry && !stalled) || !NativeLayers.CanWait(snapshot.NativeLayer))
        {
            return null;
        }

        state.NextTry = snapshot.Time + TendRules.CheckEvery;
        PartHealth[] parts = bot.ReadParts();
        float health = bot.Health();
        bool hurt = stalled || bot.IsBleeding() || (bot.GoesHome ? PartRules.IsBadlyHurt(parts, health) : PartRules.IsHurt(parts, health));
        if (!hurt || bot.IsHealing() || bot.NextTreatment(PartRules.Healed).Step == HealStep.Done)
        {
            return null;
        }

        bot.CareUntil = snapshot.Time + TendRules.OthersWait;
        return TendRules.IsQuiet(bot.SinceHit(), snapshot.Time - bot.LastEnemyAt) ? "treat its wounds" : null;
    }

    /// <returns>True when the game wants to heal, does not begin, and Outrider can do it instead.</returns>
    private bool HasStalled(BotHandle bot, State state, in BotSnapshot snapshot)
    {
        state.IdleSince = snapshot.NativeDecision == "heal" && !bot.IsHealing() ? state.IdleSince ?? snapshot.Time : null;
        if (state.IdleSince is not { } since || !TendRules.HasStalled(snapshot.Time - since, snapshot.Time - state.StalledAt))
        {
            return false;
        }

        bool again = snapshot.Time - state.StalledAt < TriesAgainAfter;
        bool treats = !again && bot.NextTreatment(PartRules.Healed).Step != HealStep.Done;
        if (!again)
        {
            state.StalledAt = snapshot.Time;
            Stalls = (Stalls.Seen + 1, Stalls.Treated + (treats ? 1 : 0));
            if (StallCauses.Count < 6)
            {
                StallCauses.Add(FormattableString.Invariant($"at {snapshot.Time:F0} s bot {bot.Id}: {bot.StallFlags()}"));
            }
        }

        if (!treats)
        {
            bot.DropHealWish();
        }

        return treats;
    }

    public void Start(BotHandle bot, float now)
    {
        State state = _states[bot.Id];
        state.Recovery = new Recovery(now, PartRules.Healed, MostHeals, Patience);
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
        bot.CareUntil = now + TendRules.OthersWait;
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
        bot.CareUntil = now;
        if (state.Recovery is { Refused: > 0 } && Refusals.Count < 5)
        {
            Refusals.Add($"bot {bot.Id}: {bot.SurgeryFlags()}");
        }

        state.EndedAt = now;
        bool helped = state.Recovery is { Helped: > 0 };
        state.Useless = helped ? 0 : reason == "done" ? state.Useless + 1 : state.Useless;
        state.NextTry = now + TendRules.PauseAfter(reason, helped, state.Useless);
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
        public int Useless;
        public float EndedAt;
        public float? IdleSince;
        public float StalledAt = float.MinValue;
    }
}
