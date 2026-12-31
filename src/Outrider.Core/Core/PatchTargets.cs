namespace Outrider.Core;

/// <summary>A game method we patch, described by name so the offline audit and the plugin share one list.</summary>
/// <param name="TypeName">Full type name; generic definitions use the `1 suffix.</param>
/// <param name="TypeArguments">Type arguments when the declaring type is generic.</param>
/// <param name="ParameterTypes">Simple parameter type names, with a trailing ampersand for ref/out.</param>
public sealed record PatchTarget(
    string Id,
    string TypeName,
    string MethodName,
    string[] ParameterTypes,
    string ReturnType,
    string Purpose,
    bool Required,
    string[]? TypeArguments = null,
    PatchUse Use = PatchUse.Always)
{
    public bool NeededBy(ModuleSet modules) => Use switch
    {
        PatchUse.WithBrainHook => modules.NeedsBrainHook,
        PatchUse.ForLooting => modules.Has(ModuleId.Magpie),
        PatchUse.ForFights => modules.Has(ModuleId.Overwatch),
        PatchUse.ForTrips => modules.Has(ModuleId.Errand),
        PatchUse.ForPaths => modules.Has(ModuleId.Trailhead) || modules.Has(ModuleId.Blackbox),
        _ => true,
    };
}

public enum PatchUse
{
    Always,
    WithBrainHook,
    ForPaths,
    ForLooting,
    ForFights,
    ForTrips,
}

public static class PatchTargets
{
    public static readonly PatchTarget BrainUpdate = new(
        "brain-update", "AICoreAgent`1", "Update", [], "Void",
        "Hold the native brain while a module controls the bot; know whose brain is running", true, ["BotLogicDecision"],
        PatchUse.WithBrainHook);

    public static readonly PatchTarget BotActivate = new(
        "bot-activate", "EFT.BotOwner", "Activate", [], "Void", "Register a bot", true);

    public static readonly PatchTarget BotDispose = new(
        "bot-dispose", "EFT.BotOwner", "Dispose", ["Boolean"], "Void", "Remove a bot", true);

    public static readonly PatchTarget RaidStart = new(
        "raid-start", "EFT.BotsController", "Init",
        [
            "IBotGame", "IBotCreator", "Il2CppReferenceArray`1", "ISpawnSystem", "BotLocationModifier", "Boolean",
            "Boolean", "Boolean", "Boolean", "Boolean", "IPlayersCollection", "String", "BotLocationEvents",
        ],
        "Void", "Start raid state", true);

    public static readonly PatchTarget RaidEnd = new(
        "raid-end", "EFT.GameWorld", "Dispose", [], "Void", "Clear raid state", true);

    public static readonly PatchTarget BrainMeter = new(
        "brain-meter", "AICoreController", "Update", [], "Void", "Time all bot brains together", false);

    public static readonly PatchTarget FindPath = new(
        "find-path", "BotPathFinderCorePoints", "FindPath", ["Vector3", "Vector3", "Il2CppStructArray`1&"], "Boolean",
        "Skip hopeless path searches and record failures", false, Use: PatchUse.ForPaths);

    public static readonly PatchTarget LootPoint = new(
        "loot-point", "PatrolLootPointsData", "ComeToLootPoint", [], "Void",
        "Let a bot search a container before it takes something", false, Use: PatchUse.ForLooting);

    public static readonly PatchTarget LootBody = new(
        "loot-body", "BotDeadBodyWork", "StartLook", ["DeadBody"], "Void",
        "The same for a body, by the size of its backpack", false, Use: PatchUse.ForLooting);

    public static readonly PatchTarget Damage = new(
        "damage", "EFT.Player", "ApplyDamageInfo", ["DamageInfo", "EBodyPart", "EBodyPartColliderType", "Single"], "Void",
        "Bots do not hurt their friends", false, Use: PatchUse.ForFights);

    public static readonly PatchTarget StopFirstAid = new(
        "stop-first-aid", "BotFirstAid", "StopUse", [], "Void",
        "A forgotten timer of an earlier first aid does not end the present treatment", false, Use: PatchUse.ForFights);

    public static readonly PatchTarget FearVehicle = new(
        "fear-vehicle", "BotBewareBTR", "ShallRunAway", [], "Boolean",
        "Bots do not hide for minutes from the armoured car that stands 40 m away", false, Use: PatchUse.ForTrips);

    public static readonly IReadOnlyList<PatchTarget> All =
        [BrainUpdate, BotActivate, BotDispose, RaidStart, RaidEnd, BrainMeter, FindPath, LootPoint, LootBody, Damage, StopFirstAid, FearVehicle];
}

public enum AuditVerdict
{
    Ok,
    Warning,
    Rejected,
}

public readonly record struct AuditResult(AuditVerdict Verdict, string Reason);

/// <summary>What the interop assembly says about one method.</summary>
public readonly record struct MethodFacts(
    bool Found,
    bool SignatureMatches,
    int SharedBodyCount,
    bool Inlined,
    int InlinedCallers,
    int DirectCalls,
    string? ForwardsTo);

public static class PatchAudit
{
    public static AuditResult Judge(MethodFacts facts)
    {
        if (!facts.Found)
        {
            return new(AuditVerdict.Rejected, "method not found");
        }

        if (!facts.SignatureMatches)
        {
            return new(AuditVerdict.Rejected, "signature changed");
        }

        if (facts.SharedBodyCount > 1)
        {
            return new(AuditVerdict.Rejected, $"compiled body is shared by {facts.SharedBodyCount} methods");
        }

        if (!facts.Inlined)
        {
            return new(AuditVerdict.Ok, "ok");
        }

        if (facts.ForwardsTo is not null)
        {
            return new(AuditVerdict.Rejected, $"callers go to {facts.ForwardsTo} instead");
        }

        return facts.DirectCalls == 0
            ? new(AuditVerdict.Rejected, "inlined, with no direct calls left")
            : new(AuditVerdict.Warning, $"inlined into {facts.InlinedCallers} caller(s); {facts.DirectCalls} direct call(s) left");
    }
}
