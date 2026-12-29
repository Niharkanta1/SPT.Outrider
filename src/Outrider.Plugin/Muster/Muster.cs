using EFT;
using Outrider.Core;
using UnityEngine;
using UnityEngine.AI;

namespace Outrider.Plugin;

/// <summary>
/// Bot placement. The game fills the map at the start; this brings more groups later, far from every player and out of sight,
/// and keeps the numbers of PMCs and scavs up. It uses player positions only to keep bots away from them.
/// </summary>
internal sealed class Muster(MapPlan map, MusterPlanner planner, BotWaves waves, IReadOnlyDictionary<int, BotHandle> bots, IReadOnlyList<Vector3> players, Hostility hostility, DangerMap dangers, Func<IReadOnlyList<Vec3>> hotPlaces, Action<BotHandle, string> release, Action<string> note)
{
    private const float Interval = 5;
    private const float WhileTooMany = 1;
    private const float WhileOpening = 2;

    /// <summary>Scavs come right after the PMCs, or at this time when there are none.</summary>
    private const float ScavsAtLatest = 40;
    private const float HotAtLeast = 0.5f;
    private const float LeavesBeyond = 150;
    private const float SightChecksWithin = 400;

    /// <summary>The game brings the PMCs of the start together; after this pause all of them are there.</summary>
    private const float SpreadAfter = 1.5f;
    private const float SpreadWithin = 60;
    private const float LeaderAfter = 1;
    private const float FilledAfter = 300;
    private const float PairInterval = 60;
    private const float SlowFrameMs = 25;
    private const float SlowFor = 30;
    private const float SmoothingMs = 10000;
    private const float ReusePointAfter = 300;
    private const float GroupRadius = 40;
    private const float LongestWait = 180;
    private const float EyeHeight = 1.5f;
    private const int MostSightChecks = 16;

    /// <summary>After this many tries a group no longer insists on a place where player scavs come in.</summary>
    private const int PickyTries = 2;

    /// <summary>The ground at the starts is looked at in the first seconds. The groups do not wait longer than this for it.</summary>
    private const float LongestLook = 15;
    private const float SeenFrom = 200;
    private const float MemberDistance = 2;
    private readonly List<BotWaves.Group> _groups = [];
    private readonly List<Vec3> _players = [];
    private readonly List<Vec3> _pmcs = [];
    private readonly List<Vec3> _others = [];
    private float _next;
    private float _nextPairs;
    private double _frameMs;
    private float? _spreadAt;
    private Queue<List<Starter>>? _spread;
    private readonly StartGround _ground = new(waves, dangers, note);
    private float _slowSince = -1;
    private NonWavesSpawnScenario[]? _native;
    private IReadOnlyList<Vec3> _hot = [];

    /// <summary>Every group ordered, for the raid report.</summary>
    public IReadOnlyList<BotWaves.Group> Groups => _groups;

    public MapPlan Map => map;

    public Hostility Hostility => hostility;

    /// <summary>How often each attitude between PMCs and scavs was seen, with the game's rule behind it.</summary>
    public Dictionary<string, int> Attitudes { get; } = [];

    /// <summary>Living PMCs and scavs from the sixth minute on, when the first refill should be over.</summary>
    public (SampleStats Pmcs, SampleStats Scavs, int Fewest, int FewestPmcs, int Enough, int EnoughPmcs) Kept { get; private set; } = (new(), new(), int.MaxValue, int.MaxValue, 0, 0);

    public float SlowSeconds { get; private set; }

    /// <summary>Distant scavs that left to keep the limit.</summary>
    public int SentAway { get; private set; }

    /// <summary>Most living bots at once after the first minute.</summary>
    public int Peak { get; private set; }

    /// <summary>PMC groups at the start, those not at a start of players or too close to somebody, and those that got another place.</summary>
    public (int Groups, int Misplaced, int Moved) Spread { get; private set; }

    /// <summary>Metres between the two closest PMC groups of the start, after all were moved; 0 for fewer than two.</summary>
    public float ClosestPmcs { get; private set; }

    /// <summary>Later groups of player scavs, and those that came in where player scavs do.</summary>
    public (int All, int AtScavStart) Latecomers { get; private set; }

    /// <summary>Scav groups that got a place, those near a hot place, and those at the edge of the map.</summary>
    public (int All, int Hot, int Edge) ScavPlaces { get; private set; }

    /// <summary>When the first scavs were ordered, and when the map had its scavs for the first time; 0 while not.</summary>
    public (float First, float Full) Opened { get; private set; }

    /// <summary>Later groups of PMCs, and those that came in where players start.</summary>
    public (int All, int AtStart) LaterPmcs { get; private set; }

    /// <summary>PMC and scav pairs looked at, and those where the PMC or the scav counts the other as an enemy.</summary>
    public (int Seen, int PmcHostile, int ScavHostile) Pairs { get; private set; }

    /// <summary>Pairs of PMCs of the same side in different groups, and how many of them the game takes for enemies.</summary>
    public (int Seen, int Hostile) SameSide { get; private set; }

    public void Frame(double milliseconds) => _frameMs += (milliseconds - _frameMs) * Math.Min(1, milliseconds / SmoothingMs);

    /// <summary>About ten times a second.</summary>
    public void Update(float now)
    {
        _ground.Step();
        MoveOneApart(now);
        SettlePmcs(now);
        NameLeader(now);
        if (now < _next)
        {
            return;
        }

        bool placed = (_spread is not null && _spreadAt is null) || now >= ScavsAtLatest;
        _next = now + (planner.Opening ? WhileOpening : Interval);
        waves.Limit(map.MostBots);
        if (placed)
        {
            TakeOverScavs();
        }

        _slowSince = _frameMs <= SlowFrameMs ? -1 : _slowSince < 0 ? now : _slowSince;
        bool slow = _slowSince >= 0 && now - _slowSince >= SlowFor;
        SlowSeconds += slow ? Interval : 0;
        hostility.Judge(bots.Values.Where(bot => bot.IsAlive()));
        (int pmcs, int scavs, int all) = Count(now);
        if (now > FilledAfter)
        {
            var kept = Kept;
            kept.Pmcs.Add(pmcs);
            kept.Scavs.Add(scavs);
            Kept = kept with
            {
                Fewest = Math.Min(kept.Fewest, scavs),
                FewestPmcs = Math.Min(kept.FewestPmcs, pmcs),
                Enough = kept.Enough + (scavs >= map.LeastScavs || all >= map.MostBots - 1 ? 1 : 0),
                EnoughPmcs = kept.EnoughPmcs + (pmcs >= map.LeastPmcs ? 1 : 0),
            };
        }

        if (now >= _nextPairs)
        {
            _nextPairs = now + PairInterval;
            CountEnemies();
        }

        Peak = now > SpreadWithin ? Math.Max(Peak, all) : 0;
        var view = new MusterView(now, pmcs, scavs, all, slow, placed);
        if (planner.Surplus(view) > 0 && SendOneAway())
        {
            _next = now + WhileTooMany;
        }

        if (planner.Next(view) is { } order)
        {
            Opened = Opened with { First = Opened.First == 0 && order.Kind == BotGroup.Scav ? now : Opened.First };
            Bring(order.Kind, order.Size, order.Reason, now, order.PlayerScavs);
        }

        Opened = Opened with { Full = Opened.Full == 0 && !planner.Opening ? now : Opened.Full };
    }

    /// <summary>The game's own refill puts scavs anywhere, also at the edge. From here on only Outrider brings them.</summary>
    private void TakeOverScavs()
    {
        if (_native is not null)
        {
            return;
        }

        _native = PlaceFinder.All<NonWavesSpawnScenario>().ToArray();
        foreach (NonWavesSpawnScenario refill in _native)
        {
            refill.Stop();
        }

        note($"Muster: the game's own refill of scavs stopped ({_native.Length})");
    }

    /// <summary>When Muster fails, the game fills the map again.</summary>
    public void GiveBack()
    {
        foreach (NonWavesSpawnScenario refill in _native ?? [])
        {
            if (refill != null)
            {
                refill._started = true;
            }
        }
    }

    /// <summary>Orders a group for a place that passes all checks.</summary>
    public BotWaves.Group Bring(BotGroup kind, int size, string reason, float now, bool playerScavs = false)
    {
        WildSpawnType type = kind == BotGroup.Scav ? WildSpawnType.assault
            : UnityEngine.Random.value < 0.5f ? WildSpawnType.pmcBEAR : WildSpawnType.pmcUSEC;
        note($"Muster: {size} {type}, {reason}");
        BotWaves.Group group = waves.Order(type, size, tries =>
        {
            BotWaves.PlaceSet places = playerScavs && tries < PickyTries && waves.Latecomers.Areas.Count > 0 ? waves.Latecomers : waves.Ordinary;
            var spot = Choose(places, size);
            if (kind == BotGroup.Scav && spot is { } chosen)
            {
                Vec3 at = places.Areas[chosen.Area][chosen.Points[0]];
                ScavPlaces = (ScavPlaces.All + 1, ScavPlaces.Hot + (MusterPlaces.Heat(at, _hot) >= HotAtLeast ? 1 : 0), ScavPlaces.Edge + (EdgeOf(places).Contains((chosen.Area, chosen.Points[0])) ? 1 : 0));
            }

            Latecomers = playerScavs && spot is not null ? (Latecomers.All + 1, Latecomers.AtScavStart + (places == waves.Latecomers ? 1 : 0)) : Latecomers;
            return (places, spot);
        });
        group.PlayerScavs = playerScavs;
        group.Time = now;
        group.Reason = reason;
        _groups.Add(group);
        return group;
    }

    /// <summary>True when somebody at one place could see a bot standing at the other.</summary>
    public static bool IsInSight(Vector3 eyes, Vector3 place)
    {
        int walls = LayersMaskController.HighPolyWithTerrainMask.value;
        Vector3 from = eyes + (Vector3.up * EyeHeight);
        return !Physics.Linecast(from, place + (Vector3.up * EyeHeight), walls) || !Physics.Linecast(from, place + (Vector3.up * 0.7f), walls);
    }

    private (int Pmcs, int Scavs, int All) Count(float now)
    {
        int pmcs = 0;
        int scavs = 0;
        int all = 0;
        foreach (BotHandle bot in bots.Values)
        {
            if (!bot.IsAlive())
            {
                continue;
            }

            all++;
            pmcs += bot.Group == BotGroup.Pmc ? 1 : 0;
            scavs += IsPlainScav(bot) ? 1 : 0;
        }

        foreach (BotWaves.Group group in _groups)
        {
            // Ordered, but not in the raid yet. After a while they will not come any more.
            int missing = group.Error is null && now - group.Time < LongestWait ? group.Count - group.Arrived : 0;
            all += missing;
            pmcs += group.Type == WildSpawnType.assault ? 0 : missing;
            scavs += group.Type == WildSpawnType.assault ? missing : 0;
        }

        return (pmcs, scavs, all);
    }

    /// <summary>The farthest calm scav that no player can see leaves without a body. One at a time, because it costs milliseconds.</summary>
    private bool SendOneAway()
    {
        BotHandle? farthest = null;
        float most = LeavesBeyond;
        foreach (BotHandle bot in bots.Values)
        {
            if (!IsPlainScav(bot) || bot.Wanders || !bot.IsAlive() || !(bot.Asleep || bot.IsCalmFor(5)) || players.Count == 0)
            {
                continue;
            }

            Vector3 place = bot.Position();
            float distance = players.Min(player => Vector3.Distance(player, place));
            if (distance > most && (distance > SightChecksWithin || players.All(player => !IsInSight(player, place))))
            {
                (farthest, most) = (bot, distance);
            }
        }

        if (farthest is null)
        {
            return false;
        }

        release(farthest, "too many bots");
        farthest.Leave(bots.Values);
        SentAway++;
        return true;
    }

    /// <summary>Moves PMC groups of the start to where players start, away from each other and from the players, one group per call.</summary>
    private void MoveOneApart(float now)
    {
        if (_spreadAt is not { } at || now < at || (!_ground.Ready && now < at + LongestLook))
        {
            return;
        }

        if (_spread is null)
        {
            Starter[] pmcs = ReadPmcs();
            _spread = new Queue<List<Starter>>(SpreadRules.Misplaced(pmcs, waves.Starts.Areas.SelectMany(points => points).ToArray(), players.Select(BotHandle.ToCore).ToArray(), map.Distance));
            Spread = (SpreadRules.Units(pmcs).Count, _spread.Count, 0);
        }

        if (!_spread.TryDequeue(out List<Starter>? unit))
        {
            _spreadAt = null;
            MeasureSpread();
            return;
        }

        // The game brings followers back to their leader, so a part without one would not stay where it is put.
        if (unit.TrueForAll(member => !bots.TryGetValue(member.Bot, out BotHandle? bot) || !bot.IsAlive() || bot.HasLeader()))
        {
            return;
        }

        HashSet<int> waiting = _spread.SelectMany(other => other).Select(member => member.Bot).ToHashSet();
        BotHandle[] members = unit.Select(member => bots.GetValueOrDefault(member.Bot)).OfType<BotHandle>().Where(bot => bot.IsAlive()).ToArray();
        if (PutAtStart(members, waiting) is not { } place)
        {
            note($"Muster: no start for the PMC group of bot {unit[0].Bot}; it stays where the game put it");
            return;
        }

        Spread = Spread with { Moved = Spread.Moved + 1 };
        note(FormattableString.Invariant($"Muster: PMC group of {members.Length} (bot {unit[0].Bot}) moved from {unit[0].Position.X:F0}, {unit[0].Position.Z:F0} to {place.X:F0}, {place.Z:F0}, {NearestGroup(place, members, waiting):F0} m from the next PMCs or players"));
    }

    /// <summary>
    /// The game brings later bots only to places of its own bots. PMCs go from there to a start of players as soon as all are in the raid.
    /// </summary>
    private void SettlePmcs(float now)
    {
        BotWaves.Group? group = _groups.Find(entry => !entry.Settled && entry.Type != WildSpawnType.assault && entry.Error is null
            && entry.Ready.Count > 0 && entry.Arrived >= entry.Ready.Count && now >= entry.Time + entry.Seconds + LeaderAfter);
        if (group is null)
        {
            return;
        }

        group.Settled = true;
        BotHandle[] members = bots.Values.Where(bot => bot.IsAlive() && group.Profiles.Contains(bot.ProfileId)).ToArray();
        if (members.Length == 0)
        {
            return;
        }

        Vec3? place = PutAtStart(members, []);
        LaterPmcs = (LaterPmcs.All + 1, LaterPmcs.AtStart + (place is null ? 0 : 1));
        group.Place = place ?? group.Place;
        note(place is { } start
            ? FormattableString.Invariant($"Muster: later PMC group of {members.Length} (bot {members[0].Id}) starts at {start.X:F0}, {start.Z:F0}, {NearestGroup(start, members, []):F0} m from the next PMCs or players")
            : $"Muster: no start for the later PMC group of bot {members[0].Id}; it stays where the game put it");
    }

    /// <param name="waiting">Bots that get another place soon, so where they are now does not matter.</param>
    /// <returns>Where the group is now; null when no start is good.</returns>
    private Vec3? PutAtStart(BotHandle[] members, HashSet<int> waiting)
    {
        IReadOnlyList<Vec3> places = _ground.Places;
        if (places.Count == 0 || members.Length == 0)
        {
            return null;
        }

        List<Vec3> others = OtherGroups(members, waiting);
        Vec3[] scavs = bots.Values.Where(bot => bot.IsAlive() && bot.Group != BotGroup.Pmc).Select(bot => BotHandle.ToCore(bot.Position())).ToArray();
        Vec3[] ranked = StartRules.Rank(places, others, scavs, () => UnityEngine.Random.value).Select(i => places[i])
            .Where(place => players.All(player => Vector3.Distance(player, BotHandle.ToUnity(place)) >= map.Distance)).ToArray();

        // On open maps every start may be in view. Then a distant one is better than the middle of the map.
        Vec3? chosen = Find(place => players.All(eyes => !IsInSight(eyes, BotHandle.ToUnity(place))))
            ?? Find(place => players.All(eyes => Vector3.Distance(eyes, BotHandle.ToUnity(place)) >= SeenFrom));
        if (chosen is not { } start)
        {
            return null;
        }

        Vector3 middle = BotHandle.ToUnity(start);
        for (int i = 0; i < members.Length; i++)
        {
            Vector3 place = middle;
            if (i > 0)
            {
                // Ends at the edge of the ground, so nobody lands behind a wall.
                float angle = i * Mathf.PI * 2 / members.Length;
                NavMesh.Raycast(middle, middle + new Vector3(Mathf.Cos(angle) * MemberDistance, 0, Mathf.Sin(angle) * MemberDistance), out NavMeshHit edge, NavMesh.AllAreas);
                place = float.IsFinite(edge.position.x) && Vector3.Distance(edge.position, middle) <= MemberDistance * 2 ? edge.position : middle;
            }

            members[i].PutAt(place);
            members[i].Home = BotHandle.ToCore(place);
        }

        return start;

        Vec3? Find(Func<Vec3, bool> good)
        {
            foreach (Vec3 place in ranked)
            {
                if (good(place))
                {
                    return place;
                }
            }

            return null;
        }
    }

    /// <summary>Players and PMCs that are not among the members.</summary>
    private List<Vec3> OtherGroups(BotHandle[] members, HashSet<int> waiting) =>
        players.Select(BotHandle.ToCore).Concat(bots.Values
            .Where(bot => bot.Group == BotGroup.Pmc && bot.IsAlive() && !waiting.Contains(bot.Id) && !members.Contains(bot))
            .Select(bot => BotHandle.ToCore(bot.Position()))).ToList();

    private float NearestGroup(Vec3 place, BotHandle[] members, HashSet<int> waiting) =>
        OtherGroups(members, waiting) is { Count: > 0 } others ? MusterPlaces.Nearest(place, others) : 0;

    private void MeasureSpread()
    {
        List<List<Starter>> units = SpreadRules.Units(ReadPmcs());
        float closest = float.MaxValue;
        for (int i = 1; i < units.Count; i++)
        {
            closest = Math.Min(closest, MusterPlaces.Nearest(units[i][0].Position, units.Take(i).Select(unit => unit[0].Position).ToArray()));
        }

        ClosestPmcs = units.Count > 1 ? closest : 0;
    }

    private Starter[] ReadPmcs() => bots.Values.Where(bot => bot.Group == BotGroup.Pmc && bot.IsAlive())
        .Select(bot => new Starter(bot.Id, bot.GroupPointer, BotHandle.ToCore(bot.Position()), LeaderOf(bot))).ToArray();

    /// <summary>
    /// Our groups arrive bot by bot, so the game names no leader for them, and everybody would go its own way.
    /// PMCs and player scavs need one; scavs guard anyway.
    /// </summary>
    private void NameLeader(float now)
    {
        BotWaves.Group? group = _groups.Find(entry => entry.Following is null && entry.Error is null && entry.Ready.Count > 1 && entry.Arrived >= entry.Ready.Count
            && now >= entry.Time + entry.Seconds + LeaderAfter);
        if (group is null)
        {
            return;
        }

        group.Following = 0;
        BotHandle[] members = bots.Values.Where(bot => bot.Wanders && bot.IsAlive() && group.Profiles.Contains(bot.ProfileId)).ToArray();
        if (members.Length < 2)
        {
            return;
        }

        try
        {
            group.Following = members[0].Lead(members[1..]);
            note($"Muster: bot {members[0].Id} leads its group; {group.Following} of {members.Length - 1} follow");
        }
        catch (Exception error)
        {
            note($"Muster: no leader for the group of bot {members[0].Id}: {error.Message}");
        }
    }

    /// <returns>The number of the bot it follows, or 0.</returns>
    private int LeaderOf(BotHandle bot) =>
        bot.LeaderBody() is { } body && bots.Values.FirstOrDefault(other => other.HasBody(body)) is { } leader ? leader.Id : 0;

    private static bool IsPlainScav(BotHandle bot) => bot.Group == BotGroup.Scav && !bot.Protected;

    public void Arrived(BotHandle bot, float now)
    {
        if (bot.Group == BotGroup.Pmc && now < SpreadWithin && _spread is null)
        {
            _spreadAt = now + SpreadAfter;
        }

        foreach (BotWaves.Group group in _groups)
        {
            if (group.Profiles.Contains(bot.ProfileId))
            {
                group.Arrived++;
                group.Seconds = now - group.Time;
                if (group.PlayerScavs)
                {
                    bot.Wanders = true;
                    bot.SearchLimit = float.MaxValue;
                }
            }
        }
    }

    /// <summary>Called when the bots are ready, because everybody moves in the meantime.</summary>
    private (int Area, int[] Points)? Choose(BotWaves.PlaceSet places, int size)
    {
        IReadOnlyList<IReadOnlyList<Vec3>> areas = places.Areas;
        ReadPositions();
        _hot = hotPlaces();
        HashSet<(int Area, int Point)> edge = EdgeOf(places);
        float now = Time.time;
        var ranked = new List<(bool Edge, float Score, int Area, int Point)>();
        for (int area = 0; area < areas.Count; area++)
        {
            for (int point = 0; point < areas[area].Count; point++)
            {
                bool fresh = !places.Used.TryGetValue((area, point), out float usedAt) || now - usedAt >= ReusePointAfter;
                if (fresh && MusterPlaces.Score(areas[area][point], map.Distance, _players, _pmcs, _others, Dice, places.Uses.GetValueOrDefault(area), MusterPlaces.Heat(areas[area][point], _hot)) is { } score)
                {
                    ranked.Add((edge.Contains((area, point)), score, area, point));
                }
            }
        }

        foreach ((_, _, int area, int first) in ranked.OrderBy(entry => entry.Edge).ThenByDescending(entry => entry.Score).Take(MostSightChecks))
        {
            if (!IsGood(areas[area][first]))
            {
                continue;
            }

            Vec3 centre = areas[area][first];
            int[] points = ranked.Where(entry => entry.Area == area && entry.Point != first && areas[area][entry.Point].DistanceTo(centre) <= GroupRadius)
                .Select(entry => entry.Point).Where(point => IsGood(areas[area][point])).Take(size - 1).Prepend(first).ToArray();
            foreach (int point in points)
            {
                places.Used[(area, point)] = now;
            }

            places.Uses[area] = places.Uses.GetValueOrDefault(area) + 1;
            return (area, Enumerable.Range(0, size).Select(i => points[i % points.Length]).ToArray());
        }

        return null;

        static float Dice() => UnityEngine.Random.value;
    }

    /// <summary>Looks at all points once per raid.</summary>
    private HashSet<(int Area, int Point)> EdgeOf(BotWaves.PlaceSet places)
    {
        if (places.Edge is { } known)
        {
            return known;
        }

        var edge = new HashSet<(int Area, int Point)>();
        Vec3[] all = waves.Ordinary.Areas.Concat(waves.Starts.Areas).SelectMany(points => points).ToArray();
        for (int area = 0; area < places.Areas.Count; area++)
        {
            for (int point = 0; point < places.Areas[area].Count; point++)
            {
                if (MusterPlaces.IsAtEdge(places.Areas[area][point], all))
                {
                    edge.Add((area, point));
                }
            }
        }

        note($"Muster: {edge.Count} of {places.Areas.Sum(points => points.Count)} points lie at the edge of the map");
        return places.Edge = edge;
    }

    private bool IsGood(Vec3 point)
    {
        var place = new Vector3(point.X, point.Y, point.Z);
        return !dangers.IsNear(point, DangerMap.WalkMargin) && players.All(eyes => !IsInSight(eyes, place)) && NavMesh.SamplePosition(place, out _, 2, NavMesh.AllAreas);
    }

    private void ReadPositions()
    {
        _players.Clear();
        _pmcs.Clear();
        _others.Clear();
        _players.AddRange(players.Select(BotHandle.ToCore));
        foreach (BotHandle bot in bots.Values)
        {
            if (bot.IsAlive())
            {
                (bot.Group == BotGroup.Pmc ? _pmcs : _others).Add(BotHandle.ToCore(bot.Position()));
            }
        }
    }

    /// <summary>Shows whether the hostility setting reaches the bots.</summary>
    public void CountEnemies()
    {
        BotHandle[] living = bots.Values.Where(bot => bot.IsAlive()).ToArray();
        (int seen, int pmcHostile, int scavHostile) = Pairs;
        foreach (BotHandle pmc in living.Where(bot => bot.Group == BotGroup.Pmc))
        {
            foreach (BotHandle scav in living.Where(IsPlainScav))
            {
                seen++;
                pmcHostile += pmc.CountsAsEnemy(scav) ? 1 : 0;
                scavHostile += scav.CountsAsEnemy(pmc) ? 1 : 0;
                Add("PMC to scav: " + pmc.AttitudeTo(scav));
                Add("scav to PMC: " + scav.AttitudeTo(pmc));
            }
        }

        Pairs = (seen, pmcHostile, scavHostile);
        foreach (BotHandle one in living.Where(bot => bot.Group == BotGroup.Pmc))
        {
            foreach (BotHandle other in living.Where(bot => bot.Group == BotGroup.Pmc && bot.BotType == one.BotType && !bot.IsWith(one)))
            {
                SameSide = (SameSide.Seen + 1, SameSide.Hostile + (one.CountsAsEnemy(other) ? 1 : 0));
            }
        }

        void Add(string attitude) => Attitudes[attitude] = Attitudes.GetValueOrDefault(attitude) + 1;
    }
}
