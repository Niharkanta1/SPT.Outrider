using Outrider.Core;
using Outrider.Core.Recording;
using UnityEngine;
using UnityEngine.AI;

namespace Outrider.Plugin;

/// <summary>A bot that lost its target goes and looks for it, which the game leaves out.</summary>
internal sealed class SearchBehaviour(Navigator navigator) : ICombatBehaviour
{
    private const float CheckInterval = 0.5f;
    private const float PauseAfterContact = 5;
    private const float SampleRadius = 2;
    private const float Beyond = 10;
    private const float GlanceTime = 0.8f;
    private const int MaxRestarts = 3;
    private const float ReloadBelow = 0.6f;
    private const float HealthToSearch = 0.5f;
    private static readonly float[] Directions = [0, 60, -60, 120];
    private static readonly float[] Glances = [70, -70, 180];
    private readonly Dictionary<int, State> _states = [];

    public List<Search> Searches { get; } = [];

    public string? Wants(BotHandle bot, in BotSnapshot snapshot)
    {
        if (!_states.TryGetValue(bot.Id, out State? state))
        {
            _states.Add(bot.Id, state = new State());
        }

        if (!snapshot.HasEnemy || snapshot.EnemyVisible || snapshot.UnderFire || snapshot.Protected
            || snapshot.Time < state.NextTry || SearchRules.IsBusy(snapshot.NativeDecision))
        {
            return null;
        }

        state.NextTry = snapshot.Time + CheckInterval;
        if (bot.ReadKnowledge(snapshot.Time) is not { } known
            || bot.Health() < HealthToSearch
            || known.Believed.DistanceTo(bot.Home) > bot.SearchLimit
            || !SearchRules.ShouldStart(known, snapshot.Position, bot.Personality.Search)
            || _states.Values.Count(other => other.Search?.Target == known.Enemy) >= bot.Personality.Search.SearchersPerTarget
            || !NavMesh.SamplePosition(ToUnity(known.Believed), out NavMeshHit ground, SampleRadius, NavMesh.AllAreas))
        {
            return null;
        }

        state.Known = known;
        state.Ground = ground.position;
        return "search for lost target";
    }

    public string? Interruption(BotHandle bot, in BotSnapshot snapshot) =>
        snapshot.EnemyVisible ? "saw the target"
        : snapshot.UnderFire ? "under fire"
        : !snapshot.HasEnemy ? "target gone"
        : bot.TargetId() != _states[bot.Id].Search!.Target ? "another target"
        : null;

    public void Start(BotHandle bot, float now)
    {
        State state = _states[bot.Id];
        KnowledgeRecord known = state.Known!;
        state.Search = new Search(bot.Id, bot.BotType, known.Enemy, known.Human, now, known.SinceGroup, BotHandle.ToCore(bot.Position()).DistanceTo(known.Believed));
        Searches.Add(state.Search);
        state.CheckedBefore = 0;
        bot.TryReload(ReloadBelow);
        MakePlan(state, bot, known.Believed, state.Ground);
    }

    public string? Tick(BotHandle bot, float now)
    {
        State state = _states[bot.Id];
        Search search = state.Search!;
        if (now >= state.NextKnowledge)
        {
            state.NextKnowledge = now + CheckInterval;
            LearnMore(state, bot, now);
        }

        JourneyResult trip = state.Walking ? navigator.Follow(bot, now).Result : state.LastTrip;
        state.LastTrip = trip;
        state.Walking &= trip == JourneyResult.Pending;
        switch (state.Plan!.Tick(now, trip))
        {
            case SearchOrder.Go:
                navigator.Go(bot, ToUnity(state.Plan.Place), now);
                state.Walking = true;
                state.LastTrip = JourneyResult.Pending;
                break;
            case SearchOrder.Walk:
                bot.LookAhead();
                state.Glance = 0;
                break;
            case SearchOrder.LookAround:
                LookAround(state, bot, now);
                break;
            case SearchOrder.Finished:
                search.Ended = state.Plan.Outcome;
                break;
        }

        search.Checked = state.CheckedBefore + state.Plan.Checked;
        search.Nearest = Math.Min(search.Nearest, BotHandle.ToCore(bot.Position()).DistanceTo(state.Believed));
        return search.Ended;
    }

    public void Stop(BotHandle bot, string reason, float now)
    {
        State state = _states[bot.Id];
        if (state.Search is not { } search)
        {
            return;
        }

        search.Ended ??= reason;
        search.Seconds = now - search.Time;
        bool contact = search.Ended is "saw the target" or "under fire";
        state.NextTry = now + (contact ? PauseAfterContact : bot.Personality.Search.Pause);
        state.Search = null;
        state.Plan = null;
        state.Walking = false;
    }

    public void EndAll(float now)
    {
        foreach (State state in _states.Values)
        {
            if (state.Search is { } search)
            {
                search.Ended ??= "raid ended";
                search.Seconds = now - search.Time;
            }
        }
    }

    public void Forget(BotHandle bot, string reason, float now)
    {
        if (_states.Remove(bot.Id, out State? state) && state.Search is { } search)
        {
            search.Ended ??= reason;
            search.Seconds = now - search.Time;
        }
    }

    private static void MakePlan(State state, BotHandle bot, Vec3 believed, Vector3 ground)
    {
        var places = new List<Vec3> { BotHandle.ToCore(ground) };
        SearchSettings settings = bot.Personality.Search;
        Vector3 ahead = ground - bot.Position();
        ahead.y = 0;
        ahead = ahead.normalized;
        foreach (float angle in Directions)
        {
            Vector3 point = ground + (Quaternion.Euler(0, angle, 0) * ahead * Beyond);
            if (places.Count < settings.MostPlaces && NavMesh.SamplePosition(point, out NavMeshHit hit, SampleRadius, NavMesh.AllAreas))
            {
                places.Add(BotHandle.ToCore(hit.position));
            }
        }

        state.Believed = believed;
        state.Walking = false;
        state.LastTrip = JourneyResult.Pending;
        state.CheckedBefore += state.Plan?.Checked ?? 0;
        state.Plan = new SearchPlan(places, state.Search!.Time, settings);
    }

    /// <summary>Starts over when the game's own senses or the group give a newer place.</summary>
    private static void LearnMore(State state, BotHandle bot, float now)
    {
        if (state.Search!.Restarts < MaxRestarts
            && bot.ReadKnowledge(now) is { } known
            && known.Believed.DistanceTo(state.Believed) >= bot.Personality.Search.NewPlace
            && NavMesh.SamplePosition(ToUnity(known.Believed), out NavMeshHit ground, SampleRadius, NavMesh.AllAreas))
        {
            state.Search.Restarts++;
            MakePlan(state, bot, known.Believed, ground.position);
        }
    }

    private static void LookAround(State state, BotHandle bot, float now)
    {
        if (now < state.NextGlance)
        {
            return;
        }

        if (state.Glance == 0)
        {
            state.Facing = bot.LookDirection();
        }

        state.NextGlance = now + GlanceTime;
        bot.LookTo(Quaternion.Euler(0, Glances[state.Glance++ % Glances.Length], 0) * state.Facing);
    }

    private static Vector3 ToUnity(Vec3 point) => new(point.X, point.Y, point.Z);

    /// <summary>One search, for the raid summary.</summary>
    internal sealed class Search(int bot, string botType, int target, bool human, float time, float lostFor, float distance)
    {
        public int Bot { get; } = bot;

        public string BotType { get; } = botType;

        public int Target { get; } = target;

        public bool Human { get; } = human;

        public float Time { get; } = time;

        public float LostFor { get; } = lostFor;

        public float Distance { get; } = distance;

        /// <summary>How close the bot came to the place it was searching.</summary>
        public float Nearest { get; set; } = distance;

        public int Checked { get; set; }

        public int Restarts { get; set; }

        public float Seconds { get; set; }

        public string? Ended { get; set; }
    }

    private sealed class State
    {
        public Search? Search;
        public SearchPlan? Plan;
        public KnowledgeRecord? Known;
        public Vector3 Ground;
        public Vec3 Believed;
        public Vector3 Facing;
        public JourneyResult LastTrip;
        public bool Walking;
        public int CheckedBefore;
        public int Glance;
        public float NextTry;
        public float NextKnowledge;
        public float NextGlance;
    }
}
