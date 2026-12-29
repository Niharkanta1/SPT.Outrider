using System.Reflection;
using HarmonyLib;
using SPTarkov.Reflection.Patching;
using SPTarkov.Server.Core.Generators.Bot;
using SPTarkov.Server.Core.Generators.Weapons;
using SPTarkov.Server.Core.Generators.Weapons.Implementations;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Spt.Bots;
using SPTarkov.Server.Core.Services.Bot;
using SPTarkov.Server.Core.Services.InRaid;

namespace Outrider.Server;

/// <summary>After the server copied the map for one raid and before it sends the copy to the game.</summary>
[IgnoreAutoPatch]
internal sealed class RaidPatch : AbstractPatch
{
    protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(LocationLifecycleService), nameof(LocationLifecycleService.GenerateLocationAndLoot));

    [PatchPostfix]
    private static void Postfix(LocationBase __result) => ServerMod.Starts?.Prepare(__result);
}

/// <summary>Before the server chooses the level of a PMC: the player's level, also on a headless.</summary>
[IgnoreAutoPatch]
internal sealed class GeneratePatch : AbstractPatch
{
    protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(BotGenerator), nameof(BotGenerator.PrepareAndGenerateBot));

    [PatchPrefix]
    private static void Prefix(MongoId sessionId, BotGenerationDetails botGenerationDetails) => ServerMod.Quartermaster?.UsePlayersLevel(sessionId, botGenerationDetails);
}

[IgnoreAutoPatch]
internal sealed class LevelPatch : AbstractPatch
{
    protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(BotLevelGenerator), "ChooseLevelForDifficulty");

    [PatchPrefix]
    private static bool Prefix(BotGenerationDetails botGenerationDetails, int maxAvailableLevel, ref int? __result)
    {
        if (ServerMod.Quartermaster?.ChooseLevel(botGenerationDetails, maxAvailableLevel) is not { } level)
        {
            return true;
        }

        __result = level;
        return false;
    }
}

/// <summary>After the server filtered the bot's lists and before it picks from them.</summary>
[IgnoreAutoPatch]
internal sealed class EquipPatch : AbstractPatch
{
    protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(BotEquipmentFilterService), nameof(BotEquipmentFilterService.FilterBotEquipment));

    [PatchPostfix]
    private static void Postfix(BotType baseBotNode, BotGenerationDetails botGenerationDetails) => ServerMod.Quartermaster?.Equip(baseBotNode, botGenerationDetails);
}

/// <summary>After the server gave a bot its spare magazines. It adds loose rounds only for guns without them.</summary>
[IgnoreAutoPatch]
internal sealed class MagazinePatch : AbstractPatch
{
    protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(ExternalInventoryMagGen), nameof(ExternalInventoryMagGen.Process));

    [PatchPrefix]
    private static void Prefix(InventoryMagGen inventoryMagGen, out int __state) => __state = ServerMod.Quartermaster?.CountMagazines(inventoryMagGen) ?? 0;

    [PatchPostfix]
    private static void Postfix(InventoryMagGen inventoryMagGen, int __state) => ServerMod.Quartermaster?.AddSupplies(inventoryMagGen, __state);
}
