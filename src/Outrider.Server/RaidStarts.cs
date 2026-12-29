using Outrider.Core;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Enums;

namespace Outrider.Server;

/// <summary>
/// Decides who is on the map when a raid begins. It works on the server's copy of the map for this one raid, so every raid is drawn
/// anew and the database stays as it is.
/// </summary>
[Injectable(InjectionType.Singleton)]
public sealed class RaidStarts(ISptLogger<RaidStarts> logger)
{
    /// <summary>Waves that begin earlier than this belong to the start.</summary>
    private const int StartsBefore = 60;

    /// <summary>The game's own refill of scavs waits so long, or it would fill the map at once.</summary>
    private const int RefillFrom = 60;
    private const double Always = 100;

    public ServerSettings Settings { get; set; } = new();

    /// <summary>False while the self-test draws hundreds of raids.</summary>
    public bool Talks { get; set; } = true;

    /// <summary>Never throws: a raid with the server's own bots is better than none.</summary>
    public void Prepare(LocationBase? raid)
    {
        if (raid?.Id is not { } map || MapStarts.Find(Settings.Maps ?? MapStarts.Defaults, map) is not { } start)
        {
            return;
        }

        try
        {
            List<int> groups = MapStarts.Groups(start, Settings.LargerPmcGroups && PmcGroups.Fit(map), Random.Shared.NextDouble);
            List<BossLocationSpawn> spawns = WithBosses(WithPmcs(raid.BossLocationSpawn ?? [], groups), start);
            int scavs = LimitScavs(raid, start.StartScavs);
            raid.BossLocationSpawn = spawns;
            if (Talks)
            {
                logger.Info($"[Outrider] {map}: {groups.Sum()} PMCs in groups of {string.Join(", ", groups)}; {scavs} scavs at the start; chances: {string.Join(", ", start.Bosses.Select(boss => $"{boss.Key} {boss.Value}%"))}.");
            }
        }
        catch (Exception error)
        {
            logger.Error($"[Outrider] The start of the raid on {map} stays as the server made it: {error}");
        }
    }

    private static List<BossLocationSpawn> WithPmcs(List<BossLocationSpawn> spawns, List<int> groups)
    {
        BossLocationSpawn[] templates = spawns.Where(IsPmc).ToArray();
        if (templates.Length == 0)
        {
            return spawns;
        }

        // Each entry of the map file is used once before any is used again, because their zones differ.
        var result = spawns.Where(spawn => !IsPmc(spawn)).ToList();
        var open = new List<BossLocationSpawn>();
        foreach (int size in groups)
        {
            if (open.Count == 0)
            {
                open.AddRange(templates);
            }

            BossLocationSpawn template = open[Random.Shared.Next(open.Count)];
            open.Remove(template);
            result.Add(template with { BossChance = Always, BossEscortAmount = (size - 1).ToString() });
        }

        return result;
    }

    private static List<BossLocationSpawn> WithBosses(List<BossLocationSpawn> spawns, MapStart start)
    {
        var result = spawns.Where(spawn => !MapStarts.IsBoss(spawn.BossName)).ToList();
        foreach ((string name, double chance) in start.Bosses)
        {
            // A boss with several entries still comes once at most.
            BossLocationSpawn[] own = spawns.Where(spawn => name.Equals(spawn.BossName, StringComparison.OrdinalIgnoreCase)).ToArray();
            BossLocationSpawn? entry = own.Length > 0 ? own[Random.Shared.Next(own.Length)] : name == MapStarts.Bloodhounds ? Bloodhounds(spawns) : null;
            if (entry is not null)
            {
                result.Add(entry with { BossChance = Math.Clamp(chance, 0, Always) });
            }
        }

        return result;
    }

    private static BossLocationSpawn? Bloodhounds(List<BossLocationSpawn> spawns) =>
        spawns.Find(spawn => spawn.BossName == "bossKnight") is { } goons
            ? goons with { BossName = MapStarts.Bloodhounds, BossEscortType = MapStarts.Bloodhounds, BossEscortAmount = "2", Supports = null! }
            : null;

    private static int LimitScavs(LocationBase raid, int scavs)
    {
        Wave[] first = (raid.Waves ?? []).Where(wave => wave.WildSpawnType == WildSpawnType.assault && wave.TimeMin < StartsBefore).ToArray();

        // Some waves of the map files are empty; their zones may not suit.
        Wave[] used = first.Where(wave => wave.SlotsMax > 0).ToArray();
        foreach (Wave wave in first)
        {
            (wave.SlotsMin, wave.SlotsMax) = (0, 0);
        }

        int[] counts = MapStarts.Share(scavs, used.Length, Random.Shared.NextDouble);
        for (int i = 0; i < used.Length; i++)
        {
            (used[i].SlotsMin, used[i].SlotsMax) = (counts[i], counts[i]);
        }

        if (raid.BotStart < RefillFrom && raid.NewSpawn == true)
        {
            raid.BotStart = RefillFrom;
        }

        return counts.Sum();
    }

    private static bool IsPmc(BossLocationSpawn spawn) => spawn.BossName is "pmcBEAR" or "pmcUSEC";
}
