using Outrider.Core;
using Outrider.Core.Recording;
using UnityEngine;
using UnityEngine.AI;

namespace Outrider.Plugin;

/// <summary>
/// While one member of a group keeps an enemy busy, another one goes round the side. It knows only what the game's senses and the
/// group told it, never where the enemy really is.
/// </summary>
internal sealed class FlankBehaviour(Navigator navigator, FirstShot shots, IReadOnlyDictionary<int, BotHandle> bots) : ICombatBehaviour
{
    public const string Reason = "go round the side";
    private const float CheckInterval = 1;
    private const float SampleRadius = 3;
    private const float HelperWithin = 80;
    private static readonly FlankSettings Settings = new();
    private readonly Dictionary<int, State> _states = [];
    private readonly NavMeshPath _path = new();

    public int Started { get; private set; }

    /// <summary>Got to the side, or saw the enemy on the way.</summary>
    public int Good { get; private set; }

    public Dictionary<string, int> Ends { get; } = [];

    /// <summary>How the last one of each bot ended.</summary>
    public Dictionary<int, string> LastEnd { get; } = [];

    public string? Wants(BotHandle bot, in BotSnapshot snapshot)
    {
        if (bot.Squad is not { } squad || squad.Tactics < Settings.LeastTactics || snapshot.EnemyVisible || snapshot.UnderFire || SearchRules.IsBusy(snapshot.NativeDecision))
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
        if (bot.ReadKnowledge(snapshot.Time) is not { } known
            || !FlankRules.Suits(snapshot.Position.DistanceTo(known.Believed), bot.Health(), squad.Tactics, Settings)
            || known.Believed.DistanceTo(bot.Home) > bot.SearchLimit
            || _states.Values.Any(other => other.Active && other.Target == known.Enemy)
            || FindHelper(bot, known, snapshot.Time) is not { } helper)
        {
            return null;
        }

        if (state.Target != known.Enemy || state.Places.Count == 0)
        {
            // One decision per chance. A clever group takes most of them.
            state.Target = known.Enemy;
            state.Places.Clear();
            if (UnityEngine.Random.value * 100 >= squad.Tactics)
            {
                state.NextTry = snapshot.Time + Settings.Pause;
                return null;
            }

            foreach (Vec3 place in FlankRules.Places(snapshot.Position, BotHandle.ToCore(helper.Position()), known.Believed, UnityEngine.Random.value))
            {
                state.Places.Enqueue(place);
            }
        }

        // One path search per check, because each costs time.
        while (state.Places.TryDequeue(out Vec3 next))
        {
            if (!NavMesh.SamplePosition(BotHandle.ToUnity(next), out NavMeshHit ground, SampleRadius, NavMesh.AllAreas))
            {
                continue;
            }

            if (IsGood(bot, ground.position, known.Believed))
            {
                state.Goal = ground.position;
                state.Enemy = known.Believed;
                state.Helper = helper;
                state.Places.Clear();
                return Reason;
            }

            break;
        }

        state.NextTry = snapshot.Time + (state.Places.Count > 0 ? CheckInterval : Settings.Pause);
        return null;
    }

    public void Start(BotHandle bot, float now)
    {
        State state = _states[bot.Id];
        Started++;
        state.Active = true;
        state.Until = now + Settings.LongestTime;
        state.LookUntil = null;
        state.GunUp = false;
        bot.StandUp();

        // Ghosts do not announce themselves by running.
        navigator.Go(bot, state.Goal, now, run: bot.Squad?.Style != SquadStyle.Ghosts);
        if (UnityEngine.Random.value * 100 < bot.Squad?.Talk)
        {
            state.Helper?.Speak(EPhraseTrigger.Covering);
            bot.Speak(EPhraseTrigger.Going);
        }
    }

    public string? Interruption(BotHandle bot, in BotSnapshot snapshot) =>
        shots.Take(bot, _states[bot.Id].GunUp, snapshot.Time) ? null
        : snapshot.EnemyVisible ? "saw the target"
        : snapshot.UnderFire ? "under fire"
        : !snapshot.HasEnemy ? "target gone"
        : bot.TargetId() != _states[bot.Id].Target ? "another target"
        : null;

    public string? Tick(BotHandle bot, float now)
    {
        State state = _states[bot.Id];
        if (shots.Take(bot, state.GunUp, now))
        {
            return shots.Tick(bot, now) ? null : "saw the target";
        }

        if (state.LookUntil is { } until)
        {
            return now >= until ? "in position" : null;
        }

        if (now >= state.Until)
        {
            return "took too long";
        }

        JourneyResult trip = navigator.Follow(bot, now).Result;
        if (trip == JourneyResult.Pending)
        {
            state.GunUp = shots.WatchTheWay(bot, navigator, state.Enemy, state.GunUp, now);
            return null;
        }

        if (trip != JourneyResult.Arrived)
        {
            return "no way there";
        }

        bot.LookTo(BotHandle.ToUnity(state.Enemy) - bot.Position());
        state.LookUntil = now + Settings.LookTime;
        state.GunUp = true;
        return null;
    }

    public void Stop(BotHandle bot, string reason, float now)
    {
        State state = _states[bot.Id];
        shots.Stop(bot);
        End(bot, state, reason);
        state.NextTry = now + Settings.Pause;
        bot.StopRunning();
    }

    public void Forget(BotHandle bot, string reason, float now)
    {
        shots.Forget(bot);
        if (_states.Remove(bot.Id, out State? state) && state.Active)
        {
            End(bot, state, reason);
        }
    }

    private void End(BotHandle bot, State state, string reason)
    {
        state.Active = false;
        state.Helper = null;
        Ends[reason] = Ends.GetValueOrDefault(reason) + 1;
        LastEnd[bot.Id] = reason;
        Good += reason is "in position" or "saw the target" ? 1 : 0;
    }

    private bool IsGood(BotHandle bot, Vector3 goal, Vec3 enemy) =>
        NavMesh.CalculatePath(bot.Position(), goal, NavMesh.AllAreas, _path) && _path.status == NavMeshPathStatus.PathComplete
        && FlankRules.IsGoodWay(_path.corners.Select(BotHandle.ToCore).ToArray(), enemy, Settings);

    /// <summary>Somebody of the same group who sees the enemy, or did a moment ago.</summary>
    private BotHandle? FindHelper(BotHandle bot, KnowledgeRecord known, float now)
    {
        foreach (BotHandle other in bots.Values)
        {
            if (other.Id != bot.Id && other.Group == bot.Group && other.IsAlive() && bot.IsWith(other) && other.TargetId() == known.Enemy
                && Vector3.Distance(bot.Position(), other.Position()) <= HelperWithin
                && (other.SeesEnemy() || other.ReadKnowledge(now) is { SeenItself: true } own && own.SinceOwn <= Settings.NewsWithin))
            {
                return other;
            }
        }

        return null;
    }

    private sealed class State
    {
        public bool Active;
        public int Target;
        public Vector3 Goal;
        public Vec3 Enemy;
        public BotHandle? Helper;
        public Queue<Vec3> Places { get; } = new();
        public float Until;
        public float? LookUntil;

        /// <summary>It walks with the gun on the enemy's place instead of running.</summary>
        public bool GunUp;
        public float NextTry;
    }
}
