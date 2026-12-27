using EFT;
using Outrider.Core;
using UnityEngine;
using UnityEngine.AI;

namespace Outrider.Plugin;

/// <summary>
/// Bot placement. The game fills the map at the start; this brings more groups later, far from every player and out of sight,
/// and keeps the numbers of PMCs and scavs up. It uses player positions only to keep bots away from them.
/// </summary>
internal sealed class Muster(MapPlan map, MusterPlanner planner, BotWaves waves, IReadOnlyDictionary<int, BotHandle> bots, IReadOnlyList<Vector3> players, Hostility hostility, DangerMap dangers, Action<string> note)
{
    private const float Interval = 5;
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
    private readonly List<BotWaves.Group> _groups = [];
    private readonly Dictionary<(int Area, int Point), float> _used = [];
    private readonly List<Vec3> _players = [];
    private readonly List<Vec3> _pmcs = [];
    private readonly List<Vec3> _others = [];
    private float _next;
    private float _nextPairs;
    private double _frameMs;
    private float _slowSince = -1;

    /// <summary>Every group ordered, for the raid report.</summary>
    public IReadOnlyList<BotWaves.Group> Groups => _groups;

    public MapPlan Map => map;

    public Hostility Hostility => hostility;

    /// <summary>How often each attitude between PMCs and scavs was seen, with the game's rule behind it.</summary>
    public Dictionary<string, int> Attitudes { get; } = [];

    /// <summary>Living PMCs and scavs from the sixth minute on, when the first refill should be over.</summary>
    public (SampleStats Pmcs, SampleStats Scavs, int Fewest, int FewestPmcs, int Enough, int EnoughPmcs) Kept { get; private set; } = (new(), new(), int.MaxValue, int.MaxValue, 0, 0);

    public float SlowSeconds { get; private set; }

    /// <summary>PMC and scav pairs looked at, and those where the PMC or the scav counts the other as an enemy.</summary>
    public (int Seen, int PmcHostile, int ScavHostile) Pairs { get; private set; }

    public void Frame(double milliseconds) => _frameMs += (milliseconds - _frameMs) * Math.Min(1, milliseconds / SmoothingMs);

    /// <summary>About ten times a second.</summary>
    public void Update(float now)
    {
        if (now < _next)
        {
            return;
        }

        _next = now + Interval;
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
                Enough = kept.Enough + (scavs >= map.LeastScavs ? 1 : 0),
                EnoughPmcs = kept.EnoughPmcs + (pmcs >= map.LeastPmcs ? 1 : 0),
            };
        }

        if (now >= _nextPairs)
        {
            _nextPairs = now + PairInterval;
            CountEnemies();
        }

        if (planner.Next(new MusterView(now, pmcs, scavs, all, slow)) is { } order)
        {
            Bring(order.Kind, order.Size, order.Reason, now).PlayerScavs = order.PlayerScavs;
        }
    }

    /// <summary>Orders a group for a place that passes all checks.</summary>
    public BotWaves.Group Bring(BotGroup kind, int size, string reason, float now)
    {
        WildSpawnType type = kind == BotGroup.Scav ? WildSpawnType.assault
            : UnityEngine.Random.value < 0.5f ? WildSpawnType.pmcBEAR : WildSpawnType.pmcUSEC;
        note($"Muster: {size} {type}, {reason}");
        BotWaves.Group group = waves.Order(type, size, areas => Choose(areas, size, now));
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

    private static bool IsPlainScav(BotHandle bot) => bot.Group == BotGroup.Scav && !bot.Protected;

    public void Arrived(BotHandle bot, float now)
    {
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
    private (int Area, int[] Points)? Choose(IReadOnlyList<IReadOnlyList<Vec3>> areas, int size, float ordered)
    {
        ReadPositions();
        float now = Time.time;
        var ranked = new List<(float Score, int Area, int Point)>();
        for (int area = 0; area < areas.Count; area++)
        {
            for (int point = 0; point < areas[area].Count; point++)
            {
                bool fresh = !_used.TryGetValue((area, point), out float usedAt) || now - usedAt >= ReusePointAfter;
                if (fresh && MusterPlaces.Score(areas[area][point], map.Distance, _players, _pmcs, _others, Dice) is { } score)
                {
                    ranked.Add((score, area, point));
                }
            }
        }

        foreach ((_, int area, int first) in ranked.OrderByDescending(entry => entry.Score).Take(MostSightChecks))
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
                _used[(area, point)] = now;
            }

            return (area, Enumerable.Range(0, size).Select(i => points[i % points.Length]).ToArray());
        }

        return null;

        static float Dice() => UnityEngine.Random.value;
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

        void Add(string attitude) => Attitudes[attitude] = Attitudes.GetValueOrDefault(attitude) + 1;
    }
}
