using System.Reflection;
using System.Text.Json;
using Outrider.Core;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Models.Spt.Mod;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace Outrider.Server;

/// <summary>Starts the server part: loadouts that fit the player's level, and boss chances.</summary>
[Injectable(TypePriority = OnLoadOrder.PostLoad + 1)]
public sealed class ServerMod(Quartermaster quartermaster, TraderStock stock, RaidStarts starts, RaidPages pages, SelfTest test, LocationTable locations, PmcConfig pmcs, IReadOnlyList<SptMod> mods, ISptLogger<ServerMod> logger) : IOnLoad
{
    private static readonly string[] Bosses = ["boss", "sectantPriest"];
    private static readonly string[] Rivals = ["progressivebotsystem", "apbs"];

    /// <summary>Null until the patches may act.</summary>
    internal static Quartermaster? Quartermaster { get; private set; }

    internal static RaidStarts? Starts { get; private set; }

    public async Task OnLoadAsync(CancellationToken cancellationToken)
    {
        string folder = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)!;
        try
        {
            quartermaster.Settings = ServerSettings.Read(Path.Combine(folder, "config.json"));
        }
        catch (JsonException error)
        {
            logger.Error($"[Outrider] config.json is not valid, so the defaults count: {error.Message}");
        }

        ServerSettings settings = quartermaster.Settings;
        pages.Start(settings);
        ChangeBosses(settings.BossChancePercent);
        if (settings.OpenTerminal)
        {
            OpenTerminal();
        }

        if (settings.LargerPmcGroups)
        {
            ChangePmcGroups();
        }

        starts.Settings = settings;
        Starts = starts;
        new RaidPatch().Enable();

        if (mods.FirstOrDefault(mod => Rivals.Any(rival => mod.ModMetadata.ModGuid.Contains(rival, StringComparison.OrdinalIgnoreCase))) is { } other)
        {
            logger.Warning($"[Outrider] Quartermaster is off, because {other.ModMetadata.Name} chooses the gear of bots.");
            return;
        }

        if (settings.Preset != LoadoutPreset.Server)
        {
            if (settings.TraderGear)
            {
                ReadStock(settings.SilencersFromLevel);
            }

            new GeneratePatch().Enable();
            new LevelPatch().Enable();
            new EquipPatch().Enable();
            new MagazinePatch().Enable();
            Quartermaster = quartermaster;
            if (settings.SecondGunPercent >= 0)
            {
                pmcs.LooseWeaponInBackpackChancePercent = 0;
            }
        }

        logger.Info($"[Outrider] {ModInfo.Version}: loadouts {settings.Preset}, scavs {(settings.Scavs ? "by your level" : "as the server likes")}, own start of the raid on {(settings.Maps ?? MapStarts.Defaults).Count} maps, bosses elsewhere {settings.BossChancePercent}%");
        await test.RunIfAsked(folder);
    }

    /// <summary>The server has Terminal twice: a locked one for the map screen, and the real one, which is switched off.</summary>
    private void OpenTerminal()
    {
        if (locations.Terminal?.Base is not { } real || locations.TerminalUi?.Base is not { } shown)
        {
            logger.Warning("[Outrider] This server has no Terminal to open.");
            return;
        }

        (real.Enabled, real.Locked, real.LockedByQuest) = (true, false, false);
        shown.Enabled = false;
        foreach (var path in locations.Base?.Paths ?? [])
        {
            string from = shown.IdField.ToString(), to = real.IdField.ToString();
            path.Destination = path.Destination?.ToString() == from ? to : path.Destination;
            path.Source = path.Source?.ToString() == from ? to : path.Source;
        }

        logger.Info("[Outrider] Terminal can be chosen on the map screen.");
    }

    private void ReadStock(int silencersFrom)
    {
        try
        {
            stock.Read(silencersFrom);
            logger.Info($"[Outrider] PMCs carry what traders sell at their level: {string.Join(", ", stock.Offers.Select(slot => $"{slot.Key} {slot.Value.Count}"))}, rounds {stock.Rounds.Count()}");
        }
        catch (Exception error)
        {
            // PMCs then choose among what was read so far, or among the server's own lists.
            logger.Error($"[Outrider] Reading the stock of the traders failed: {error}");
        }
    }

    /// <summary>PMC groups of the start are entries in the list of bosses.</summary>
    private void ChangePmcGroups()
    {
        var maps = new List<string>();
        foreach (Location location in locations.GetDictionary().Values)
        {
            if (location?.Base is not { Id: { } map } level || !PmcGroups.Fit(map))
            {
                continue;
            }

            BossLocationSpawn[] groups = (level.BossLocationSpawn ?? []).Where(group => group.BossName is "pmcBEAR" or "pmcUSEC").ToArray();
            double scale = PmcGroups.Scale(groups.Select(group => (group.BossChance ?? 0, group.BossEscortAmount)));
            double expected = 0;
            foreach (BossLocationSpawn group in groups)
            {
                group.BossChance = Math.Round((group.BossChance ?? 0) * scale);
                group.BossEscortAmount = PmcGroups.Followers;
                expected += group.BossChance.Value / 100;
            }

            maps.Add(FormattableString.Invariant($"{map} {expected:F1}"));
        }

        logger.Info($"[Outrider] PMCs start in groups of 1 to 4. Groups to expect: {string.Join(", ", maps)}.");
    }

    /// <summary>The list of bosses also holds the server's PMCs. Those stay.</summary>
    private void ChangeBosses(double percent)
    {
        if (percent is 100 or < 0)
        {
            return;
        }

        int changed = 0;
        foreach (Location location in locations.GetDictionary().Values)
        {
            if (location is null || ReferenceEquals(location, locations.Terminal) || ReferenceEquals(location, locations.TerminalUi))
            {
                // Its bosses belong to the story.
                continue;
            }

            foreach (BossLocationSpawn boss in location.Base?.BossLocationSpawn ?? [])
            {
                if (boss.BossName is { } name && Bosses.Any(prefix => name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
                {
                    boss.BossChance = Math.Min(100, (boss.BossChance ?? 0) * percent / 100);
                    changed++;
                }
            }
        }

        logger.Info($"[Outrider] Chances of {changed} boss entries changed to {percent}%.");
    }
}
