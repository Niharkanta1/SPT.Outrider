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
public sealed class Quartermaster(TemplateTable templates, ProfileHelper profiles, ProfileActivityService activity, BotWeaponGeneratorHelper weapons, BotGeneratorHelper bags, TraderStock stock, ISptLogger<Quartermaster> logger)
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
        if (Loadouts is null || !Settings.PmcLevels || !bot.IsPmc)
        {
            return null;
        }

        return LoadoutRules.PmcLevel(bot.PlayerLevel ?? 1, highest, Settings.PmcLevelBands is { Count: > 0 } bands ? bands : LevelBand.Defaults,
            Random.Shared.NextDouble(), Random.Shared.NextDouble());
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
            if (details.IsPmc && bot.BotChances?.EquipmentChances is { } chances)
            {
                SupplyRules.LimitGuns(chances, Settings.SecondGunPercent);
            }

            if (Loadouts is not { } loadouts || details.IsPlayerScav || bot.BotInventory is not { } gear)
            {
                return;
            }

            if (details.IsPmc)
            {
                double target = LoadoutRules.PmcTarget(details.BotLevel) - (Roll(loadouts.PoorDay) ? LoadoutRules.PoorMalus : 0);
                Choose(gear, target, loadouts.Spread, Roll(loadouts.LuckyFind) ? Random.Shared.Next(3) : -1);
                if (Settings.TraderGear && bot.BotChances?.EquipmentChances is { } worn)
                {
                    Shop(gear, worn, details.BotLevel, loadouts);
                }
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

    /// <summary>
    /// Replaces the server's lists by what traders sell at the level of this PMC. The server's own lists begin with class 3 armour and
    /// modern rifles, so even their worst items are far too good for beginners.
    /// </summary>
    private void Shop(BotTypeInventory gear, Dictionary<string, double> worn, int level, LoadoutSettings loadouts)
    {
        double target = StockRules.Target(level) - (Roll(loadouts.PoorDay) ? LoadoutRules.PoorMalus : 0);
        level = Math.Max(1, level + loadouts.StockLevels + (Roll(loadouts.LuckyFind) ? StockRules.LuckyLevels : 0));

        var rounds = new Dictionary<string, Dictionary<MongoId, double>>();
        foreach ((MongoId round, string calibre, int from) in stock.Rounds)
        {
            if (from <= level)
            {
                Pool(rounds, calibre)[round] = 1;
            }
        }

        foreach ((string calibre, Dictionary<MongoId, double> pool) in gear.Ammo)
        {
            foreach (MongoId round in pool.Keys.Where(round => level >= StockRules.Veteran && stock.LevelOf(round) is null))
            {
                Pool(rounds, calibre)[round] = 1;
            }
        }

        if (rounds.Count == 0)
        {
            return;
        }

        foreach (Dictionary<MongoId, double> pool in rounds.Values)
        {
            Weigh(pool, target, StockRules.Spread, null);
        }

        gear.Ammo = rounds;
        BuyGun(gear, EquipmentSlots.FirstPrimaryWeapon, level, target, Roll(StockRules.OwnBuildPercent(level)));
        BuyGun(gear, EquipmentSlots.Holster, level, target, false);
        Dress(gear, worn, level, target);

        static Dictionary<MongoId, double> Pool(Dictionary<string, Dictionary<MongoId, double>> all, string calibre) =>
            all.TryGetValue(calibre, out Dictionary<MongoId, double>? pool) ? pool : all[calibre] = [];
    }

    private void BuyGun(BotTypeInventory gear, EquipmentSlots slot, int level, double target, bool ownBuild)
    {
        if (ownBuild && gear.Equipment.TryGetValue(slot, out Dictionary<MongoId, double>? own))
        {
            Dictionary<MongoId, double> fitting = own.Where(gun => (stock.LevelOf(gun.Key) ?? StockRules.Veteran) <= level && HasRounds(gun.Key)).ToDictionary();
            if (fitting.Count > 0)
            {
                WeighGuns(fitting);
                gear.Equipment[slot] = fitting;
                return;
            }
        }

        Offer[] offers = stock.Offers[slot].Where(offer => offer.Level <= level && (offer.Level >= StockRules.LowestShelf(level) || slot == EquipmentSlots.Holster) && HasRounds(offer.Item)).ToArray();
        if (offers.Length == 0)
        {
            return;
        }

        Dictionary<MongoId, double> pool = offers.Select(offer => offer.Item).Distinct().ToDictionary(item => item, _ => 1.0);
        WeighGuns(pool);
        gear.Equipment[slot] = pool;
        gear.WeaponBuilds = With(gear.WeaponBuilds, offers);

        bool HasRounds(MongoId gun) => templates.Items.TryGetValue(gun, out TemplateItem? item) && item.Properties is { AmmoCaliber: { } calibre, Chambers: var chambers }
            && gear.Ammo.TryGetValue(calibre, out Dictionary<MongoId, double>? fitting)
            && (chambers?.FirstOrDefault()?.Properties?.Filters?.FirstOrDefault()?.Filter is not { Count: > 0 } allowed || fitting.Keys.Any(allowed.Contains));

        // Not the remembered ratings: how good a gun is depends on the rounds of this level.
        void WeighGuns(Dictionary<MongoId, double> guns) => Weigh(guns, item => Rate(templates.Items[item].Properties!, gear.Ammo), target, StockRules.Spread);
    }

    private void Dress(BotTypeInventory gear, Dictionary<string, double> worn, int level, double target)
    {
        int highest = StockRules.HighestClass(level);
        bool Fits(Offer offer) => offer.Level <= level && offer.ArmourClass >= StockRules.LowestClass(level) && offer.ArmourClass <= highest;
        Offer[] vests = stock.Offers[EquipmentSlots.ArmorVest].Where(Fits).ToArray();
        Offer[] rigs = stock.Offers[EquipmentSlots.TacticalVest].Where(Fits).ToArray();
        Offer[] helmets = stock.Offers[EquipmentSlots.Headwear].Where(Fits).ToArray();
        Dictionary<MongoId, double> plainRigs = Unarmoured(EquipmentSlots.TacticalVest);
        Dictionary<MongoId, double> hats = Unarmoured(EquipmentSlots.Headwear);

        bool armoured = Roll(StockRules.ArmourPercent(level));
        bool inRig = armoured && Random.Shared.Next(vests.Length + rigs.Length) >= vests.Length;
        worn["ArmorVest"] = armoured && !inRig && vests.Length > 0 ? 100 : 0;
        if (vests.Length > 0)
        {
            Wear(EquipmentSlots.ArmorVest, vests);
        }

        if (inRig && rigs.Length > 0)
        {
            Wear(EquipmentSlots.TacticalVest, rigs);
        }
        else if (plainRigs.Count > 0)
        {
            gear.Equipment[EquipmentSlots.TacticalVest] = plainRigs;
        }

        if (Roll(StockRules.HelmetPercent(level)) && helmets.Length > 0)
        {
            Wear(EquipmentSlots.Headwear, helmets);
        }
        else if (hats.Count > 0)
        {
            gear.Equipment[EquipmentSlots.Headwear] = hats;
        }
        else
        {
            worn["Headwear"] = 0;
        }

        Dictionary<MongoId, double> Unarmoured(EquipmentSlots slot) =>
            gear.Equipment.TryGetValue(slot, out Dictionary<MongoId, double>? pool) ? pool.Where(item => ClassOf(item.Key) == 0).ToDictionary() : [];

        void Wear(EquipmentSlots slot, Offer[] offers)
        {
            Dictionary<MongoId, double> pool = offers.Select(offer => offer.Item).Distinct().ToDictionary(item => item, _ => 1.0);
            Weigh(pool, item => offers.Where(offer => offer.Item == item).Max(offer => offer.ArmourClass), target, StockRules.Spread);
            gear.Equipment[slot] = pool;
            gear.EquipmentBuilds = With(gear.EquipmentBuilds, offers);
        }
    }

    /// <summary>The lists are shared with the database, so this makes a new one.</summary>
    private static Dictionary<MongoId, List<BotItemBuild>> With(Dictionary<MongoId, List<BotItemBuild>>? builds, IEnumerable<Offer> offers)
    {
        Dictionary<MongoId, List<BotItemBuild>> all = builds is null ? [] : new(builds);
        foreach (IGrouping<MongoId, Offer> same in offers.GroupBy(offer => offer.Item))
        {
            all[same.Key] = same.Select(offer => offer.Build).ToList();
        }

        return all;
    }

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

    private void Weigh(Dictionary<MongoId, double> pool, double target, double spread, IReadOnlyDictionary<string, Dictionary<MongoId, double>>? ammo) =>
        Weigh(pool, item => Rate(item, ammo), target, spread);

    private static void Weigh(Dictionary<MongoId, double> pool, Func<MongoId, double> rate, double target, double spread)
    {
        if (pool.Count < 2)
        {
            return;
        }

        MongoId[] items = pool.Keys.ToArray();
        double[] quality = LoadoutRules.Quality(items.Select(rate).ToArray());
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

        (int best, int parts) = Protection(item);
        int cells = item.Grids?.Sum(grid => (grid.Properties?.CellsH ?? 0) * (grid.Properties?.CellsV ?? 0)) ?? 0;
        return GearRatings.Armour(best, parts, cells);
    }

    private int ClassOf(MongoId id) => templates.Items.TryGetValue(id, out TemplateItem? item) && item.Properties is { } values ? Protection(values).Class : 0;

    private (int Class, int Parts) Protection(TemplateItemProperties item)
    {
        int best = item.ArmorClass ?? 0;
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

        return (best, parts);
    }
}
