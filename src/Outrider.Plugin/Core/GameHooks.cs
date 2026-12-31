using System.Diagnostics;
using EFT;
using EFT.Ballistics;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Outrider.Core;
using UnityEngine;

namespace Outrider.Plugin;

/// <summary>
/// Harmony entry points. Each one forwards to the runtime and never lets an exception reach the game.
/// Targets and purposes are listed in <see cref="PatchTargets"/>.
/// </summary>
internal static class GameHooks
{
    private static long _brainsStart;
    private static bool _searchSkipped;

    public static RaidRuntime? Runtime { get; set; }

    public static void RaidStarted(BotsController __instance) =>
        Guard(PatchTargets.RaidStart.Id, runtime => runtime.StartRaid(__instance));

    public static void RaidEnding() =>
        Guard(PatchTargets.RaidEnd.Id, static runtime => runtime.EndRaid("game world disposed"));

    public static void BotActivated(BotOwner __instance)
    {
        RaidRuntime? runtime = Runtime;
        if (runtime is null)
        {
            return;
        }

        try
        {
            runtime.Patches.Hit(PatchTargets.BotActivate.Id);
            runtime.AddBot(__instance);
        }
        catch (Exception error)
        {
            runtime.Fail("bot activation", error);
        }
    }

    public static void BotDisposing(BotOwner __instance)
    {
        RaidRuntime? runtime = Runtime;
        if (runtime is null)
        {
            return;
        }

        try
        {
            runtime.Patches.Hit(PatchTargets.BotDispose.Id);
            runtime.RemoveBot(__instance.Pointer);
        }
        catch (Exception error)
        {
            runtime.Fail("bot removal", error);
        }
    }

    /// <summary>Returning false holds the native brain back for this update only.</summary>
    public static bool BrainUpdating(AICoreAgent<BotLogicDecision> __instance)
    {
        RaidRuntime? runtime = Runtime;
        if (runtime is null)
        {
            return true;
        }

        try
        {
            return runtime.OnBrainUpdate(__instance.Pointer);
        }
        catch (Exception error)
        {
            runtime.Fail("brain update", error);
            return true;
        }
    }

    public static void BrainsUpdating() => _brainsStart = Stopwatch.GetTimestamp();

    public static void BrainsUpdated() =>
        Runtime?.OnBrainsMeasured(Stopwatch.GetElapsedTime(_brainsStart).TotalMilliseconds);

    /// <summary>Returning false skips the search and tells the game that there is no path.</summary>
    public static bool PathFinding(Vector3 f, Vector3 t, ref Il2CppStructArray<Vector3>? corners, ref bool __result)
    {
        _searchSkipped = false;
        RaidRuntime? runtime = Runtime;
        if (runtime is null)
        {
            return true;
        }

        try
        {
            if (runtime.OnNativePathStarting(f, t))
            {
                return true;
            }

            corners = runtime.NoPath();
            __result = false;
            _searchSkipped = true;
            return false;
        }
        catch (Exception error)
        {
            runtime.Fail("path search", error);
            return true;
        }
    }

    public static void PathFound(Vector3 f, Vector3 t, Il2CppStructArray<Vector3>? corners, bool __result)
    {
        RaidRuntime? runtime = Runtime;
        if (runtime is null || _searchSkipped)
        {
            return;
        }

        try
        {
            runtime.OnNativePath(f, t, corners, __result);
        }
        catch (Exception error)
        {
            runtime.Fail("path check", error);
        }
    }

    /// <summary>Returning false lets the bot go on searching the container. The game asks again on the next update.</summary>
    public static bool LootPointReached(PatrolLootPointsData __instance) => Runtime?.MayTakeLoot(__instance) ?? true;

    public static void BodySearchStarted(BotDeadBodyWork __instance, DeadBody body) => Runtime?.OnBodySearch(__instance, body);

    /// <summary>Returning false leaves the body unhurt.</summary>
    public static bool DamageComing(Player __instance, DamageInfo damageInfo, EBodyPart bodyPartType) => Runtime?.MayHurt(__instance, damageInfo, bodyPartType) ?? true;

    /// <summary>Returning false lets the present treatment go on.</summary>
    public static bool FirstAidEnding(BotFirstAid __instance) => Runtime?.MayStopFirstAid(__instance) ?? true;

    /// <summary>The game asks this for every bot at every brain update, so nothing happens unless it says yes.</summary>
    public static void VehicleFeared(BotBewareBTR __instance, ref bool __result)
    {
        if (__result && Runtime is { } runtime)
        {
            __result = runtime.FearsVehicle(__instance);
        }
    }

    private static void Guard(string id, Action<RaidRuntime> action)
    {
        RaidRuntime? runtime = Runtime;
        if (runtime is null)
        {
            return;
        }

        try
        {
            runtime.Patches.Hit(id);
            action(runtime);
        }
        catch (Exception error)
        {
            runtime.Fail(id, error);
        }
    }
}
