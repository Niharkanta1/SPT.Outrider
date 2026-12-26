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
    private readonly List<Group> _loading = [];
    private (List<BotZone> Zones, List<IReadOnlyList<Vec3>> Points)? _areas;

    /// <summary>Where the game lets ordinary bots appear. All of these places can be walked to.</summary>
    public IEnumerable<Vec3> SpawnPoints => controller()?.BotSpawner is { } spawner ? Areas(spawner).Points.SelectMany(points => points) : [];

    /// <summary>Asks for bots. They appear some seconds later, because the server has to equip them.</summary>
    public Group Order(WildSpawnType type, int count, Vector3 near)
    {
        var group = new Group(type, count, near);
        if (controller()?.BotSpawner is not { } spawner || spawner._botCreator is not { } creator)
        {
            group.Error = "the game has no bot spawner";
            return group;
        }

        // The game reads the spawn parameters without checking whether there are any.
        var wanted = new GetProfileDataParams(EPlayerSide.Savage, type, BotDifficulty.normal, 0, new BotSpawnParams(), false);
        group.Loading = BotCreationData.Create(wanted.Cast<IGetProfileData>(), creator, count, spawner.Cast<ITokenGetter>());
        _loading.Add(group);
        return group;
    }

    /// <summary>Call about ten times a second. Never waits for the server.</summary>
    public void Update()
    {
        for (int i = _loading.Count - 1; i >= 0; i--)
        {
            Group group = _loading[i];
            if (!group.Loading!.IsCompleted)
            {
                continue;
            }

            _loading.RemoveAt(i);
            try
            {
                Place(group);
            }
            catch (Exception error)
            {
                group.Error = error.Message;
            }

            note(group.Error is null
                ? $"Spawning {group.Count} {group.Type} in {group.Zone}"
                : $"Spawning {group.Count} {group.Type} failed: {group.Error}");
        }
    }

    private void Place(Group group)
    {
        if (group.Loading!.IsFaulted || group.Loading.IsCanceled || group.Loading.Result is not { } data)
        {
            group.Error = "the server sent no bots: " + (group.Loading.Exception?.Message ?? "no reason given");
            return;
        }

        var profiles = data.Profiles;
        if (profiles is null || profiles.Count == 0)
        {
            group.Error = "the server sent no bots";
            return;
        }

        for (int i = 0; i < profiles.Count; i++)
        {
            group.Profiles.Add(profiles[i].Id);
        }

        // The game takes only profiles that match the order exactly, and the server decides side and difficulty.
        ProfileInfo info = profiles[0].Info;
        data._profileData = new GetProfileDataParams(info.Side, info.Settings.Role, info.Settings.BotDifficulty, 0, new BotSpawnParams(), false).Cast<IGetProfileData>();
        BotSpawner spawner = controller()!.BotSpawner;
        (List<BotZone> zones, List<IReadOnlyList<Vec3>> areas) = Areas(spawner);
        int count = Math.Min(group.Count, profiles.Count);
        if (SpawnChoice.Pick(areas, BotHandle.ToCore(group.Near), count, ClosestToPlace) is not { } choice)
        {
            group.Error = "this map has no spawn points";
            return;
        }

        BotZone area = zones[choice.Area];
        var chosen = new Il2CppSystem.Collections.Generic.List<ISpawnPoint>();
        foreach (int index in choice.Points)
        {
            chosen.Add(area.SpawnPoints[index]);
        }

        group.Zone = area.NameZone ?? "a zone";
        spawner.SpawnBotsInZoneOnPositions(chosen, area, data, null, new BotSpawnBossAndGroupParams(false, false));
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
        for (int i = 0; i < spawner._allBotZones.Length; i++)
        {
            BotZone zone = spawner._allBotZones[i];
            if (zone != null && !zone.SnipeZone && zone.SpawnPoints is { Length: > 0 } points && zone.PatrolWays is { Length: > 0 })
            {
                zones.Add(zone);
                areas.Add(Enumerable.Range(0, points.Length).Select(index => BotHandle.ToCore(points[index].Position)).ToArray());
            }
        }

        _areas = (zones, areas);
        return _areas.Value;
    }

    internal sealed class Group(WildSpawnType type, int count, Vector3 near)
    {
        public WildSpawnType Type { get; } = type;

        public int Count { get; } = count;

        public Vector3 Near { get; } = near;

        public Il2CppSystem.Threading.Tasks.Task<BotCreationData>? Loading { get; set; }

        /// <summary>Tells these bots from all others.</summary>
        public HashSet<string> Profiles { get; } = [];

        public string Zone { get; set; } = "-";

        public string? Error { get; set; }
    }
}
