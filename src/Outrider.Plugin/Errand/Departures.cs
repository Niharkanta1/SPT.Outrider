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
    private const int FirstSwitchId = -10_100;

    /// <summary>Looks at the start of a raid that wait for the game to know its areas for bots.</summary>
    private const int MostWaits = 300;
    private const float SeenWithin = 400;
    private const int LongestChain = 10;
    private const int MostEvents = 80;
    private static readonly ExitSettings Settings = new();
    private readonly List<(ErrandPlace Place, ExfiltrationPoint Exit)> _exits = [];
    private readonly Dictionary<IntPtr, float?> _times = [];
    private readonly Queue<(BotHandle Bot, string Exit)> _leaving = new();
    private readonly HashSet<ErrandPlace> _far = [];

    /// <summary>Exits that need a switch, and the switch. The switch of the game is never touched: Fika would not tell the others.</summary>
    private readonly Dictionary<ErrandPlace, (ErrandPlace Place, Vector3 At)> _switches = [];
    private readonly HashSet<ErrandPlace> _switchedOn = [];

    /// <summary>Who goes to the switch of an exit, and since when somebody waits at the closed exit.</summary>
    private readonly Dictionary<ErrandPlace, BotHandle> _workers = [];
    private readonly Dictionary<ErrandPlace, float> _waitedSince = [];
    private readonly float _begin = ExitRules.Begin(raidLength, Settings);
    private bool _read;
    private int _waits;

    /// <summary>Bots that left the raid alive, and the exit they took.</summary>
    public Dictionary<int, string> Left { get; } = [];

    public int Began { get; set; }

    /// <summary>What happened on the ways home, for the report: a headless client records nothing else about them.</summary>
    public List<(float At, int Bot, string Exit, string What)> Events { get; } = [];

    /// <summary>Exits with a switch and where bots stand to work it.</summary>
    public IEnumerable<string> SwitchPlaces => _switches.Select(entry => FormattableString.Invariant($"{entry.Key.Name} at {entry.Value.Place.Position.X:F0} {entry.Value.Place.Position.Y:F0} {entry.Value.Place.Position.Z:F0}"));

    /// <summary>Exits that bots can use at all, whether open now or not.</summary>
    public int Count => _exits.Count;

    /// <summary>Every exit for the recording: with its name in the game, where it really is, and whether bots use it.</summary>
    public List<(string Name, Vec3 Position, bool ForBots)> OnMap { get; } = [];

    public IEnumerable<ErrandPlace> Places => _exits.Select(entry => entry.Place);

    public int Failed { get; private set; }

    /// <summary>Exits that bots do not use, and why.</summary>
    public List<string> Refused { get; } = [];

    /// <summary>Exits that bots have opened for themselves with a switch.</summary>
    public IEnumerable<string> SwitchedOn => _switchedOn.Select(exit => exit.Name);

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

    /// <param name="closed">Exits and switches that this bot could not reach.</param>
    /// <returns>An open exit, or else the switch of one, or a closed one whose switch another group goes to.</returns>
    public ErrandPlace? Choose(BotHandle bot, Vec3 from, HashSet<int> closed, float now)
    {
        ReadExits();
        int choice = ExitRules.Choose(_exits.Select(entry => entry.Place.Position).ToArray(), i => IsOpen(_exits[i].Place) && !closed.Contains(_exits[i].Place.Id),
            i => CanSwitchOn(_exits[i], closed), from, () => UnityEngine.Random.value);
        if (choice < 0)
        {
            return null;
        }

        ErrandPlace exit = _exits[choice].Place;
        bool open = IsOpen(exit);
        if (ExitRules.GoesToSwitch(open, _workers.TryGetValue(exit, out BotHandle? worker) && worker != bot && worker.IsAlive() && !Left.ContainsKey(worker.Id)))
        {
            _workers[exit] = bot;
            Tell(bot, exit.Name, "sets off for the switch", now);
            return _switches[exit].Place;
        }

        Tell(bot, exit.Name, open ? "sets off" : "sets off, another group goes to the switch", now);
        return exit;
    }

    /// <summary>For the report.</summary>
    public void Tell(BotHandle bot, string exit, string what, float now)
    {
        if (Events.Count < MostEvents)
        {
            Events.Add((now, bot.Id, exit, what));
        }
    }

    /// <summary>For a bot at a closed exit.</summary>
    /// <returns>True while it is worth waiting there.</returns>
    public bool WaitsForSwitch(BotHandle bot, ErrandPlace exit, float now)
    {
        if (!_switches.ContainsKey(exit) || Find(exit) is not { } real || real.Status == EExfiltrationStatus.NotPresent)
        {
            return false;
        }

        if (!_waitedSince.TryGetValue(exit, out float since))
        {
            _waitedSince.Add(exit, since = now);
        }

        if (ExitRules.OpensByItself(since, now) && _switchedOn.Add(exit))
        {
            Tell(bot, exit.Name, "opened after a long wait", now);
        }

        return true;
    }

    public bool AnyOpen(HashSet<int> closed) => _exits.Exists(entry => (!closed.Contains(entry.Place.Id) && IsOpen(entry.Place)) || CanSwitchOn(entry, closed));

    /// <summary>Where to look while working at this switch; null for a real exit.</summary>
    public Vector3? SwitchAt(ErrandPlace place)
    {
        foreach ((ErrandPlace known, Vector3 at) in _switches.Values)
        {
            if (known == place)
            {
                return at;
            }
        }

        return null;
    }

    /// <summary>The bot has worked at the switch: its exit is open for bots until the end of the raid.</summary>
    /// <returns>The exit.</returns>
    public ErrandPlace SwitchOn(BotHandle bot, ErrandPlace place, float now)
    {
        ErrandPlace exit = _switches.First(entry => entry.Value.Place == place).Key;
        if (_switchedOn.Add(exit))
        {
            Tell(bot, exit.Name, "switched it on", now);
            note($"Errand: bot {bot.Id} ({bot.BotType}) switched on {exit.Name} for bots");
        }

        return exit;
    }

    public float Wait(ErrandPlace place) => ExitRules.Wait(Find(place)?.Settings?.ExfiltrationTime ?? 0, Settings);

    public bool IsOpen(ErrandPlace place) => Find(place) is { } exit && (IsOpen(exit) || (_switchedOn.Contains(place) && exit != null && exit.Status != EExfiltrationStatus.NotPresent));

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
    public void Update(float now)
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
        Tell(next.Bot, next.Exit, "left the raid", now);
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

    /// <summary>Open to everybody at this moment. Exits with a price or a car are for players.</summary>
    private static bool IsOpen(ExfiltrationPoint exit) => exit != null && exit.Status == EExfiltrationStatus.RegularMode;

    private bool CanSwitchOn((ErrandPlace Place, ExfiltrationPoint Exit) entry, HashSet<int> closed) =>
        _switches.TryGetValue(entry.Place, out var needed) && !closed.Contains(entry.Place.Id) && !closed.Contains(needed.Place.Id)
        && entry.Exit != null && entry.Exit.Status != EExfiltrationStatus.NotPresent;

    /// <summary>The first switch of the chain that opens an exit, such as the power for a door.</summary>
    private static Switch? FirstSwitch(ExfiltrationPoint exit)
    {
        Switch? first = exit.Switch;
        for (int i = 0; i < LongestChain && first != null && first.PreviousSwitch != null; i++)
        {
            first = first.PreviousSwitch;
        }

        return first == null ? null : first;
    }

    private static bool NeedsOnlySwitch(ExfiltrationPoint exit, ExitTriggerSettings settings) =>
        ExitRules.NeedsOnlySwitch((exit.Requirements ?? Array.Empty<ExfiltrationRequirement>()).Select(need => need.Requirement.ToString()).ToArray(), exit.Switch != null, settings.ExfiltrationType == EExfiltrationType.Individual);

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
            Switch? power = NeedsOnlySwitch(exit, settings) ? FirstSwitch(exit) : null;
            Vector3? atSwitch = power is null ? null : FindGround(power.transform.position);
            if (power is not null && atSwitch is null)
            {
                Refused.Add($"{name}: no safe ground around its switch");
            }
            else if (power is null && (exit.HasRequirements || settings.ExfiltrationType != EExfiltrationType.Individual))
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

            if (power is not null && atSwitch is { } stand && _exits.Count > usable)
            {
                _switches.Add(_exits[^1].Place, (new ErrandPlace(FirstSwitchId - i, $"switch of {name}", BotHandle.ToCore(stand)) { Kind = PlaceKind.Exit }, power.transform.position));
            }

            OnMap.Add((NameInGame(name), BotHandle.ToCore(exit.transform.position), _exits.Count > usable));
        }

        note($"Errand: {_exits.Count} of {all?.Length ?? 0} exits suit bots: {string.Join(", ", _exits.Select(entry => FormattableString.Invariant($"{entry.Place.Name} ({entry.Exit.Status}{(_switches.TryGetValue(entry.Place, out var needed) ? FormattableString.Invariant($", switch at {needed.At.x:F0} {needed.At.y:F0} {needed.At.z:F0}") : "")}{(_far.Contains(entry.Place) ? $", bots can walk up to {Vector3.Distance(entry.Exit.transform.position, BotHandle.ToUnity(entry.Place.Position)):F0} m from it" : "")})")))}; not: {string.Join(", ", Refused)}");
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
