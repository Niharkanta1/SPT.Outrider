using Outrider.Core;
using UnityEngine;
using UnityEngine.AI;

namespace Outrider.Plugin;

/// <summary>
/// Moves the bots that modules control. Searches at most one path per frame, frees bots that stop
/// getting anywhere, and gives up after a limited number of tries.
/// </summary>
/// <param name="runShare">Percent of the time on a calm way that PMCs run.</param>
internal sealed class Navigator(DangerMap dangers, int runShare = 0)
{
    private const float StepAsideDistance = 1.5f;
    private const float SampleRadius = 1;
    private const float ShortestStage = 15;

    /// <summary>Between two corners the ground can lie lower or higher than the straight line.</summary>
    private const float StageSampleRadius = 3;
    private const float LongWay = 60;
    private const float StopRunningAt = 2;

    /// <summary>With danger this close to the direct way, the exact way is checked before the bot sets off.</summary>
    private const float DangerNearby = 30;
    private static readonly JourneySettings Settings = new();

    /// <summary>A run ends at an exact place, such as behind a wall.</summary>
    private static readonly JourneySettings RunSettings = new(ArrivalDistance: 1);
    private readonly Dictionary<int, Trip> _trips = [];
    private readonly Dictionary<int, Pace> _paces = [];
    private readonly PaceSettings _pace = new(runShare);
    private readonly Queue<Trip> _searches = new();
    private readonly NavMeshPath _path = new();

    /// <summary>Looks at calm PMCs on their way, and how many found them running.</summary>
    public (int All, int Running) Travels { get; private set; }

    /// <summary>Stamina of calm PMCs on their way, 0 to 1.</summary>
    public SampleStats Stamina { get; } = new();

    public Dictionary<JourneyResult, int> Results { get; } = [];

    public int Recoveries { get; private set; }

    public int LongestQueue { get; private set; }

    /// <summary>Partial paths followed because the game found no complete one.</summary>
    public int Stages { get; private set; }

    /// <summary>Times no way was found to the end of a part, so that a shorter part is tried.</summary>
    public int ShorterStages { get; private set; }

    /// <summary>Ways refused because they lead into a minefield or sniper zone.</summary>
    public int Dangerous { get; private set; }

    public int KnownDangers => dangers.Count;

    /// <summary>Replaces any earlier goal of this bot.</summary>
    public void Go(BotHandle bot, Vector3 goal, float now, bool run = false) =>
        _trips[bot.Id] = new Trip(bot, goal, new Journey(BotHandle.ToCore(bot.Position()), BotHandle.ToCore(goal), now, run ? RunSettings : Settings), run);

    /// <summary>A calm way: PMCs run a part of it. Replaces any earlier goal of this bot.</summary>
    /// <param name="leader">Whom the bot follows, if anybody.</param>
    public void Travel(BotHandle bot, Vector3 goal, float now, BotHandle? leader = null) =>
        _trips[bot.Id] = new Trip(bot, goal, new Journey(BotHandle.ToCore(bot.Position()), BotHandle.ToCore(goal), now, Settings), false) { Travels = true, Leader = leader };

    /// <summary>Call about ten times a second for a bot with a goal.</summary>
    public (JourneyResult Result, int Recoveries, int Stages) Follow(BotHandle bot, float now)
    {
        if (!_trips.TryGetValue(bot.Id, out Trip? trip))
        {
            throw new InvalidOperationException($"Bot {bot.Id} has no goal.");
        }

        bool atDoor = bot.AtDoor();
        if (trip.Run)
        {
            if (atDoor || Vector3.Distance(bot.Position(), trip.Goal) < StopRunningAt)
            {
                bot.StopRunning();
            }
            else
            {
                bot.KeepRunning();
            }
        }

        else if (trip.Travels && runShare > 0)
        {
            KeepPace(bot, trip, atDoor, now);
        }

        switch (trip.Journey.Tick(now, BotHandle.ToCore(bot.Position()), atDoor))
        {
            case JourneyOrder.Search:
                _searches.Enqueue(trip);
                LongestQueue = Math.Max(LongestQueue, _searches.Count);
                break;
            case JourneyOrder.StepAside:
                StepAside(bot);
                break;
            case JourneyOrder.Finished:
                Results[trip.Journey.Result] = Results.GetValueOrDefault(trip.Journey.Result) + 1;
                Recoveries += trip.Journey.Recoveries;
                _trips.Remove(bot.Id);
                break;
        }

        return (trip.Journey.Result, trip.Journey.Recoveries, trip.Journey.Stages);
    }

    private void KeepPace(BotHandle bot, Trip trip, bool atDoor, float now)
    {
        if (BotTypes.GroupOf(bot.MindType) != BotGroup.Pmc)
        {
            return;
        }

        if (!_paces.TryGetValue(bot.Id, out Pace? pace))
        {
            _paces.Add(bot.Id, pace = new Pace(_pace, () => UnityEngine.Random.value));
        }

        // Near an enemy a bot walks with its weapon ready, unless it only wants to get out.
        bool calm = !bot.HasEnemy() || (bot.GoesHome && !bot.SeesEnemy());
        float left = Vector3.Distance(bot.Position(), trip.Goal);
        bool keepsUp = trip.Leader is { } leader && leader.IsAlive() && (left > FollowRules.FallsBehind || leader.IsRunning());
        float stamina = bot.StaminaLeft();
        if (calm && pace.Tick(now, stamina, left, keepsUp) && !atDoor)
        {
            bot.KeepRunning();
        }
        else
        {
            bot.StopRunning();
        }

        if (calm)
        {
            Travels = (Travels.All + 1, Travels.Running + (bot.IsRunning() ? 1 : 0));
            Stamina.Add(stamina);
        }
    }

    /// <summary>Goes on to the same goal without running, so that the gun can be up.</summary>
    public void Walk(BotHandle bot)
    {
        if (_trips.TryGetValue(bot.Id, out Trip? trip))
        {
            trip.Run = false;
            bot.StopRunning();
        }
    }

    /// <summary>Forgets the goal. The bot may already be gone.</summary>
    public void Cancel(BotHandle bot)
    {
        if (_trips.Remove(bot.Id, out Trip? trip) && trip.Travels && runShare > 0 && bot.IsAlive())
        {
            bot.StopRunning();
        }
    }

    /// <summary>Whether one search finds the whole way, no longer than this. For short ways in a fight, where trying costs seconds.</summary>
    public bool CanWalk(Vector3 from, Vector3 to, float longest)
    {
        if (!NavMesh.CalculatePath(from, to, NavMesh.AllAreas, _path) || _path.status != NavMeshPathStatus.PathComplete)
        {
            return false;
        }

        var corners = _path.corners;
        float length = 0;
        for (int i = 1; i < corners.Length; i++)
        {
            length += Vector3.Distance(corners[i - 1], corners[i]);
        }

        return length <= longest;
    }

    public void EveryFrame(float now)
    {
        foreach (Trip trip in _trips.Values)
        {
            if (trip.Bot.Held && trip.Bot.IsAlive())
            {
                trip.Bot.UseDoors();
            }
        }

        SearchOne(now);
    }

    private void SearchOne(float now)
    {
        while (_searches.TryDequeue(out Trip? trip))
        {
            // Skips searches of trips that ended or were replaced while they waited.
            if (ReferenceEquals(_trips.GetValueOrDefault(trip.Bot.Id), trip) && trip.Bot.IsAlive())
            {
                Search(trip, now);
                return;
            }
        }
    }

    /// <summary>
    /// One search covers only about 100 to 200 m. On longer ways the bot walks the part that was found and
    /// searches again from its end. Without such a part it gives up: the game's own slow search took up to 145 ms,
    /// and whoever sent the bot can choose another goal.
    /// </summary>
    private void Search(Trip trip, float now)
    {
        if (trip.Next is { } next)
        {
            trip.Next = null;
            bool toGoal = next.Equals(trip.Goal);
            bool found = trip.Bot.MoveTo(next, run: trip.Run);
            Stages += found && !toGoal ? 1 : 0;
            ShorterStages += found || toGoal ? 0 : 1;
            trip.Failures = found ? 0 : trip.Failures + 1;
            trip.Journey.Searched(now, found, toGoal ? null : BotHandle.ToCore(next));
            return;
        }

        Vector3 from = trip.Bot.Position();
        bool danger = dangers.Meets(BotHandle.ToCore(from), BotHandle.ToCore(trip.Goal), DangerNearby);
        if (!danger && Vector3.Distance(from, trip.Goal) <= LongWay && trip.Bot.MoveTo(trip.Goal, run: trip.Run))
        {
            trip.Journey.Searched(now, true);
            return;
        }

        trip.Next = Plan(from, trip.Goal, StageRules.Share(trip.Failures));
        if (trip.Next is not null)
        {
            // Setting off costs another search, so that waits for a later frame.
            _searches.Enqueue(trip);
            return;
        }

        trip.Journey.Searched(now, false);
    }

    /// <returns>The goal, the end of a useful first part, or null.</returns>
    private Vector3? Plan(Vector3 from, Vector3 goal, float share)
    {
        if (!NavMesh.CalculatePath(from, goal, NavMesh.AllAreas, _path) || _path.status == NavMeshPathStatus.PathInvalid)
        {
            return null;
        }

        var corners = _path.corners;
        if (dangers.Count > 0 && dangers.Blocks(corners.Select(BotHandle.ToCore).ToArray()))
        {
            Dangerous++;
            return null;
        }

        if (_path.status == NavMeshPathStatus.PathComplete)
        {
            return goal;
        }

        if (corners.Length == 0)
        {
            return null;
        }

        Vec3 cut = StageRules.PointAt(corners.Select(BotHandle.ToCore).ToArray(), share);
        Vector3 end = NavMesh.SamplePosition(new Vector3(cut.X, cut.Y, cut.Z), out NavMeshHit ground, StageSampleRadius, NavMesh.AllAreas)
            ? ground.position : corners[corners.Length - 1];
        return Vector3.Distance(from, end) >= ShortestStage ? new Vector3?(end) : null;
    }

    private void StepAside(BotHandle bot)
    {
        float angle = UnityEngine.Random.value * Mathf.PI * 2;
        Vector3 point = bot.Position() + new Vector3(Mathf.Cos(angle) * StepAsideDistance, 0, Mathf.Sin(angle) * StepAsideDistance);
        if (NavMesh.SamplePosition(point, out NavMeshHit hit, SampleRadius, NavMesh.AllAreas) && !dangers.IsNear(BotHandle.ToCore(hit.position), DangerMap.WalkMargin))
        {
            bot.MoveTo(hit.position);
        }
    }

    private sealed record Trip(BotHandle Bot, Vector3 Goal, Journey Journey, bool Run)
    {
        /// <summary>See <see cref="Walk"/>.</summary>
        public bool Run { get; set; } = Run;

        public Vector3? Next { get; set; }

        public bool Travels { get; init; }

        public BotHandle? Leader { get; init; }

        /// <summary>Searches in a row that failed although a way was planned.</summary>
        public int Failures { get; set; }
    }
}
