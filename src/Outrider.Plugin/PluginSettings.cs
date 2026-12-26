using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP.Configuration;
using Outrider.Core;
using UnityEngine;

namespace Outrider.Plugin;

/// <summary>Player settings. BepInEx keeps numbers inside the ranges given here.</summary>
internal sealed class PluginSettings
{
    private readonly Dictionary<ModuleId, ConfigEntry<bool>> _modules = [];

    public PluginSettings(ConfigFile config)
    {
        Module(ModuleId.Trailhead, true, "Navigation. Skips path searches that are bound to fail, which freeze the game on large maps. Takes effect in the next raid.");
        Module(ModuleId.Overwatch, true, "Combat. Bots run to cover under fire, peek out of it, retreat to heal when badly hurt, and look for a target they lost. Takes effect in the next raid.");
        Module(ModuleId.Magpie, true, "Looting. Bots search the bodies of those they killed when the game would leave them. The game's own looting goes on in any case. Takes effect in the next raid.");
        Module(ModuleId.Errand, true, "Objectives. PMC groups travel between task places and other parts of the map; scavs stay near their post. Takes effect in the next raid.");
        Module(ModuleId.Blackbox, true, "Records what every bot does, for the raid report. Changes no behaviour. Takes effect in the next raid.");

        Difficulty = config.Bind("Difficulty", "Preset", DifficultyPreset.Normal,
            "How well bots see, react and shoot. Vanilla: the game's own values, untouched. Custom: the sliders below. Needs Overwatch. Takes effect in the next raid.");
        Reaction = Slider("Reaction", "How fast a bot notices what it could see.");
        AimSpeed = Slider("Aim speed", "How fast a bot aims.");
        Accuracy = Slider("Accuracy", "How close its shots land.");
        Sight = Slider("Sight range", "How far it sees. Weather and night still count.");
        Hearing = Slider("Hearing range", "How far it hears.");
        ChangeBosses = config.Bind("Difficulty", "Also change bosses", false, "Bosses and their followers have their own values in the game.");
        Personality = config.Bind("Personality", "Profile", PersonalityChoice.Mixed,
            "What bots prefer to do. Mixed: every bot draws its own, depending on its type. Needs Overwatch. Takes effect in the next raid.");
        Peek = config.Bind("Combat", "Peek", true, "Bots in cover lean out or look over it when they lost sight of their enemy.");
        ScavLeash = config.Bind("Objectives", "Scavs stay within, metres", 60,
            new ConfigDescription("How far a calm scav may go from the place where it appeared. 0: it roams as the game likes. Takes effect in the next raid.", new AcceptableValueRange<int>(0, 300)));
        PlayerTasks = config.Bind("Objectives", "PMCs visit your task places", true,
            "PMC groups prefer places where you have an open task. They know the place, never where you are. Works for the player on this machine, not for Fika clients. Takes effect in the next raid.");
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
        Practice = config.Bind("Developer", "Practice mode", false,
            "For testing: you take no damage. Bots still see you and shoot. Works at once, in solo or as host only. The raid report says that it was on.");
        Mark = config.Bind("Developer", "Mark this moment",
            new KeyboardShortcut(KeyCode.F7, KeyCode.LeftControl), "Press when a bot does something odd. The recording then names the time, the place and the nearest bots. Solo or host only.");
        Script = config.Bind("Developer", "Start the scripted test",
            new KeyboardShortcut(KeyCode.F8, KeyCode.LeftControl), "Removes the ordinary bots of this raid and sends waves of test bots, each to check one feature. You take no damage meanwhile. Press again to stop. Solo or host only.");
        TakeNearest = config.Bind("Developer", "Send nearest bot to aim point",
            new KeyboardShortcut(KeyCode.F5, KeyCode.LeftControl), "Needs the takeover test to be on. Solo or host only.");
        ReleaseAll = config.Bind("Developer", "Release all bots",
            new KeyboardShortcut(KeyCode.F6, KeyCode.LeftControl), "Returns every controlled bot to the game's AI.");

        void Module(ModuleId id, bool on, string text, string section = "Modules", string? key = null) =>
            _modules[id] = config.Bind(section, key ?? id.ToString(), on, text);

        ConfigEntry<int> Slider(string key, string text) => config.Bind("Difficulty", key, 50,
            new ConfigDescription(text + " 50 is the game's own value, 0 is half as good, 100 twice as good. Used by the Custom preset only.", new AcceptableValueRange<int>(0, 100)));
    }

    public ConfigEntry<DifficultyPreset> Difficulty { get; }

    public ConfigEntry<int> Reaction { get; }

    public ConfigEntry<int> AimSpeed { get; }

    public ConfigEntry<int> Accuracy { get; }

    public ConfigEntry<int> Sight { get; }

    public ConfigEntry<int> Hearing { get; }

    public ConfigEntry<bool> ChangeBosses { get; }

    public ConfigEntry<PersonalityChoice> Personality { get; }

    public ConfigEntry<bool> Peek { get; }

    public ConfigEntry<int> ScavLeash { get; }

    public ConfigEntry<bool> PlayerTasks { get; }

    public ConfigEntry<bool> Practice { get; }

    public ConfigEntry<KeyboardShortcut> Mark { get; }

    public ConfigEntry<KeyboardShortcut> Script { get; }

    public ConfigEntry<int> MaxEvaluations { get; }

    public ConfigEntry<int> RecordingSize { get; }

    public ConfigEntry<int> RecordingsKept { get; }

    public ConfigEntry<int> TestCount { get; }

    public ConfigEntry<int> TestConcurrency { get; }

    public ConfigEntry<KeyboardShortcut> TakeNearest { get; }

    public ConfigEntry<KeyboardShortcut> ReleaseAll { get; }

    public Skill ReadSkill() => new(Reaction.Value, AimSpeed.Value, Accuracy.Value, Sight.Value, Hearing.Value);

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
