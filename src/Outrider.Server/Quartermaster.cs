using System.Collections.Concurrent;
using Outrider.Core;
using SPTarkov.DI.Annotations;
using SPTarkov.Common.Models.Logging;
using SPTarkov.Server.Core.Generators.Weapons;
using SPTarkov.Server.Core.Helpers.Bot;
using SPTarkov.Server.Core.Helpers.Profile;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Profile;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Bots;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Services.Profile;

namespace Outrider.Server;

/// <summary>
/// Changes which gear is likely for one bot, by its level. It works on the server's private copy of the bot's lists, so the database
/// and all later bots stay as they are. The server itself still puts the bot together.
/// </summary>
[Injectable(InjectionType.Singleton)]
public sealed class Quartermaster(TemplateTable templates, ProfileHelper profiles, ProfileActivityService activity, BotWeaponGeneratorHelper weapons, BotGeneratorHelper bags, ISptLogger<Quartermaster> logger)
{
    private const string HeadlessName = "headless_";
    private const string PlainScav = "assault";
    private const int ActiveWithin = 30;
    private const int MostErrors = 5;
    private const int MostMagazines = 6;
    private const double ScavSpread = 14;

    /// <summary>Builds of one weapon or armour differ less, so the target counts less among them.</summary>
    private const double BuildSpread = 25;
    private static readonly EquipmentSlots[] Weapons = [EquipmentSlots.FirstPrimaryWeapon, EquipmentSlots.SecondPrimaryWeapon, EquipmentSlots.Holster];
    private static readonly EquipmentSlots[] Armour = [EquipmentSlots.ArmorVest, EquipmentSlots.TacticalVest, EquipmentSlots.Headwear, EquipmentSlots.Backpack];
    private readonly ConcurrentDictionary<MongoId, double> _ratings = [];
    private int _errors;

    /// <summary>The bot in the making. The server makes each bot on one thread from start to end.</summary>
    [ThreadStatic]
    private static BotGenerationDetails? _current;

    public ServerSettings Settings { get; set; } = new();

    private LoadoutSettings? Loadouts => LoadoutSettings.For(Settings.Preset);

    /// <returns>Null leaves the choice to the server.</returns>
    public int? ChooseLevel(BotGenerationDetails bot, int highest)
    {
        if (Loadouts is not { } loadouts || !Settings.PmcLevels || !bot.IsPmc)
        {
            return null;
        }

        int from = Math.Max(1, bot.LocationSpecificPmcLevelOverride?.Min ?? 1);
        int to = Math.Clamp(bot.LocationSpecificPmcLevelOverride?.Max ?? highest, from, highest);
        return LoadoutRules.PmcLevel(bot.PlayerLevel ?? 1, from, to, loadouts, (Random.Shared.NextDouble(), Random.Shared.NextDouble()));
    }

    /// <summary>On a headless the bots are ordered by a profile that nobody plays, so its level says nothing.</summary>
    public void UsePlayersLevel(MongoId session, BotGenerationDetails bot)
    {
        try
        {
            ReadPlayersLevel(session, bot);
        }
        catch (Exception error)
        {
            Report("Reading the level of the players", error);
        }
    }

    private void ReadPlayersLevel(MongoId session, BotGenerationDetails bot)
    {
        if (!IsHeadless(session))
        {
            return;
        }

        MongoId[] active = activity.GetActiveProfileIdsWithinMinutes(ActiveWithin).Select(id => new MongoId(id)).Where(id => !IsHeadless(id)).ToArray();
        MongoId[] inRaid = active.Where(activity.IsInRaid).ToArray();
        int[] levels = (inRaid.Length > 0 ? inRaid : active).Select(id => profiles.GetPmcProfile(id)?.Info?.Level ?? 0).Where(level => level > 0).ToArray();
        if (levels.Length > 0)
        {
            bot.PlayerLevel = Settings.HeadlessLevel == HeadlessLevel.Highest ? levels.Max() : (int)Math.Round(levels.Average());
        }
    }

    public void Equip(BotType bot, BotGenerationDetails details)
    {
        try
        {
            _current = details;
            GiveMagazines(bot, details);
            if (Loadouts is not { } loadouts || details.IsPlayerScav || bot.BotInventory is not { } gear)
            {
                return;
            }

            if (details.IsPmc)
            {
                double target = LoadoutRules.PmcTarget(details.BotLevel) - (Roll(loadouts.PoorDay) ? LoadoutRules.PoorMalus : 0);
                Choose(gear, target, loadouts.Spread, Roll(loadouts.LuckyFind) ? Random.Shared.Next(3) : -1);
            }
            else if (Settings.Scavs && details.Role == PlainScav)
            {
                Choose(gear, LoadoutRules.ScavTarget(details.PlayerLevel ?? 1), ScavSpread, Roll(loadouts.LuckyFind) ? Random.Shared.Next(3) : -1);
            }
        }
        catch (Exception error)
        {
            // The bot then has the server's own gear.
            Report($"Choosing gear for a {details.Role}", error);
        }
    }

    /// <summary>Only the bot's own copy gets the new numbers.</summary>
    private void GiveMagazines(BotType bot, BotGenerationDetails details)
    {
        if (Settings.LeastMagazines <= 0 || details.IsPlayerScav || bot.BotGeneration is not { Items: { Magazines: { Weights: { } weights } magazines } items } generation)
        {
            return;
        }

        bot.BotGeneration = generation with
        {
            Items = items with { Magazines = magazines with { Weights = SupplyRules.AtLeast(weights, Math.Min(Settings.LeastMagazines, MostMagazines)) } },
        };
    }

    /// <summary>Spare magazines the bot has so far, for all its weapons.</summary>
    public int CountMagazines(InventoryMagGen gun) => gun.GetPmcInventory().Items?.Count(item => item.SlotId?.StartsWith("mod_", StringComparison.Ordinal) != true
        && templates.Items.TryGetValue(item.Template, out TemplateItem? template) && template.Properties is { ReloadMagType: not null, Cartridges: not null, WeapClass: null }) ?? 0;

    private double CountLoose(InventoryMagGen gun) => gun.GetPmcInventory().Items?
        .Where(item => item.SlotId is not "cartridges" && item.SlotId?.StartsWith("patron_in_weapon", StringComparison.Ordinal) != true
            && templates.Items.TryGetValue(item.Template, out TemplateItem? template) && template.Properties is { PenetrationPower: not null, Caliber: not null })
        .Sum(item => item.Upd?.StackObjectsCount ?? 1) ?? 0;

    /// <param name="before">Spare magazines before the server added those for this weapon.</param>
    public void AddSupplies(InventoryMagGen gun, int before)
    {
        try
        {
            if (_current is not { IsPlayerScav: false })
            {
                return;
            }

            if (gun.GetMagazineTemplate().Properties?.ReloadMagType == ReloadMode.ExternalMagazine)
            {
                PackMagazines(gun, Math.Min(Settings.LeastMagazines, MostMagazines) - (CountMagazines(gun) - before));
            }

            if (!Settings.LooseAmmo || CountLoose(gun) >= SupplyRules.LeastLoose)
            {
                return;
            }

            double share = SupplyRules.LooseShare(gun.GetAmmoTemplate().Properties?.StackMaxSize ?? 0, Random.Shared.NextDouble());
            var stacks = new LooseAmmoGeneration(1, new MinMax<double>(share, share),
                [EquipmentSlots.Backpack, EquipmentSlots.TacticalVest, EquipmentSlots.Pockets]);
            weapons.AddLooseAmmoStacks(gun.GetBotId(), gun.GetAmmoTemplate(), stacks, gun.GetPmcInventory());
        }
        catch (Exception error)
        {
            Report("Giving magazines and loose rounds", error);
        }
    }

    /// <summary>What found no room in the rig and the pockets goes into the backpack.</summary>
    private void PackMagazines(InventoryMagGen gun, int missing)
    {
        TemplateItem magazine = gun.GetMagazineTemplate();
        for (int i = 0; i < missing; i++)
        {
            List<Item> filled = weapons.CreateMagazineWithAmmo(magazine.Id, gun.GetAmmoTemplate().Id, magazine);
            if (bags.AddItemWithChildrenToEquipmentSlot(gun.GetBotId(), [EquipmentSlots.Backpack], filled[0].Id, magazine.Id, filled, gun.GetPmcInventory()) != ItemAddedResult.SUCCESS)
            {
                return;
            }
        }
    }

    /// <summary>For the test: rating of an item in the order of its kind.</summary>
    public double Rate(MongoId id, IReadOnlyDictionary<string, Dictionary<MongoId, double>>? ammo = null) =>
        _ratings.GetOrAdd(id, key => templates.Items.TryGetValue(key, out TemplateItem? item) && item.Properties is { } values ? Rate(values, ammo) : 0);

    private void Report(string what, Exception error)
    {
        if (Interlocked.Increment(ref _errors) <= MostErrors)
        {
            logger.Error($"[Outrider] {what} failed: {error}");
        }
    }

    private static bool Roll(double percent) => Random.Shared.NextDouble() * 100 < percent;

    private bool IsHeadless(MongoId id) => profiles.GetProfiles().TryGetValue(id, out SptProfile? profile) && (profile.ProfileInfo?.Username?.StartsWith(HeadlessName, StringComparison.OrdinalIgnoreCase) ?? false);

    /// <param name="lucky">Kind of gear with a lucky find: 0 weapon, 1 armour, 2 ammunition; -1 none.</param>
    private void Choose(BotTypeInventory gear, double target, double spread, int lucky)
    {
        double weapon = target + (lucky == 0 ? LoadoutRules.LuckyBonus : 0);
        double armour = target + (lucky == 1 ? LoadoutRules.LuckyBonus : 0);
        double rounds = target + (lucky == 2 ? LoadoutRules.LuckyBonus : 0);
        Weigh(gear.Equipment, Weapons, weapon, spread, gear.Ammo);
        Weigh(gear.Equipment, Armour, armour, spread, gear.Ammo);
        foreach (Dictionary<MongoId, double> calibre in gear.Ammo.Values)
        {
            Weigh(calibre, rounds, spread, null);
        }

        // These two are shared with the database, so the bot gets lists of its own.
        gear.WeaponBuilds = Weigh(gear.WeaponBuilds, weapon, build => build.Items.Count);
        gear.EquipmentBuilds = Weigh(gear.EquipmentBuilds, armour, build => build.Items.Sum(item => Rate(item.Template)));
    }

    private void Weigh(Dictionary<EquipmentSlots, Dictionary<MongoId, double>> equipment, EquipmentSlots[] slots, double target, double spread, IReadOnlyDictionary<string, Dictionary<MongoId, double>> ammo)
    {
        foreach (EquipmentSlots slot in slots)
        {
            if (equipment.TryGetValue(slot, out Dictionary<MongoId, double>? pool))
            {
                Weigh(pool, target, spread, ammo);
            }
        }
    }

    private void Weigh(Dictionary<MongoId, double> pool, double target, double spread, IReadOnlyDictionary<string, Dictionary<MongoId, double>>? ammo)
    {
        if (pool.Count < 2)
        {
            return;
        }

        MongoId[] items = pool.Keys.ToArray();
        double[] quality = LoadoutRules.Quality(items.Select(item => Rate(item, ammo)).ToArray());
        double[] weights = LoadoutRules.Weigh(items.Select((item, i) => (pool[item], quality[i])).ToArray(), target, spread);
        for (int i = 0; i < items.Length; i++)
        {
            pool[items[i]] = weights[i];
        }
    }

    private static Dictionary<MongoId, List<BotItemBuild>>? Weigh(Dictionary<MongoId, List<BotItemBuild>>? builds, double target, Func<BotItemBuild, double> rate) =>
        builds?.ToDictionary(entry => entry.Key, entry =>
        {
            if (entry.Value.Count < 2)
            {
                return entry.Value;
            }

            double[] quality = LoadoutRules.Quality(entry.Value.Select(rate).ToArray());
            double[] weights = LoadoutRules.Weigh(entry.Value.Select((build, i) => (build.Weight, quality[i])).ToArray(), target, BuildSpread);
            return entry.Value.Select((build, i) => build with { Weight = weights[i] }).ToList();
        });

    private double Rate(TemplateItemProperties item, IReadOnlyDictionary<string, Dictionary<MongoId, double>>? ammo)
    {
        if (item.PenetrationPower is { } penetration and > 0 && item.Caliber is not null)
        {
            return GearRatings.Ammo(penetration, item.Damage ?? 0, item.ProjectileCount ?? 1);
        }

        if (item.AmmoCaliber is { } calibre && item.WeapClass is not null)
        {
            double rounds = ammo is not null && ammo.TryGetValue(calibre, out Dictionary<MongoId, double>? pool) && pool.Count > 0
                ? pool.Keys.Max(id => Rate(id)) : 0;
            bool automatic = item.WeapFireType?.Contains("fullauto") ?? false;
            return GearRatings.Weapon(rounds, automatic ? item.BFirerate ?? 0 : 0, item.RecoilForceUp ?? 0, item.Ergonomics ?? 0);
        }

        double best = item.ArmorClass ?? 0;
        int parts = best > 0 ? 1 : 0;
        foreach (Slot slot in item.Slots ?? [])
        {
            MongoId? plate = slot.Properties?.Filters?.FirstOrDefault()?.Plate;
            if (plate is { } id && templates.Items.TryGetValue(id, out TemplateItem? insert) && insert.Properties?.ArmorClass is { } level and > 0)
            {
                parts++;
                best = Math.Max(best, level);
            }
        }

        int cells = item.Grids?.Sum(grid => (grid.Properties?.CellsH ?? 0) * (grid.Properties?.CellsV ?? 0)) ?? 0;
        return GearRatings.Armour(best, parts, cells);
    }
}
