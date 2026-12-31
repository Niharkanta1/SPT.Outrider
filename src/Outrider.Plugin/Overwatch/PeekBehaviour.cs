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
    private const float LookAgain = 2;
    private const float Eyes = 1.55f;
    private const float LowEyes = 0.95f;
    private const float LeanReach = 0.45f;

    /// <summary>The enemy may have moved a little, so a view that ends this close to the place still helps.</summary>
    private const float CloseEnough = 4;
    private readonly Dictionary<int, State> _states = [];

    public Dictionary<PeekKind, int> Started { get; } = [];

    /// <summary>Peeks during which the bot saw its enemy.</summary>
    public int Saw { get; private set; }

    /// <summary>Times no look out of the cover would have shown the enemy's place, or the bot saw it already.</summary>
    public int Useless { get; private set; }

    /// <summary>Peeks that brought the bot under fire.</summary>
    public int DrewFire { get; private set; }

    public string? Wants(BotHandle bot, in BotSnapshot snapshot)
    {
        if (!_states.TryGetValue(bot.Id, out State? state))
        {
            _states.Add(bot.Id, state = new State());
        }

        if (!snapshot.HasEnemy || snapshot.EnemyVisible || snapshot.UnderFire || snapshot.Moving || snapshot.Time < state.NextTry
            || PeekRules.IsBusy(snapshot.NativeDecision, bot.SinceTrigger()))
        {
            return null;
        }

        state.NextTry = snapshot.Time + CheckInterval;
        if (!bot.InCover() || bot.IsHealing() || bot.IsReloading() || bot.Health() < PeekRules.HealthNeeded
            || bot.ReadGuess(snapshot.Time) is not { } known
            || !PeekRules.IsTime(known.SinceOwn, known.SinceGroup)
            || snapshot.Position.DistanceTo(known.Believed) is < PeekRules.Nearest or > PeekRules.Farthest
            || bot.ReadCoverEdges() is not { } edges)
        {
            return null;
        }

        Vector3 place = BotHandle.ToUnity(known.Believed);
        bool aside = Sees(bot, place, edges.Side, Eyes);
        if (!aside && edges.Both && Sees(bot, place, -edges.Side, Eyes))
        {
            // The game names one side for each cover place, whatever side the enemy is on.
            edges.Side = -edges.Side;
            aside = true;
        }

        (bool side, bool low) = PeekRules.Useful((edges.Side != 0, edges.Low), Sees(bot, place, 0, edges.Low ? LowEyes : Eyes), aside, Sees(bot, place, 0, Eyes));
        if (PeekRules.Choose(bot.Personality, side, low, UnityEngine.Random.value) is not { } kind)
        {
            Useless++;
            state.NextTry = snapshot.Time + LookAgain;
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

    /// <param name="side">-1 left, 1 right, 0 upright.</param>
    private static bool Sees(BotHandle bot, Vector3 place, int side, float height)
    {
        Vector3 from = bot.Position();
        Vector3 line = place - from;
        from += (new Vector3(line.z, 0, -line.x).normalized * (side * LeanReach)) + (Vector3.up * height);
        Vector3 to = place + (Vector3.up * 1.2f);
        return !Physics.Linecast(from, to, out RaycastHit hit, LayersMaskController.HighPolyWithTerrainMask.value) || Vector3.Distance(hit.point, to) <= CloseEnough;
    }

    private sealed class State
    {
        public PeekKind Kind;
        public int Side;
        public PeekPlan? Plan;
        public bool? WasOut;
        public float NextTry;
    }
}
