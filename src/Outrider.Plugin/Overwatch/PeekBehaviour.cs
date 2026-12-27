using Outrider.Core;
using UnityEngine;

namespace Outrider.Plugin;

/// <summary>
/// A bot in cover that lost sight of its enemy looks out: slowly, quickly, several times, or over the top.
/// As soon as it sees the enemy, the game's own combat goes on. The sides come from the game's cover places.
/// </summary>
internal sealed class PeekBehaviour : ICombatBehaviour
{
    private const float CheckInterval = 0.5f;
    private readonly Dictionary<int, State> _states = [];

    public Dictionary<PeekKind, int> Started { get; } = [];

    /// <summary>Peeks during which the bot saw its enemy.</summary>
    public int Saw { get; private set; }

    /// <summary>Peeks that brought the bot under fire.</summary>
    public int DrewFire { get; private set; }

    public string? Wants(BotHandle bot, in BotSnapshot snapshot)
    {
        if (!_states.TryGetValue(bot.Id, out State? state))
        {
            _states.Add(bot.Id, state = new State());
        }

        if (!snapshot.HasEnemy || snapshot.EnemyVisible || snapshot.UnderFire || snapshot.Moving || snapshot.Time < state.NextTry
            || SearchRules.IsBusy(snapshot.NativeDecision))
        {
            return null;
        }

        state.NextTry = snapshot.Time + CheckInterval;
        if (!bot.InCover() || bot.IsHealing() || bot.IsReloading() || bot.Health() < PeekRules.HealthNeeded
            || bot.ReadKnowledge(snapshot.Time) is not { } known
            || known.SinceGroup is < PeekRules.SoonestAfterLoss or > PeekRules.LatestAfterLoss
            || snapshot.Position.DistanceTo(known.Believed) is < PeekRules.Nearest or > PeekRules.Farthest
            || bot.ReadCoverEdges() is not { } edges
            || PeekRules.Choose(bot.Personality, edges.Side != 0, edges.Low, UnityEngine.Random.value) is not { } kind)
        {
            return null;
        }

        state.Kind = kind;
        state.Side = edges.Side;
        return "peek";
    }

    public void Start(BotHandle bot, float now)
    {
        State state = _states[bot.Id];
        state.Plan = new PeekPlan(state.Kind, now);
        state.WasOut = null;
        Started[state.Kind] = Started.GetValueOrDefault(state.Kind) + 1;
        bot.LookAtTarget();
    }

    public string? Interruption(BotHandle bot, in BotSnapshot snapshot) =>
        snapshot.EnemyVisible ? "saw the target"
        : snapshot.UnderFire ? "under fire"
        : !snapshot.HasEnemy ? "target gone"
        : null;

    public string? Tick(BotHandle bot, float now)
    {
        State state = _states[bot.Id];
        bool? isOut = state.Plan!.IsOut(now);
        if (isOut is { } yes && yes != state.WasOut)
        {
            state.WasOut = yes;
            if (state.Kind == PeekKind.Over)
            {
                bot.SetHeight(yes ? 1 : 0);
            }
            else
            {
                bot.Lean(yes ? state.Side : 0);
            }
        }

        bot.LookAtTarget();
        return isOut is null ? "peeked" : null;
    }

    public void Stop(BotHandle bot, string reason, float now)
    {
        State state = _states[bot.Id];
        Saw += reason == "saw the target" ? 1 : 0;
        DrewFire += reason == "under fire" ? 1 : 0;
        if (reason != "saw the target")
        {
            // Out of cover it could shoot at once, so only a bot without a target goes back in.
            bot.Lean(0);
            if (state.Kind == PeekKind.Over)
            {
                bot.SetHeight(0);
            }
        }
        else if (state.Kind != PeekKind.Over)
        {
            bot.LeanBriefly(state.Side);
        }

        state.Plan = null;
        state.NextTry = now + PeekRules.Pause(bot.Personality, UnityEngine.Random.value);
    }

    public void Forget(BotHandle bot, string reason, float now) => _states.Remove(bot.Id);

    private sealed class State
    {
        public PeekKind Kind;
        public int Side;
        public PeekPlan? Plan;
        public bool? WasOut;
        public float NextTry;
    }
}
