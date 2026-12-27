using System.Reflection;
using HarmonyLib;
using SPTarkov.Reflection.Patching;
using SPTarkov.Server.Core.Generators.Bot;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Spt.Bots;
using SPTarkov.Server.Core.Services.Bot;

namespace Outrider.Server;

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
