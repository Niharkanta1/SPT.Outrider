using Outrider.Core;
using Outrider.Core.Recording;
using UnityEngine;
using UnityEngine.AI;

namespace Outrider.Plugin;

/// <summary>
/// Ends duels that lead nowhere: a bot that has fought the same enemy from the same place for a while, without a hit on either side,
/// goes somewhere else. Bold bots go round the enemy, careful ones aside or back.
/// </summary>
internal sealed class StandoffBehaviour(Navigator navigator) : ICombatBehaviour
{
    public const string Reason = "leave a useless place";
    private const float CheckInterval = 1;
    private const float SampleRadius = 3;
    private static readonly StandoffSettings Settings = new();

    /// <summary>The way round may be longer than for a flank, because nobody is in a hurry here.</summary>
    private static readonly FlankSettings Way = new(LongestWay: 160);
    private readonly Dictionary<int, State> _states = [];
    private readonly NavMeshPath _path = new();

    public int Started { get; private set; }

    /// <summary>Got to the other place, or saw the enemy from a new side.</summary>
    public int Good { get; private set; }

    public int NoPlace { get; private set; }

    /// <summary>Seconds without effect before a bot moved.</summary>
    public SampleStats Lasted { get; } = new();

    public Dictionary<string, int> Ends { get; } = [];

    public string? Wants(BotHandle bot, in BotSnapshot snapshot)
    {
        if (!_states.TryGetValue(bot.Id, out State? state))
        {
            _states.Add(bot.Id, state = new State());
        }

        if (snapshot.Time < state.NextCheck)
        {
            return null;
        }

        state.NextCheck = snapshot.Time + CheckInterval;
        if (bot.ReadKnowledge(snapshot.Time) is not { } known)
        {
            return null;
        }

        bool news = snapshot.EnemyVisible || (known.SinceOwn >= 0 && known.SinceOwn <= Settings.NewsWithin) || (known.SinceGroup >= 0 && known.SinceGroup <= Settings.NewsWithin);
        float health = bot.ReadEnemyTrouble().Health;
        if (!news)
        {
            state.Clock.Restart(snapshot.Time, known.Enemy, snapshot.Position, health);
            return null;
        }

        float lasted = state.Clock.Update(snapshot.Time, known.Enemy, snapshot.Position, health, bot.SinceHit(), Settings);
        if (lasted < StandoffRules.Patience(bot.Personality, Settings) || snapshot.Time < state.NextTry || snapshot.UnderFire
            || bot.Health() < Settings.LeastHealth || bot.IsReloading() || bot.IsHealing() || !bot.CanRun()
            || _states.Values.Any(other => other.Active && other.Target == known.Enemy))
        {
            return null;
        }

        if (state.Target != known.Enemy || state.Places.Count == 0)
        {
            state.Target = known.Enemy;
            state.Places.Clear();
            float dice = UnityEngine.Random.value;
            if (known.Believed.DistanceTo(bot.Home) <= bot.SearchLimit && PushRules.Dares(bot.Personality, UnityEngine.Random.value))
            {
                foreach (Vec3 place in FlankRules.Places(snapshot.Position, snapshot.Position, known.Believed, dice).Take(4))
                {
                    state.Places.Enqueue(place);
                }
            }

            foreach (Vec3 place in StandoffRules.Aside(snapshot.Position, known.Believed, dice))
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

            if (NavMesh.CalculatePath(bot.Position(), ground.position, NavMesh.AllAreas, _path) && _path.status == NavMeshPathStatus.PathComplete
                && FlankRules.IsGoodWay(_path.corners.Select(BotHandle.ToCore).ToArray(), known.Believed, Way))
            {
                state.Goal = ground.position;
                state.Places.Clear();
                Lasted.Add(lasted);
                return Reason;
            }

            break;
        }

        if (state.Places.Count == 0)
        {
            NoPlace++;
            state.NextTry = snapshot.Time + Settings.Pause;
        }

        return null;
    }

    public void Start(BotHandle bot, float now)
    {
        State state = _states[bot.Id];
        Started++;
        state.Active = true;
        state.Began = now;
        state.From = bot.Position();
        bot.StandUp();
        navigator.Go(bot, state.Goal, now, run: true);
    }

    /// <remarks>Seeing the enemy is no reason to stop at first: the bot saw it all the time.</remarks>
    public string? Interruption(BotHandle bot, in BotSnapshot snapshot)
    {
        State state = _states[bot.Id];
        return bot.SinceHit() < snapshot.Time - state.Began ? "hit"
            : !snapshot.HasEnemy ? "target gone"
            : bot.TargetId() != state.Target ? "another target"
            : snapshot.EnemyVisible && Vector3.Distance(bot.Position(), state.From) >= Settings.MovedEnough ? "saw the target"
            : null;
    }

    public string? Tick(BotHandle bot, float now)
    {
        State state = _states[bot.Id];
        if (now - state.Began >= Settings.LongestTime)
        {
            return "took too long";
        }

        JourneyResult trip = navigator.Follow(bot, now).Result;
        if (trip == JourneyResult.Pending)
        {
            bot.LookAhead();
            return null;
        }

        return trip == JourneyResult.Arrived ? "in position" : "no way there";
    }

    public void Stop(BotHandle bot, string reason, float now)
    {
        State state = _states[bot.Id];
        End(state, reason);
        state.NextTry = now + Settings.Pause;
        bot.StopRunning();
        bot.LookAtTarget();
    }

    public void Forget(BotHandle bot, string reason, float now)
    {
        if (_states.Remove(bot.Id, out State? state) && state.Active)
        {
            End(state, reason);
        }
    }

    private void End(State state, string reason)
    {
        state.Active = false;
        Ends[reason] = Ends.GetValueOrDefault(reason) + 1;
        Good += reason is "in position" or "saw the target" ? 1 : 0;
    }

    private sealed class State
    {
        public StandoffClock Clock { get; } = new();
        public Queue<Vec3> Places { get; } = new();
        public bool Active;
        public int Target;
        public Vector3 Goal;
        public Vector3 From;
        public float Began;
        public float NextCheck;
        public float NextTry;
    }
}
