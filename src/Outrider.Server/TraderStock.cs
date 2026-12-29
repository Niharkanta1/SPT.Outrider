using Outrider.Core;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace Outrider.Server;

/// <summary>One thing that a trader sells, ready to use.</summary>
/// <param name="Level">Level from which a PMC may have it.</param>
/// <param name="ArmourClass">Class of its strongest plate or shell, as sold.</param>
public sealed record Offer(MongoId Item, int Level, int ArmourClass, BotItemBuild Build);

/// <summary>What the traders of this server sell and at which level, read once. Items that other mods add to traders count too.</summary>
[Injectable(InjectionType.Singleton)]
public sealed class TraderStock(TradersTable traders, TemplateTable templates)
{
    private const string Shelf = "hideout";
    /// <summary>He sells what others threw away, at random and to everybody, so his goods say nothing about levels.</summary>
    private static readonly MongoId Fence = new("579dc571d53a0658a154fbec");
    private const string Magazine = "mod_magazine";
    private static readonly MongoId Silencer = new("550aa4cd4bdc2dd8348b456c");
    private static readonly MongoId Vest = new("5448e54d4bdc2dcc718b4568");
    private static readonly MongoId Carrier = new("6ae864769f8be12373086334");
    private static readonly MongoId Helmet = new("6ae86466726040b858086332");
    private static readonly MongoId[] Money = [new("5449016a4bdc2d6f028b456f"), new("5696686a4bdc2da3298b456a"), new("569668774bdc2da2298b4568")];
    private static readonly HashSet<string> NoGuns = ["Caliber26x75", "Caliber40x46", "Caliber20x1mm", "Caliber725", "Caliber40mmRU"];
    private readonly Dictionary<EquipmentSlots, List<Offer>> _offers = new()
    {
        [EquipmentSlots.FirstPrimaryWeapon] = [], [EquipmentSlots.Holster] = [], [EquipmentSlots.ArmorVest] = [], [EquipmentSlots.TacticalVest] = [], [EquipmentSlots.Headwear] = [],
    };

    /// <summary>Lowest level of everything that is sold.</summary>
    private readonly Dictionary<MongoId, int> _levels = [];

    public IReadOnlyDictionary<EquipmentSlots, List<Offer>> Offers => _offers;

    public IEnumerable<(MongoId Round, string Calibre, int Level)> Rounds => _levels
        .Select(entry => (entry.Key, Of(entry.Key) is { PenetrationPower: not null } values ? values.Caliber : null, entry.Value))
        .Where(round => round.Item2 is not null).Select(round => (round.Key, round.Item2!, round.Value));

    public int? LevelOf(MongoId item) => _levels.TryGetValue(item, out int level) ? level : null;

    public bool IsSilenced(BotItemBuild build) => build.Items.Any(part => templates.Items.TryGetValue(part.Template, out TemplateItem? template) && template.Parent == Silencer);

    /// <param name="silencersFrom">Lowest level for guns with a silencer.</param>
    public void Read(int silencersFrom)
    {
        foreach (Trader trader in traders.Where(entry => entry.Key != Fence).Select(entry => entry.Value))
        {
            if (trader?.Assort is not { Items: { Count: > 0 } items, LoyalLevelItems: { } shelves } assort || trader.Base?.LoyaltyLevels is not { Count: > 0 } loyalty)
            {
                continue;
            }

            HashSet<MongoId> tasks = trader.QuestAssort?.Values.Where(list => list is not null).SelectMany(list => list.Keys).ToHashSet() ?? [];
            ILookup<string?, Item> parts = items.ToLookup(item => item.ParentId);
            foreach (Item root in parts[Shelf])
            {
                BotItemBuild build = Collect(root, parts);
                int asked = loyalty[Math.Clamp(shelves.GetValueOrDefault(root.Id, 1), 1, loyalty.Count) - 1].MinLevel;
                bool barter = assort.BarterScheme?.GetValueOrDefault(root.Id)?.FirstOrDefault()?.Any(price => !Money.Contains(price.Template)) ?? false;
                int level = StockRules.LevelOf(asked, barter, tasks.Contains(root.Id), IsSilenced(build), silencersFrom);
                _levels[root.Template] = Math.Min(level, LevelOf(root.Template) ?? int.MaxValue);
                if (SlotOf(root.Template) is { } slot && IsComplete(build))
                {
                    _offers[slot].Add(new Offer(root.Template, level, build.Items.Max(part => Of(part.Template)?.ArmorClass ?? 0), build));
                }
            }
        }
    }

    private TemplateItemProperties? Of(MongoId item) => templates.Items.TryGetValue(item, out TemplateItem? template) ? template.Properties : null;

    /// <summary>The item and all its parts, parents first. Rounds stay out, because the server fills magazines itself.</summary>
    private BotItemBuild Collect(Item root, ILookup<string?, Item> parts)
    {
        var all = new List<Item> { root };
        for (int i = 0; i < all.Count; i++)
        {
            all.AddRange(parts[all[i].Id.ToString()].Where(part => Of(part.Template) is { PenetrationPower: null or 0 }));
        }

        return new BotItemBuild { Weight = 1, Items = all };
    }

    private EquipmentSlots? SlotOf(MongoId item)
    {
        if (!templates.Items.TryGetValue(item, out TemplateItem? template) || template.Properties is not { } values)
        {
            return null;
        }

        if (values.WeapClass is { Length: > 0 } kind)
        {
            return values.AmmoCaliber is null || NoGuns.Contains(values.AmmoCaliber) || kind is "grenadeLauncher" or "rocketLauncher" ? null
                : kind is "pistol" or "revolver" ? EquipmentSlots.Holster : EquipmentSlots.FirstPrimaryWeapon;
        }

        return template.Parent == Vest ? EquipmentSlots.ArmorVest : template.Parent == Carrier ? EquipmentSlots.TacticalVest : template.Parent == Helmet ? EquipmentSlots.Headwear : null;
    }

    /// <summary>Traders also sell bare guns. Drums of revolvers are left out, because the server fills them from lists that only its own guns have.</summary>
    private bool IsComplete(BotItemBuild build) => build.Items.All(part =>
    {
        HashSet<string?> filled = build.Items.Where(other => other.ParentId == part.Id.ToString()).Select(other => other.SlotId).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return (Of(part.Template)?.Slots ?? []).All(slot => filled.Contains(slot.Name)
            || (slot.Required != true && !(slot.Name == Magazine && part == build.Items[0]) && slot.Name?.StartsWith("camora", StringComparison.Ordinal) != true));
    });
}
