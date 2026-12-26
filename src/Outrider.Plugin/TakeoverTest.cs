using BepInEx.Logging;
using Comfort.Common;
using EFT;
using Outrider.Core;
using UnityEngine;
using UnityEngine.AI;

namespace Outrider.Plugin;

/// <summary>
/// Developer module: takes idle bots, walks them to a nearby point, through a door when it can, or on a
/// trip too long for one path search, gives them back and checks that the native brain carries on. Exercises leases and navigation with real bots.
/// </summary>
internal sealed class TakeoverTest(PluginSettings settings, ManualLogSource log, Navigator navigator, DoorMap doors) : IBotModule
{
    private const float SettleTime = 20;
    private const float MinTravel = 8;
    private const float MaxTravel = 20;
    private const float SampleRadius = 2;
    private const float TryAgain = 2;
    private const int MaxPerBot = 5;
    private const float DoorSearchRange = 30;
    private const float BeyondDoor = 3;
    private const float BesideDoor = 1.5f;
    private const float DoorSampleRadius = 1.5f;
    private const float MinLongTrip = 100;
    private const float MaxLongTrip = 300;
    private const float LongTripPause = 5;
    private const int MaxLongTrips = 3;
    private const int DoorsPerTry = 3;
    private int _longTrips;
    private float _nextLongTrip;
    private readonly HashSet<KnownDoor> _doorsUsed = [];
    private readonly Dictionary<int, State> _states = [];
    private readonly List<TakeoverSession> _sessions = [];
    private readonly NavMeshPath _path = new();

    public ModuleId Id => ModuleId.Developer;

    public IReadOnlyList<TakeoverSession> Sessions => _sessions;

    /// <summary>What the navmesh said about the way through each door that was considered, by door state.</summary>
    public Dictionary<string, int> DoorChecks { get; } = [];

    public ActivityRequest? Propose(BotHandle bot, in BotSnapshot snapshot)
    {
        State state = StateOf(bot);
        if (snapshot.HasEnemy)
        {
            state.Target = null;
        }

        if (state.Session is { HoldsBot: true } || state.Target is not null)
        {
            return Request();
        }

        if (snapshot.Time < SettleTime || snapshot.HasEnemy || snapshot.Protected
            || snapshot.Time < state.NextTry || state.Count >= MaxPerBot
            || state.Session is { Phase: not TakeoverPhase.Finished } || !HasRoom())
        {
            return null;
        }

        state.NextTry = snapshot.Time + TryAgain;
        state.Door = null;
        state.LongTrip = 0;
        state.Target = PickLongTarget(state, bot, snapshot.Time) ?? PickDoorTarget(state, bot.Position()) ?? PickTarget(bot.Position());
        return state.Target is null ? null : Request();
    }

    public void Start(BotHandle bot, float now)
    {
        State state = StateOf(bot);
        Vector3 target = state.Target!.Value;
        state.Target = null;
        state.Count++;
        state.Bot = bot;
        state.Session = new TakeoverSession(bot.Id, BotHandle.ToCore(bot.Position()), BotHandle.ToCore(target), new TakeoverSettings())
        {
            BotType = bot.BotType,
            LayerBefore = bot.Mind.Lease?.LayerBefore,
            LongTrip = state.LongTrip,
        };
        _sessions.Add(state.Session);
        SeeDoor(state, bot);
        navigator.Go(bot, target, now);
    }

    public string? Tick(BotHandle bot, float now)
    {
        State state = StateOf(bot);
        TakeoverSession session = state.Session!;
        TakeoverObservation seen = bot.Observe(now);
        session.Tick(seen);
        if (session.HoldsBot)
        {
            (JourneyResult result, session.Recoveries, session.Stages) = navigator.Follow(bot, now);
            if (result != JourneyResult.Pending)
            {
                session.EndMove(result switch
                {
                    JourneyResult.Arrived => MoveResult.Arrived,
                    JourneyResult.NoPath => MoveResult.NoPath,
                    JourneyResult.Stuck => MoveResult.Stuck,
                    _ => MoveResult.TimedOut,
                }, seen);
            }
        }

        SeeDoor(state, bot);
        if (!session.HoldsBot)
        {
            return $"test move {session.Move}";
        }

        bot.LookAhead();
        return null;
    }

    public void Stop(BotHandle bot, string reason, float now) =>
        StateOf(bot).Session?.EndMove(MoveResult.Interrupted, bot.Observe(now));

    public void Update(float now)
    {
        foreach (State state in _states.Values)
        {
            // Watches bots after their release. Held bots are handled in Tick.
            if (state.Session is { Phase: TakeoverPhase.Observing } session && !state.Bot!.Held)
            {
                session.Tick(state.Bot.Observe(now));
                if (session.Phase == TakeoverPhase.Finished)
                {
                    log.LogInfo($"[Test] Bot {session.BotId} ({session.BotType}): move {session.Move}, release {session.Release}, moved {session.DistanceAfterRelease:F1} m afterwards.");
                }
            }
        }

        if (settings.TakeNearest.Value.IsDown())
        {
            AimNearest(now);
        }
    }

    public void BotRemoved(BotHandle bot, bool died, float now)
    {
        if (_states.Remove(bot.Id, out State? state))
        {
            state.Session?.BotLost(died ? LostReason.Died : LostReason.Removed, now);
        }
    }

    public void RaidEnded(float now)
    {
        foreach (State state in _states.Values)
        {
            state.Session?.BotLost(LostReason.RaidEnded, now);
        }
    }

    private static ActivityRequest Request() => new(ModuleId.Developer, Activity.Objective, "takeover test");

    private State StateOf(BotHandle bot)
    {
        if (!_states.TryGetValue(bot.Id, out State? state))
        {
            _states.Add(bot.Id, state = new State { Bot = bot });
        }

        return state;
    }

    private bool HasRoom()
    {
        int active = _sessions.Count(session => session.Phase != TakeoverPhase.Finished)
            + _states.Values.Count(state => state.Target is not null);
        int useful = _sessions.Count(session => session.Release != ReleaseResult.BotLost && session.Move != MoveResult.NoPath);
        return active < settings.TestConcurrency.Value && useful < settings.TestCount.Value;
    }

    private static void SeeDoor(State state, BotHandle bot)
    {
        if (state.Door is { } door && bot.IsAlive())
        {
            Vector3 offset = bot.Position() - door.Middle;
            state.Session!.SeeDoor(door.State(), door.DistanceTo(bot.Position()), Vector3.Dot(offset, door.Through) * state.FarSide > 0);
        }
    }

    /// <summary>
    /// Picks the place of another bot far away, because bots stand where bots can walk. Only takes ways that
    /// one path search does not cover.
    /// </summary>
    private Vector3? PickLongTarget(State state, BotHandle bot, float now)
    {
        if (_longTrips >= MaxLongTrips || now < _nextLongTrip)
        {
            return null;
        }

        _nextLongTrip = now + LongTripPause;
        Vector3 origin = bot.Position();
        foreach (State other in _states.Values)
        {
            if (other.Bot is not { } there || there == bot || !there.IsAlive())
            {
                continue;
            }

            float distance = Vector3.Distance(there.Position(), origin);
            if (distance is < MinLongTrip or > MaxLongTrip
                || !NavMesh.SamplePosition(there.Position(), out NavMeshHit hit, SampleRadius, NavMesh.AllAreas))
            {
                continue;
            }

            // One search per try: a search over such a distance can take a millisecond or two.
            if (NavMesh.CalculatePath(origin, hit.position, NavMesh.AllAreas, _path) && _path.status == NavMeshPathStatus.PathPartial)
            {
                _longTrips++;
                state.LongTrip = distance;
                return hit.position;
            }

            return null;
        }

        return null;
    }

    /// <summary>Looks at a few new doors per try, shut ones first, and picks the far side when the way there leads through the door.</summary>
    private Vector3? PickDoorTarget(State state, Vector3 origin)
    {
        var candidates = doors.Doors
            .Where(door => !_doorsUsed.Contains(door) && Vector3.Distance(door.Middle, origin) < DoorSearchRange)
            .Select(door => (Door: door, State: door.State(), Distance: Vector3.Distance(door.Middle, origin)))
            .OrderBy(door => door.State == "Shut" ? 0 : 1).ThenBy(door => door.Distance)
            .Take(DoorsPerTry).ToList();
        foreach ((KnownDoor door, string doorState, _) in candidates)
        {
            _doorsUsed.Add(door);
            if (CheckDoor(state, origin, door, doorState) is { } target)
            {
                return target;
            }
        }

        return null;
    }

    private Vector3? CheckDoor(State state, Vector3 origin, KnownDoor door, string doorState)
    {
        float side = Vector3.Dot(origin - door.Middle, door.Through) >= 0 ? -1 : 1;
        string way = "no floor behind it";
        Vector3? target = null;
        if (NavMesh.SamplePosition(door.Middle + (door.Through * side * BeyondDoor), out NavMeshHit hit, DoorSampleRadius, NavMesh.AllAreas))
        {
            bool complete = NavMesh.CalculatePath(origin, hit.position, NavMesh.AllAreas, _path)
                && _path.status == NavMeshPathStatus.PathComplete;
            bool through = complete && LeadsThrough(door);
            way = through ? "path leads through" : complete ? "path leads around" : "no complete path";
            if (through)
            {
                target = hit.position;
                state.Door = door;
                state.FarSide = side;
            }
        }

        string check = $"{doorState}, {way}";
        DoorChecks[check] = DoorChecks.GetValueOrDefault(check) + 1;
        return target;
    }

    private bool LeadsThrough(KnownDoor door)
    {
        var corners = _path.corners;
        for (int i = 1; i < corners.Length; i++)
        {
            Vector3 from = corners[i - 1];
            Vector3 step = corners[i] - from;
            float part = step.sqrMagnitude < 0.001f ? 0 : Mathf.Clamp01(Vector3.Dot(door.Middle - from, step) / step.sqrMagnitude);
            if (door.DistanceTo(from + (step * part)) <= BesideDoor)
            {
                return true;
            }
        }

        return false;
    }

    private Vector3? PickTarget(Vector3 origin)
    {
        const int attempts = 6;
        for (int i = 0; i < attempts; i++)
        {
            float angle = UnityEngine.Random.value * Mathf.PI * 2;
            float distance = Mathf.Lerp(MinTravel, MaxTravel, UnityEngine.Random.value);
            var offset = new Vector3(Mathf.Cos(angle) * distance, 0, Mathf.Sin(angle) * distance);
            if (NavMesh.SamplePosition(origin + offset, out NavMeshHit hit, SampleRadius, NavMesh.AllAreas)
                && NavMesh.CalculatePath(origin, hit.position, NavMesh.AllAreas, _path)
                && _path.status == NavMeshPathStatus.PathComplete)
            {
                return hit.position;
            }
        }

        return null;
    }

    private void AimNearest(float now)
    {
        const float eyeHeight = 1.5f;
        const float maxAim = 100;
        Player? player = Singleton<GameWorld>.Instance.MainPlayer;
        if (player == null)
        {
            return;
        }

        Vector3 look = player.LookDirection;
        Vector3 eye = player.Position + (Vector3.up * eyeHeight) + look;
        if (!Physics.Raycast(eye, look, out RaycastHit aim, maxAim)
            || !NavMesh.SamplePosition(aim.point, out NavMeshHit ground, SampleRadius, NavMesh.AllAreas))
        {
            log.LogInfo("[Test] No walkable ground at the aim point.");
            return;
        }

        State? nearest = _states.Values
            .Where(state => state.Bot is { Held: false, Protected: false } bot && bot.IsAlive() && !bot.HasEnemy())
            .MinBy(state => (state.Bot!.Position() - player.Position).sqrMagnitude);
        if (nearest is null)
        {
            log.LogInfo("[Test] No free bot. Bots in combat and bosses are left alone.");
            return;
        }

        nearest.Session?.BotLost(LostReason.Replaced, now);
        nearest.Door = null;
        nearest.LongTrip = 0;
        nearest.Target = ground.position;
        log.LogInfo($"[Test] Bot {nearest.Bot!.Id} will go to the aim point at its next evaluation.");
    }

    private sealed class State
    {
        public BotHandle? Bot;
        public TakeoverSession? Session;
        public Vector3? Target;
        public KnownDoor? Door;
        public float FarSide;
        public float LongTrip;
        public float NextTry;
        public int Count;
    }
}
