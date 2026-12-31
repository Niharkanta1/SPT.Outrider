using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using Il2CppInterop.Common.Attributes;
using Outrider.Core;

namespace Outrider.Plugin;

/// <summary>Validates, applies and counts every Harmony patch. Nothing else may patch the game.</summary>
internal sealed class PatchRegistry(Harmony harmony, ManualLogSource log)
{
    private readonly Dictionary<string, long> _hits = [];

    public IReadOnlyDictionary<string, long> Hits => _hits;

    public void Hit(string id) => _hits[id] = _hits.GetValueOrDefault(id) + 1;

    /// <summary>Sets the count for hot patches that keep their own counter.</summary>
    public void SetHits(string id, long count)
    {
        if (_hits.ContainsKey(id))
        {
            _hits[id] = count;
        }
    }

    public void ClearHits()
    {
        foreach (string id in _hits.Keys)
        {
            _hits[id] = 0;
        }
    }

    /// <summary>Applies the patches every raid needs, plus those of the modules that are on.</summary>
    /// <returns>False when a required patch could not be applied. All patches are then removed again.</returns>
    public bool Install(ModuleSet modules)
    {
        bool ready = Apply(PatchTargets.RaidStart, postfix: nameof(GameHooks.RaidStarted))
            & Apply(PatchTargets.RaidEnd, prefix: nameof(GameHooks.RaidEnding))
            & Apply(PatchTargets.BotActivate, postfix: nameof(GameHooks.BotActivated))
            & Apply(PatchTargets.BotDispose, prefix: nameof(GameHooks.BotDisposing));
        if (!ready)
        {
            harmony.UnpatchSelf();
            return false;
        }

        Apply(PatchTargets.BrainMeter, nameof(GameHooks.BrainsUpdating), nameof(GameHooks.BrainsUpdated));
        Enable(modules);
        return true;
    }

    /// <summary>
    /// Adds patches for modules that were turned on since the last raid. Patches of modules turned off
    /// stay until the game restarts, but then do nothing.
    /// </summary>
    /// <returns>False when the brain hook is needed but unavailable.</returns>
    public bool Enable(ModuleSet modules)
    {
        if (PatchTargets.FindPath.NeededBy(modules) && !_hits.ContainsKey(PatchTargets.FindPath.Id))
        {
            Apply(PatchTargets.FindPath, nameof(GameHooks.PathFinding), nameof(GameHooks.PathFound));
        }

        if (PatchTargets.LootPoint.NeededBy(modules) && !_hits.ContainsKey(PatchTargets.LootPoint.Id))
        {
            Apply(PatchTargets.LootPoint, prefix: nameof(GameHooks.LootPointReached));
            Apply(PatchTargets.LootBody, postfix: nameof(GameHooks.BodySearchStarted));
        }

        if (PatchTargets.Damage.NeededBy(modules) && !_hits.ContainsKey(PatchTargets.Damage.Id))
        {
            Apply(PatchTargets.Damage, prefix: nameof(GameHooks.DamageComing));
        }

        if (PatchTargets.StopFirstAid.NeededBy(modules) && !_hits.ContainsKey(PatchTargets.StopFirstAid.Id))
        {
            Apply(PatchTargets.StopFirstAid, prefix: nameof(GameHooks.FirstAidEnding));
        }

        if (PatchTargets.FearVehicle.NeededBy(modules) && !_hits.ContainsKey(PatchTargets.FearVehicle.Id))
        {
            Apply(PatchTargets.FearVehicle, postfix: nameof(GameHooks.VehicleFeared));
        }

        return !PatchTargets.BrainUpdate.NeededBy(modules)
            || _hits.ContainsKey(PatchTargets.BrainUpdate.Id)
            || Apply(PatchTargets.BrainUpdate, prefix: nameof(GameHooks.BrainUpdating));
    }

    private bool Apply(PatchTarget target, string? prefix = null, string? postfix = null)
    {
        try
        {
            MethodInfo? method = Resolve(target);
            AuditResult audit = PatchAudit.Judge(ReadFacts(method));
            if (method is null || audit.Verdict == AuditVerdict.Rejected)
            {
                log.LogWarning($"[PatchRegistry] {target.Id} not applied: {audit.Reason}.");
                return false;
            }

            harmony.Patch(method, Hook(prefix), Hook(postfix));
            _hits[target.Id] = 0;
            log.LogInfo($"[PatchRegistry] {target.Id} applied to {target.TypeName}.{target.MethodName} ({audit.Reason}).");
            return true;
        }
        catch (Exception error)
        {
            log.LogError($"[PatchRegistry] {target.Id} failed: {error}");
            return false;
        }
    }

    private static HarmonyMethod? Hook(string? name) =>
        name is null ? null : new HarmonyMethod(AccessTools.Method(typeof(GameHooks), name));

    private static MethodInfo? Resolve(PatchTarget target)
    {
        Assembly game = typeof(EFT.BotOwner).Assembly;
        Type? type = game.GetType(target.TypeName);
        if (type is not null && target.TypeArguments is not null)
        {
            Type?[] arguments = target.TypeArguments.Select(name => game.GetType(name)).ToArray();
            type = arguments.Contains(null) ? null : type.MakeGenericType(arguments!);
        }

        return type?.GetMethods(AccessTools.allDeclared).SingleOrDefault(method =>
            method.Name == target.MethodName
            && method.ReturnType.Name == target.ReturnType
            && method.GetParameters().Select(parameter => parameter.ParameterType.Name).SequenceEqual(target.ParameterTypes));
    }

    private static MethodFacts ReadFacts(MethodInfo? method)
    {
        if (method is null)
        {
            return default;
        }

        var inlined = method.GetCustomAttribute<InlinedIntoAttribute>();
        var shared = method.GetCustomAttribute<SharedBodyAttribute>();
        return new MethodFacts(true, true, shared?.Count ?? 0, inlined is not null,
            inlined?.Count ?? 0, inlined?.DirectCalls ?? 0, inlined?.ForwardsTo);
    }
}
