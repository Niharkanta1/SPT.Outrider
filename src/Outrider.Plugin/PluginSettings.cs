using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP.Configuration;
using Outrider.Core;
using UnityEngine;

namespace Outrider.Plugin;

/// <summary>Player settings. BepInEx keeps numbers inside the ranges given here.</summary>
internal sealed class PluginSettings
{
    private const string NotBuilt = " Not built yet: it does nothing in this version. Takes effect in the next raid.";
    private readonly Dictionary<ModuleId, ConfigEntry<bool>> _modules = [];

    public PluginSettings(ConfigFile config)
    {
        Module(ModuleId.Trailhead, true, "Navigation. Skips path searches that are bound to fail, which freeze the game on large maps. Takes effect in the next raid.");
        Module(ModuleId.Overwatch, true, "Combat. Bots run to cover under fire, retreat to heal when badly hurt, and look for a target they lost. Takes effect in the next raid.");
        Module(ModuleId.Magpie, true, "Looting." + NotBuilt);
        Module(ModuleId.Errand, true, "Objectives." + NotBuilt);
        Module(ModuleId.Blackbox, true, "Records what every bot does, for the raid report. Changes no behaviour. Takes effect in the next raid.");

        MaxEvaluations = config.Bind("Performance", "Bot evaluations per frame", 4,
            new ConfigDescription("Upper limit. Lower spreads the work over more frames.", new AcceptableValueRange<int>(1, 20)));
        RecordingSize = config.Bind("Blackbox", "Largest recording in MB", 32,
            new ConfigDescription("Recording stops for that raid at this size.", new AcceptableValueRange<int>(1, 256)));
        RecordingsKept = config.Bind("Blackbox", "Recordings to keep", 10,
            new ConfigDescription("Older recordings are deleted when a raid starts.", new AcceptableValueRange<int>(1, 100)));

        Module(ModuleId.Developer, false,
            "Takes over idle bots one after another, moves them and gives them back. For testing only: bots will walk to random places.",
            "Developer", "Takeover test");
        TestCount = config.Bind("Developer", "Takeovers per raid", 20,
            new ConfigDescription("Number of completed takeovers to aim for.", new AcceptableValueRange<int>(1, 100)));
        TestConcurrency = config.Bind("Developer", "Bots at once", 3,
            new ConfigDescription("How many bots may be under test together.", new AcceptableValueRange<int>(1, 10)));
        TakeNearest = config.Bind("Developer", "Send nearest bot to aim point",
            new KeyboardShortcut(KeyCode.F5, KeyCode.LeftControl), "Needs the takeover test to be on. Solo or host only.");
        ReleaseAll = config.Bind("Developer", "Release all bots",
            new KeyboardShortcut(KeyCode.F6, KeyCode.LeftControl), "Returns every controlled bot to the game's AI.");

        void Module(ModuleId id, bool on, string text, string section = "Modules", string? key = null) =>
            _modules[id] = config.Bind(section, key ?? id.ToString(), on, text);
    }

    public ConfigEntry<int> MaxEvaluations { get; }

    public ConfigEntry<int> RecordingSize { get; }

    public ConfigEntry<int> RecordingsKept { get; }

    public ConfigEntry<int> TestCount { get; }

    public ConfigEntry<int> TestConcurrency { get; }

    public ConfigEntry<KeyboardShortcut> TakeNearest { get; }

    public ConfigEntry<KeyboardShortcut> ReleaseAll { get; }

    public ModuleSet ReadModules()
    {
        ModuleSet set = default;
        foreach ((ModuleId id, ConfigEntry<bool> entry) in _modules)
        {
            set = set.With(id, entry.Value);
        }

        return set;
    }
}
