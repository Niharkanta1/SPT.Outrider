using System.Diagnostics;
using System.Globalization;
using System.Text;
using Outrider.Core;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Generators.Bot;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Servers;
using Info = SPTarkov.Server.Core.Models.Eft.Profile.Info;
using SPTarkov.Server.Core.Models.Spt.Bots;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace Outrider.Server;

/// <summary>
/// Makes bots of every tier without a raid and writes what they carry, then ends the server. Runs only when the environment variable
/// OUTRIDER_SELFTEST holds the number of bots per level, on a test copy of the server.
/// </summary>
[Injectable]
public sealed class SelfTest(BotGenerator generator, TemplateTable templates, SaveServer profiles, ISptLogger<SelfTest> logger)
{
    private static readonly int[] Levels = [1, 5, 14, 25, 36, 48, 65];

    private static readonly EquipmentSlots[] Reachable = [EquipmentSlots.TacticalVest, EquipmentSlots.Pockets, EquipmentSlots.Backpack];

    /// <summary>A profile that exists in memory only, because the server wants to know who asks for bots.</summary>
    private readonly MongoId _asker = new();

    public async Task RunIfAsked(string folder)
    {
        if (!int.TryParse(Environment.GetEnvironmentVariable("OUTRIDER_SELFTEST"), out int count))
        {
            return;
        }

        var text = new StringBuilder("role,playerLevel,level,ms,penetration,armour,helmet,backpack,weapon,ammo,medicine,items,magazines,looseRounds,medkit,bleeding,surgery,secureMedkit,secureBleeding,secureSurgery\n");
        int failed = 0;
        profiles.CreateProfile(new Info { ProfileId = _asker, Username = "self-test", Edition = "Standard", IsWiped = true });
        foreach ((string role, string side, bool pmc) in new[] { ("pmcBEAR", "Bear", true), ("assault", "Savage", false), ("bossKilla", "Savage", false), ("exUsec", "Savage", false) })
        {
            foreach (int level in Levels)
            {
                for (int i = 0; i < count; i++)
                {
                    try
                    {
                        text.AppendLine(Make(role, side, pmc, level));
                    }
                    catch (Exception error)
                    {
                        if (failed++ == 0)
                        {
                            logger.Error($"[Outrider] Self-test: {error}");
                        }
                    }
                }
            }
        }

        string file = System.IO.Path.Combine(folder, $"selftest-{(ServerMod.Quartermaster is null ? "server" : "outrider")}.csv");
        await File.WriteAllTextAsync(file, text.ToString());
        logger.Info($"[Outrider] Self-test done, {failed} failures: {file}");
        Environment.Exit(failed == 0 ? 0 : 1);
    }

    private string Make(string role, string side, bool pmc, int level)
    {
        var details = new BotGenerationDetails
        {
            IsPmc = pmc, Role = role, Side = side, PlayerLevel = level, BotRelativeLevelDeltaMin = 70, BotRelativeLevelDeltaMax = 10,
            BotCountToGenerate = 1, BotDifficulty = "normal", Location = "bigmap",
        };
        long start = Stopwatch.GetTimestamp();
        BotBase bot = generator.PrepareAndGenerateBot(_asker, details);
        double milliseconds = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        List<Item> items = bot.Inventory?.Items ?? [];
        Item? weapon = InSlot(EquipmentSlots.FirstPrimaryWeapon) ?? InSlot(EquipmentSlots.SecondPrimaryWeapon) ?? InSlot(EquipmentSlots.Holster);
        TemplateItemProperties? round = items.Where(item => item.SlotId is "cartridges" || (item.SlotId?.StartsWith("patron_in_weapon", StringComparison.Ordinal) ?? false))
            .Where(item => weapon is not null && IsIn(item, weapon)).Select(Of).FirstOrDefault(values => values is not null);
        bool medicine = items.Any(item => Of(item) is { MedUseTime: > 0 });
        return string.Create(CultureInfo.InvariantCulture,
            $"{role},{level},{bot.Info?.Level},{milliseconds:F1},{round?.PenetrationPower ?? 0},{ClassOf(EquipmentSlots.ArmorVest, EquipmentSlots.TacticalVest)},{ClassOf(EquipmentSlots.Headwear)},{Cells(InSlot(EquipmentSlots.Backpack))},{Name(weapon)},{(round is null ? "none" : "ok")},{medicine},{items.Count},{Spare().Count(IsMagazine)},{Spare().Where(IsRound).Sum(item => item.Upd?.StackObjectsCount ?? 1)},{Medicine(false)},{Medicine(true)}");

        // What lies in the rig, the pockets and the backpack.
        IEnumerable<Item> Spare() => items.Where(item => item.SlotId != "cartridges" && item.SlotId?.StartsWith("mod_", StringComparison.Ordinal) != true
            && Reachable.Any(slot => InSlot(slot) is { } root && IsIn(item, root)));

        bool IsMagazine(Item item) => Of(item) is { ReloadMagType: not null, Cartridges: not null, WeapClass: null };

        bool IsRound(Item item) => Of(item) is { PenetrationPower: not null, Caliber: not null };

        string Medicine(bool secure)
        {
            TemplateItemProperties[] all = items.Where(item => (InSlot(EquipmentSlots.SecuredContainer) is { } safe && IsIn(item, safe)) == secure)
                .Select(Of).OfType<TemplateItemProperties>().Where(values => values.MedUseTime > 0).ToArray();
            return $"{all.Any(values => values.MaxHpResource > 50)},{all.Any(values => Heals(values, "HeavyBleeding"))},{all.Any(values => Heals(values, "DestroyedPart"))}";
        }

        static bool Heals(TemplateItemProperties values, string effect) => values.EffectsDamage?.Keys.Any(key => key.ToString() == effect) ?? false;

        Item? InSlot(EquipmentSlots slot) => items.Find(item => item.SlotId == slot.ToString());

        TemplateItemProperties? Of(Item item) => templates.Items.TryGetValue(item.Template, out TemplateItem? template) ? template.Properties : null;

        string Name(Item? item) => item is not null && templates.Items.TryGetValue(item.Template, out TemplateItem? template) ? template.Name ?? "?" : "none";

        int Cells(Item? item) => item is null ? 0 : Of(item)?.Grids?.Sum(grid => (grid.Properties?.CellsH ?? 0) * (grid.Properties?.CellsV ?? 0)) ?? 0;

        // Class of the strongest plate or shell that the bot really wears there.
        int ClassOf(params EquipmentSlots[] slots) => slots.Select(InSlot).OfType<Item>()
            .SelectMany(root => items.Where(item => item == root || IsIn(item, root))).Select(item => Of(item)?.ArmorClass ?? 0).DefaultIfEmpty(0).Max();

        bool IsIn(Item item, Item root)
        {
            for (int depth = 0; depth < 8 && item.ParentId is { } parent; depth++)
            {
                if (parent == root.Id.ToString())
                {
                    return true;
                }

                if (items.Find(other => other.Id.ToString() == parent) is not { } above)
                {
                    return false;
                }

                item = above;
            }

            return false;
        }
    }
}
