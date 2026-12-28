using EFT;
using EFT.Game.Spawning;
using Outrider.Core;
using UnityEngine;

namespace Outrider.Plugin;

/// <summary>
/// Brings groups of bots into a running raid at chosen places. The server makes their profiles and the game creates the bots
/// in the same way as its own boss groups, which skips the limits for ordinary waves. The scripted test uses it; bot placement will.
/// </summary>
internal sealed class BotWaves(Func<BotsController?> controller, Action<string> note)
{
    private const float ClosestToPlace = 40;
    private const float TryAgain = 20;
    private const int MostTries = 5;
    private readonly List<Group> _loading = [];
    private (List<BotZone> Zones, List<IReadOnlyList<Vec3>> Points)? _areas;

    /// <summary>Where the game lets ordinary bots appear. All of these places can be walked to.</summary>
    public IEnumerable<Vec3> SpawnPoints => controller()?.BotSpawner is { } spawner ? Areas(spawner).Points.SelectMany(points => points) : [];

    /// <summary>Keeps the game itself from bringing more ordinary bots than this. Its bosses and PMCs come anyway.</summary>
    public void Limit(int most)
    {
        if (controller()?.BotSpawner is { } spawner && spawner.MaxBots > most)
        {
            spawner.SetMaxBots(most);
        }
    }

    /// <summary>Places where bots may appear, by area.</summary>
    public IReadOnlyList<IReadOnlyList<Vec3>> AreaPoints => controller()?.BotSpawner is { } spawner ? Areas(spawner).Points : [];

    /// <summary>Asks for bots. They appear some seconds later, because the server has to equip them.</summary>
    /// <param name="closest">No bot appears closer to the place than this, if possible.</param>
    public Group Order(WildSpawnType type, int count, Vector3 near, float? closest = null) =>
        Order(type, count, areas => SpawnChoice.Pick(areas, BotHandle.ToCore(near), count, closest ?? ClosestToPlace));

    /// <param name="choose">Asked when the bots are ready: an area and one of its points per bot, or null to try again later.</param>
    public Group Order(WildSpawnType type, int count, Func<IReadOnlyList<IReadOnlyList<Vec3>>, (int Area, int[] Points)?> choose)
    {
        var group = new Group(type, count, choose);
        if (controller()?.BotSpawner is not { } spawner || spawner._botCreator is not { } creator)
        {
            group.Error = "the game has no bot spawner";
            return group;
        }

        // The game reads the spawn parameters without checking whether there are any.
        var wanted = new GetProfileDataParams(EPlayerSide.Savage, type, BotDifficulty.normal, 0, new BotSpawnParams(), false);

        // Creating a bot costs the game about 7 ms, so every bot is an order of its own. Bots of one side in one area still form one group.
        for (int i = 0; i < count; i++)
        {
            group.Loads.Add(BotCreationData.Create(wanted.Cast<IGetProfileData>(), creator, 1, spawner.Cast<ITokenGetter>()));
        }

        _loading.Add(group);
        return group;
    }

    /// <summary>Call about ten times a second. Never waits for the server, and does at most one costly step.</summary>
    public void Update(float now)
    {
        Group? group = _loading.Find(entry => now >= entry.NextTry && entry.Loads.TrueForAll(load => load.IsCompleted));
        if (group is null)
        {
            return;
        }

        try
        {
            if (group.Spot is null)
            {
                Choose(group, now);
            }
            else
            {
                PlaceNext(group);
            }
        }
        catch (Exception error)
        {
            group.Error = error.Message;
        }

        if (group.Error is not null || (group.Spot is not null && group.Placed >= group.Ready.Count))
        {
            _loading.Remove(group);
            note(group.Error is null
                ? FormattableString.Invariant($"Spawning {group.Placed} {group.Type} in {group.Zone}; choosing took {group.ChooseMs:F1} ms, longest order {group.OrderMs:F1} ms")
                : $"Spawning {group.Count} {group.Type} failed: {group.Error}");
        }
    }

    private void Choose(Group group, float now)
    {
        long started = System.Diagnostics.Stopwatch.GetTimestamp();
        if (group.Ready.Count == 0)
        {
            foreach (Il2CppSystem.Threading.Tasks.Task<BotCreationData> load in group.Loads)
            {
                if (!load.IsFaulted && !load.IsCanceled && load.Result is { Profiles.Count: > 0 } data)
                {
                    group.Ready.Add(data);
                    group.Profiles.Add(data.Profiles[0].Id);
                }
            }

            if (group.Ready.Count == 0)
            {
                group.Error = "the server sent no bots: " + (group.Loads.Find(load => load.IsFaulted)?.Exception?.Message ?? "no reason given");
                return;
            }
        }

        group.Spot = group.Choose(Areas(controller()!.BotSpawner).Points);
        group.ChooseMs += System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        if (group.Spot is null)
        {
            group.NextTry = now + TryAgain;
            group.Error = ++group.Tries >= MostTries ? "no good place" : null;
        }
    }

    private void PlaceNext(Group group)
    {
        long started = System.Diagnostics.Stopwatch.GetTimestamp();
        BotCreationData data = group.Ready[group.Placed];
        (int index, int[] points) = group.Spot!.Value;

        // The game takes only profiles that match the order exactly, and the server decides side and difficulty.
        ProfileInfo info = data.Profiles[0].Info;
        data._profileData = new GetProfileDataParams(info.Side, info.Settings.Role, info.Settings.BotDifficulty, 0, new BotSpawnParams(), false).Cast<IGetProfileData>();
        BotSpawner spawner = controller()!.BotSpawner;
        (List<BotZone> zones, List<IReadOnlyList<Vec3>> areas) = Areas(spawner);
        BotZone area = zones[index];
        var chosen = new Il2CppSystem.Collections.Generic.List<ISpawnPoint>();
        chosen.Add(area.SpawnPoints[points[group.Placed % points.Length]]);
        group.Zone = area.NameZone ?? "a zone";
        group.Place = areas[index][points[0]];
        group.Placed++;
        spawner.SpawnBotsInZoneOnPositions(chosen, area, data, null, new BotSpawnBossAndGroupParams(false, false));
        group.OrderMs = Math.Max(group.OrderMs, System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds);
    }

    /// <summary>Zones do not change during a raid, so they are read once.</summary>
    private (List<BotZone> Zones, List<IReadOnlyList<Vec3>> Points) Areas(BotSpawner spawner)
    {
        if (_areas is { } known)
        {
            return known;
        }

        var zones = new List<BotZone>();
        var areas = new List<IReadOnlyList<Vec3>>();
        for (int i = 0; i < (spawner._allBotZones?.Length ?? 0); i++)
        {
            BotZone zone = spawner._allBotZones![i];
            if (zone != null && !zone.SnipeZone && zone.SpawnPoints is { Length: > 0 } points && zone.PatrolWays is { Length: > 0 })
            {
                zones.Add(zone);
                areas.Add(Enumerable.Range(0, points.Length).Select(index => BotHandle.ToCore(points[index].Position)).ToArray());
            }
        }

        if (zones.Count > 0)
        {
            _areas = (zones, areas);
        }

        return (zones, areas);
    }

    internal sealed class Group(WildSpawnType type, int count, Func<IReadOnlyList<IReadOnlyList<Vec3>>, (int Area, int[] Points)?> choose)
    {
        public WildSpawnType Type { get; } = type;

        public int Count { get; } = count;

        public Func<IReadOnlyList<IReadOnlyList<Vec3>>, (int Area, int[] Points)?> Choose { get; } = choose;

        public (int Area, int[] Points)? Spot { get; set; }

        public double ChooseMs { get; set; }

        /// <summary>Times no place was good.</summary>
        public int Tries { get; set; }

        public float NextTry { get; set; }

        public Vec3 Place { get; set; }

        public float Time { get; set; }

        public string Reason { get; set; } = "";

        /// <summary>Scavs that behave like players.</summary>
        public bool PlayerScavs { get; set; }

        public int Arrived { get; set; }

        /// <summary>Members that follow the first one; null until everybody is there.</summary>
        public int? Following { get; set; }

        /// <summary>From the order until the last bot was there.</summary>
        public float Seconds { get; set; }

        /// <summary>One order per bot.</summary>
        public List<Il2CppSystem.Threading.Tasks.Task<BotCreationData>> Loads { get; } = [];

        /// <summary>Bots that the server has equipped.</summary>
        public List<BotCreationData> Ready { get; } = [];

        public int Placed { get; set; }

        public double OrderMs { get; set; }

        /// <summary>Tells these bots from all others.</summary>
        public HashSet<string> Profiles { get; } = [];

        public string Zone { get; set; } = "-";

        public string? Error { get; set; }
    }
}
