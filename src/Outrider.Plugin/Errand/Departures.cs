using Comfort.Common;
using EFT;
using EFT.Interactive;
using Outrider.Core;
using UnityEngine;
using UnityEngine.AI;

namespace Outrider.Plugin;

/// <summary>
/// Knows the exits of the map and when each group goes home. A bot that waited at its exit is taken out of the raid in the
/// game's own way, without a body, and calm members of its group close by go with it.
/// </summary>
internal sealed class Departures(float raidLength, DangerMap dangers, bool on, IReadOnlyDictionary<int, BotHandle> bots, IReadOnlyList<Vector3> players, Func<IEnumerable<Vec3>> walkable, Action<BotHandle, string> release, Action<string> note)
{
    private const float SampleRadius = 6;

    /// <summary>The middle of an exit can lie in the air, inside a wall or next to a minefield, so the ground around it counts too.</summary>
    private static readonly float[] Rings = [0, 6, 12, 20, 30];
    private static readonly float[] Heights = [0, -6, 6];
    private const int Directions = 8;
    private const int MostWayChecks = 24;

    /// <summary>Looks at the start of a raid that wait for the game to know its areas for bots.</summary>
    private const int MostWaits = 300;
    private const float SeenWithin = 400;
    private static readonly ExitSettings Settings = new();
    private readonly List<(ErrandPlace Place, ExfiltrationPoint Exit)> _exits = [];
    private readonly Dictionary<IntPtr, float?> _times = [];
    private readonly Queue<(BotHandle Bot, string Exit)> _leaving = new();
    private readonly HashSet<ErrandPlace> _far = [];
    private readonly float _begin = ExitRules.Begin(raidLength, Settings);
    private bool _read;
    private int _waits;

    /// <summary>Bots that left the raid alive, and the exit they took.</summary>
    public Dictionary<int, string> Left { get; } = [];

    public int Began { get; set; }

    /// <summary>Exits that bots can use at all, whether open now or not.</summary>
    public int Count => _exits.Count;

    /// <summary>Every exit for the raid page: with its name in the game, where it really is, and whether bots use it.</summary>
    public List<(string Name, Vec3 Position, bool ForBots)> OnMap { get; } = [];

    public IEnumerable<ErrandPlace> Places => _exits.Select(entry => entry.Place);

    public int Failed { get; private set; }

    /// <summary>Exits that bots do not use, and why.</summary>
    public List<string> Refused { get; } = [];

    /// <summary>One time per group, so that it goes together.</summary>
    /// <param name="arrived">When this bot came into the raid.</param>
    public bool IsTime(BotHandle bot, float arrived, float now)
    {
        if (!on || now < _begin || (_read && _exits.Count == 0))
        {
            return false;
        }

        IntPtr group = bot.GroupPointer;
        if (!_times.TryGetValue(group, out float? time))
        {
            _times.Add(group, time = ExitRules.LeaveAt(raidLength, arrived, UnityEngine.Random.value, Settings));
        }

        // The game may add a new bot to an old group.
        return now >= time && now >= arrived + Settings.LeastStay;
    }

    /// <summary>So little time is left that the bot should only loot something and go.</summary>
    public bool IsLate(float arrived) => on && ExitRules.IsLate(raidLength, arrived, Settings);

    /// <summary>Time to drop everything else and go.</summary>
    public bool IsLastCall(float now) => on && ExitRules.IsLastCall(raidLength, now, Settings);

    /// <param name="closed">Exits that this bot could not reach.</param>
    public ErrandPlace? Choose(Vec3 from, HashSet<int> closed)
    {
        ReadExits();
        int choice = ExitRules.Choose(_exits.Select(entry => entry.Place.Position).ToArray(), i => IsOpen(_exits[i].Exit) && !closed.Contains(_exits[i].Place.Id), from, () => UnityEngine.Random.value);
        return choice < 0 ? null : _exits[choice].Place;
    }

    public bool AnyOpen(HashSet<int> closed) => _exits.Exists(entry => !closed.Contains(entry.Place.Id) && IsOpen(entry.Exit));

    public float Wait(ErrandPlace place) => ExitRules.Wait(Find(place)?.Settings?.ExfiltrationTime ?? 0, Settings);

    public bool IsOpen(ErrandPlace place) => Find(place) is { } exit && IsOpen(exit);

    /// <summary>At the exit itself bots may leave before everybody's eyes, like players. Elsewhere nobody may see it.</summary>
    public bool MayVanish(BotHandle bot, ErrandPlace place)
    {
        if (!_far.Contains(place))
        {
            return true;
        }

        Vector3 body = bot.Position();
        return players.All(eyes => Vector3.Distance(eyes, body) > SeenWithin || !Muster.IsInSight(eyes, body));
    }

    public void Leave(BotHandle bot, ErrandPlace place) => _leaving.Enqueue((bot, place.Name));

    /// <summary>Outside of all loops over bots, because the game removes the bot at once. One per call: it costs milliseconds.</summary>
    public void Update()
    {
        // At the start already, so that every report shows whether bots can leave this map.
        if (!_read && (_waits++ >= MostWaits || walkable().Any()))
        {
            ReadExits();
        }

        if (!_leaving.TryDequeue(out var next) || !next.Bot.IsAlive() || Left.ContainsKey(next.Bot.Id))
        {
            return;
        }

        release(next.Bot, "leaves the raid");
        Left.Add(next.Bot.Id, next.Exit);
        try
        {
            next.Bot.Leave(bots.Values);
            note($"Errand: bot {next.Bot.Id} ({next.Bot.BotType}) left the raid through {next.Exit}");
        }
        catch (Exception error)
        {
            Failed++;
            note($"Errand: bot {next.Bot.Id} could not leave: {error.GetType().Name}: {error.Message}");
        }
    }

    private ExfiltrationPoint? Find(ErrandPlace place) => _exits.Find(entry => entry.Place == place).Exit;

    /// <summary>Open to everybody at this moment. Exits with a price, a switch or a car are for players.</summary>
    private static bool IsOpen(ExfiltrationPoint exit) => exit != null && exit.Status == EExfiltrationStatus.RegularMode;

    private void ReadExits()
    {
        if (_read)
        {
            return;
        }

        _read = true;
        var all = Singleton<GameWorld>.Instance.ExfiltrationController?.ExfiltrationPoints;
        for (int i = 0; i < (all?.Length ?? 0); i++)
        {
            ExfiltrationPoint exit = all![i];
            if (exit == null || exit.Settings is not { } settings)
            {
                continue;
            }

            string name = settings.Name ?? "exit";
            int usable = _exits.Count;
            if (exit.HasRequirements || settings.ExfiltrationType != EExfiltrationType.Individual)
            {
                Refused.Add($"{name}: only for players");
            }
            else if (FindGround(exit.transform.position) is { } ground)
            {
                Add(i, name, ground, exit);
            }
            else if (ExitRules.NeedsFlare(name))
            {
                Refused.Add($"{name}: needs a flare");
            }
            else if (FindFarGround(exit.transform.position) is { } edge)
            {
                _far.Add(Add(i, name, edge, exit));
            }
            else
            {
                Refused.Add($"{name}: no safe ground around it");
            }

            OnMap.Add((NameInGame(name), BotHandle.ToCore(exit.transform.position), _exits.Count > usable));
        }

        note($"Errand: {_exits.Count} of {all?.Length ?? 0} exits suit bots: {string.Join(", ", _exits.Select(entry => FormattableString.Invariant($"{entry.Place.Name} ({entry.Exit.Status}{(_far.Contains(entry.Place) ? $", bots can walk up to {Vector3.Distance(entry.Exit.transform.position, BotHandle.ToUnity(entry.Place.Position)):F0} m from it" : "")})")))}; not: {string.Join(", ", Refused)}");
    }

    /// <summary>In the language of the game, such as "Emercom Checkpoint" for "Unity_free_exit".</summary>
    private static string NameInGame(string name)
    {
        try
        {
            return LocalizationExtensions.Localized(name, (string)null!) is { Length: > 0 } known ? known : name;
        }
        catch (Exception)
        {
            return name;
        }
    }

    private ErrandPlace Add(int index, string name, Vector3 ground, ExfiltrationPoint exit)
    {
        // Numbers below zero never clash with those of the planner.
        var place = new ErrandPlace(-100 - index, name, BotHandle.ToCore(ground)) { Kind = PlaceKind.Exit };
        _exits.Add((place, exit));
        return place;
    }

    /// <summary>
    /// The edge of the walkable ground towards an exit that lies beyond it. Only ground with a complete way to a place where the
    /// game puts bots counts, because there are islands that nobody can reach. Without any, that place itself has to do.
    /// </summary>
    private Vector3? FindFarGround(Vector3 middle)
    {
        Vec3 exit = BotHandle.ToCore(middle);
        Vec3? nearest = null;
        float least = ExitRules.Farthest;
        foreach (Vec3 point in walkable())
        {
            float distance = point.DistanceTo(exit);
            if (distance < least && !dangers.IsNear(point, DangerMap.WalkMargin))
            {
                (nearest, least) = (point, distance);
            }
        }

        if (nearest is not { } known || !NavMesh.SamplePosition(BotHandle.ToUnity(known), out NavMeshHit start, SampleRadius, NavMesh.AllAreas))
        {
            return null;
        }

        int checks = 0;
        var way = new NavMeshPath();
        foreach (Vec3 point in ExitRules.FarAround(exit))
        {
            if (checks >= MostWayChecks || point.DistanceTo(exit) >= least)
            {
                break;
            }

            if (NavMesh.SamplePosition(BotHandle.ToUnity(point), out NavMeshHit ground, SampleRadius, NavMesh.AllAreas)
                && !dangers.IsNear(BotHandle.ToCore(ground.position), DangerMap.WalkMargin))
            {
                checks++;
                if (NavMesh.CalculatePath(start.position, ground.position, NavMesh.AllAreas, way) && way.status == NavMeshPathStatus.PathComplete)
                {
                    return ground.position;
                }
            }
        }

        return start.position;
    }

    private Vector3? FindGround(Vector3 middle)
    {
        foreach (float ring in Rings)
        {
            for (int i = 0; i < (ring == 0 ? 1 : Directions); i++)
            {
                float angle = i * Mathf.PI * 2 / Directions;
                foreach (float height in Heights)
                {
                    Vector3 point = middle + new Vector3(Mathf.Cos(angle) * ring, height, Mathf.Sin(angle) * ring);
                    if (NavMesh.SamplePosition(point, out NavMeshHit ground, SampleRadius, NavMesh.AllAreas)
                        && !dangers.IsNear(BotHandle.ToCore(ground.position), DangerMap.WalkMargin))
                    {
                        return ground.position;
                    }
                }
            }
        }

        return null;
    }
}
