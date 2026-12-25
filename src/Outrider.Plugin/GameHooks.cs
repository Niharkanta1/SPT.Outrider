using System.Diagnostics;
using EFT;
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

    public static void PathFinding() => Runtime?.OnNativePathStarting();

    public static void PathFound(Vector3 f, Vector3 t, bool __result)
    {
        RaidRuntime? runtime = Runtime;
        if (runtime is null)
        {
            return;
        }

        try
        {
            runtime.OnNativePath(f, t, __result);
        }
        catch (Exception error)
        {
            runtime.Fail("path check", error);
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
