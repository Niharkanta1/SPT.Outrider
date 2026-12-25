using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP.Configuration;
using UnityEngine;

namespace Outrider.Plugin;

internal sealed class PluginSettings
{
    public PluginSettings(ConfigFile config)
    {
        InstallBrainHook = config.Bind("Measurement", "Install brain hook", true,
            "Restart required. Turn off to measure the native baseline without the hook. Takeovers then do not run.");
        CountPaths = config.Bind("Measurement", "Count native path failures", true,
            "Restart required. Records where the game's own pathfinding fails.");
        WatchNative = config.Bind("Measurement", "Watch native behaviours", true,
            "While a bot is held, records which behaviour the game would have picked. Changes nothing.");
        AutoProof = config.Bind("Proof", "Run automatically", true,
            "In each raid, take over nearby idle bots one after another, release them, and write a report.");
        ProofCount = config.Bind("Proof", "Takeovers per raid", 20,
            new ConfigDescription("Number of completed takeovers to aim for.", new AcceptableValueRange<int>(1, 100)));
        ProofConcurrency = config.Bind("Proof", "Bots at once", 3,
            new ConfigDescription("How many bots may be under test together.", new AcceptableValueRange<int>(1, 10)));
        NativeProbes = config.Bind("Proof", "Run native API probes", false,
            "Tries engine calls that could crash the game if they are broken. Use only in a test raid.");
        TakeNearest = config.Bind("Developer keys", "Send nearest bot to aim point",
            new KeyboardShortcut(KeyCode.F5, KeyCode.LeftControl), "Solo or host only.");
        ReleaseAll = config.Bind("Developer keys", "Release all bots",
            new KeyboardShortcut(KeyCode.F6, KeyCode.LeftControl), "Returns every controlled bot to native AI.");
        WriteReport = config.Bind("Developer keys", "Write report now",
            new KeyboardShortcut(KeyCode.F7, KeyCode.LeftControl), "Writes the current raid's report without ending the test.");
    }

    public ConfigEntry<bool> InstallBrainHook { get; }

    public ConfigEntry<bool> CountPaths { get; }

    public ConfigEntry<bool> WatchNative { get; }

    public ConfigEntry<bool> AutoProof { get; }

    public ConfigEntry<int> ProofCount { get; }

    public ConfigEntry<int> ProofConcurrency { get; }

    public ConfigEntry<bool> NativeProbes { get; }

    public ConfigEntry<KeyboardShortcut> TakeNearest { get; }

    public ConfigEntry<KeyboardShortcut> ReleaseAll { get; }

    public ConfigEntry<KeyboardShortcut> WriteReport { get; }
}
