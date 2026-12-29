using System.Diagnostics;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using Il2CppInterop.Runtime.Injection;
using Outrider.Core;
using UnityEngine;

namespace Outrider.Plugin;

[BepInPlugin(ModInfo.Guid, ModInfo.PluginName, ModInfo.Version)]
public sealed class OutriderPlugin : BasePlugin
{
    internal static ManualLogSource Logger { get; private set; } = null!;

    public override void Load()
    {
        Logger = Log;
        var settings = new PluginSettings(Config);
        string gameBuild = FileVersionInfo.GetVersionInfo(BepInEx.Paths.ExecutablePath).ProductVersion ?? "unknown";
        if (!gameBuild.StartsWith(ModInfo.TestedGameBuild, StringComparison.Ordinal))
        {
            Log.LogWarning($"[Compatibility] Game build is '{gameBuild}'; tested build is {ModInfo.TestedGameBuild}.");
        }

        var patches = new PatchRegistry(new Harmony(ModInfo.Guid), Log);
        var runtime = new RaidRuntime(settings, patches, gameBuild, Log);
        GameHooks.Runtime = runtime;
        if (!patches.Install(settings.ReadModules()))
        {
            GameHooks.Runtime = null;
            Log.LogError("[PatchRegistry] A required patch is unavailable. Outrider is disabled; native AI is unchanged.");
            return;
        }

        ClassInjector.RegisterTypeInIl2Cpp<OutriderDriver>();
        AddComponent<OutriderDriver>();
        Log.LogInfo($"{ModInfo.Name} {ModInfo.Version} loaded. Modules: {settings.ReadModules()}.");
    }
}

/// <summary>Gives the runtime a per-frame call on the Unity main thread.</summary>
public sealed class OutriderDriver(IntPtr pointer) : MonoBehaviour(pointer)
{
    public void Update() => GameHooks.Runtime?.FrameUpdate();
}
