using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP.Configuration;
using Outrider.Core;
using UnityEngine;

namespace Outrider.Plugin;

/// <summary>Player settings. BepInEx keeps numbers inside the ranges given here.</summary>
internal sealed class PluginSettings
{
    private readonly Dictionary<ModuleId, ConfigEntry<bool>> _modules = [];

#if RELEASE_BUILD
    private const bool HidesDeveloper = true;
#else
    private const bool HidesDeveloper = false;
#endif

    public PluginSettings(ConfigFile config)
    {
        // Players get a build without the options for testing: they keep their defaults in a file that is never written, and their keys do nothing.
        ConfigFile developer = HidesDeveloper ? new ConfigFile(Path.Combine(BepInEx.Paths.ConfigPath, "Outrider.hidden"), false) { SaveOnConfigSet = false } : config;
        Module(ModuleId.Trailhead, true, "Navigation. Skips path searches that are bound to fail, which freeze the game on large maps. Takes effect in the next raid.");
        Module(ModuleId.Overwatch, true, "Combat. Bots run to cover under fire, peek out of it, retreat to heal when badly hurt, and look for a target they lost. Takes effect in the next raid.");
        Module(ModuleId.Magpie, true, "Looting. Bots search the bodies of those they killed and sometimes others, and looting takes a realistic time. The game's own looting goes on in any case. Takes effect in the next raid.");
        Module(ModuleId.Errand, true, "Objectives. PMCs loot, do tasks and hunt; scavs guard, roam a little and rarely change place. Takes effect in the next raid.");
        Module(ModuleId.Muster, true, "Bot placement. Brings new PMC and scav groups later in the raid, far from you and out of sight. The game itself still fills the map at the start. Not on the Lab and other special maps. Takes effect in the next raid.");

        Difficulty = config.Bind("Difficulty", "Bot skill", DifficultyPreset.Mixed,
            "How well bots see, react and shoot. Mixed: every bot draws its own level, in the shares below. Easy to VeryHard: all scavs and PMCs at that level. Custom: all scavs and PMCs exactly as the sliders below. Vanilla: the game's own values, untouched. Needs Overwatch. Takes effect in the next raid.");
        DeadlyBosses = config.Bind("Difficulty", "Bosses are always deadly", true, "Bosses, their guards, cultists, raiders and rogues get the highest level with every setting except Vanilla. Off: they keep the game's own values.");
        ScavEasy = Share("Easy scavs, percent", 10);
        ScavHard = Share("Hard scavs, percent", 60);
        PmcEasy = Share("Easy PMCs, percent", 10);
        PmcHard = Share("Hard PMCs, percent", 60);
        PmcVeryHard = Share("Very hard PMCs, percent", 20);
        Reaction = Slider("Reaction", Skill.Usual.Reaction, "How fast a bot notices what it could see.");
        AimSpeed = Slider("Aim speed", Skill.Usual.AimSpeed, "How fast a bot aims.");
        Accuracy = Slider("Accuracy", Skill.Usual.Accuracy, "How close its shots land.");
        Sight = Slider("Sight range", Skill.Usual.Sight, "How far it sees. Weather and night still count.");
        Hearing = Slider("Hearing range", Skill.Usual.Hearing, "How far it hears.");
        ExtraHearing = config.Bind("Difficulty", "Extra hearing, percent", 100,
            new ConfigDescription("100: scavs hear twice as far as in the unmodded game, PMCs 50 percent farther, PMCs with a headset 100, and guards of bosses about as well as raiders. Calm bots also hear the steps of players near them more reliably. 0: only the skill level counts. Not used by Vanilla. Takes effect in the next raid.", new AcceptableValueRange<int>(0, 200)));
        ScopeSight = config.Bind("Difficulty", "Extra sight with scopes, percent", 100,
            new ConfigDescription("100: a PMC with a scope sees farther, by 25 percent with 2x, 50 with 4x, 75 with 8x and 80 at most. 0: scopes do not count, as in the unmodded game. Not used by Vanilla. Takes effect in the next raid.", new AcceptableValueRange<int>(0, 200)));
        Personality = config.Bind("Personality", "Profile", PersonalityChoice.Mixed,
            "What bots prefer to do. Mixed: every bot draws its own, depending on its type. Needs Overwatch. Takes effect in the next raid.");
        Peek = config.Bind("Combat", "Peek", true, "Bots in cover lean out or look over it when they lost sight of their enemy.");
        LeaveLightWounds = config.Bind("Combat", "Fight on with light wounds", true,
            "Bots do not treat a light wound while they see an enemy or are shot at, and stop when one shows up. Heavy bleeding, less than half health, or a badly hurt head or chest are treated as in the unmodded game. Part of Overwatch. Takes effect in the next raid.");
        FriendlyFire = config.Bind("Combat", "Bots hurt their friends", false,
            "Off: shots and grenades of a bot do no damage to its own squad and to bots of its kind that are not its enemies. Enemy squads of the same side still hurt each other, and a bot can still die of its own grenade. On: as in the unmodded game. Never changes damage to or from players. Needs Overwatch. Takes effect in the next raid.");
        SquadStyle = config.Bind("Squads", "Squad style", SquadChoice.Mixed,
            "The character of a group of two or more. Mixed: every group draws its own. Raiders push hard, Operators are calm and go round your side, Ghosts avoid fights, Rookies are loud and disorderly, Regulars are balanced. Off: every bot is itself. Needs Overwatch. Takes effect in the next raid.");
        Push = config.Bind("Modules", "Push weak enemies", true, "Bots run from cover to cover towards an enemy that reloads, heals, is badly hurt or stands alone against three. Bold ones do it more often. Part of Overwatch. Takes effect in the next raid.");
        Grenades = config.Bind("Combat", "Throw grenades", true, "PMCs and scavs with a fragmentation grenade throw it at an enemy behind cover, or between the two of them to run away when they are hurt or low on ammunition. Never near friends. The game's own throws stay. Part of Overwatch. Takes effect in the next raid.");
        Suppress = config.Bind("Combat", "Suppressing fire", true, "A squad member shoots short bursts at the place where an enemy hides, while a friend goes round it, pushes, searches or gets away. Part of Overwatch. Takes effect in the next raid.");
        FairHelp = config.Bind("Combat", "Fair help for bots", true, "Bots guess better where a lost enemy is than the game tells them: for 20 s they look towards its real place, never exactly, the skilled ones closest. They do not forget an enemy within 120 m for up to 4 minutes and feel roughly where it goes. They turn round when an enemy is close behind them, take a painkiller for a destroyed limb, and get the health when the game's own treatment did nothing although they went through all of it. Off: only what the game gives them. Needs Overwatch. Takes effect in the next raid.");
        Corners = config.Bind("Modules", "Work corners", true, "Bosses, their guards and skilled PMCs no longer run round a corner at you. They hold the angle, or come round with the gun up and shoot a moment before they see you. Needs a difficulty other than Vanilla. Part of Overwatch. Takes effect in the next raid.");
        HeadShots = Percent("Difficulty", "Bosses aim for the head, percent", 50, "How often bosses, their guards and other elites aim for the head when they see it. Very hard PMCs do it four fifths as often, hard ones half as often, others and scavs never. 0: as the game likes. Takes effect in the next raid.");
        Flank = config.Bind("Squads", "Go round the side", true, "While one member of a group keeps you busy, another one comes from the side. Needs a squad style. Takes effect in the next raid.");
        Leave = config.Bind("Objectives", "PMCs leave through exits", true,
            "PMCs and player scavs go to an open exit in the later part of the raid, wait there and are gone, like players. New groups then come as set under Placement. Takes effect in the next raid.");
        MarkHotSpot = config.Bind("Objectives", "Mark a hot zone here",
            new KeyboardShortcut(KeyCode.F9, KeyCode.LeftControl), "Adds the place where you stand to BepInEx/config/Outrider.hotzones.json. PMCs, most of all groups, then like to go there. The first place you mark on a map gets priority 1, the highest, the next one 2, and so on. You can edit names, priorities and weights in the file, or delete places. Solo or host only.");
        HotZoneSource = config.Bind("Objectives", "Hot zones", HotZoneChoice.BuiltInAndMine,
            "Which hot zones PMCs visit. BuiltIn: those that come with Outrider, on all maps except Icebreaker and Terminal. Mine: those in Outrider.hotzones.json. One of yours replaces a built-in one at the same place; with weight 0 it turns it off. Takes effect in the next raid.");
        HotZonePull = config.Bind("Objectives", "Hot zone pull", Outrider.Core.HotZonePull.Normal,
            "How much hot zones attract compared with other places. Low: half. High: twice, so that more fights happen there. Takes effect in the next raid.");
        ScavLeash = config.Bind("Objectives", "Scavs stay within, metres", 60,
            new ConfigDescription("How far a calm scav may go from the place where it appeared. 0: it roams as the game likes. Takes effect in the next raid.", new AcceptableValueRange<int>(0, 300)));
        PlayerTasks = config.Bind("Objectives", "PMCs visit your task places", true,
            "PMC groups prefer places where you have an open task. They know the place, never where you are. Works for the player on this machine, not for Fika clients. Takes effect in the next raid.");
        GoalLoot = Percent("Objectives", "PMCs go looting, percent", 40, "How often a PMC sets out for a place with loot, mostly rich ones and those in hot zones. The three shares need not add up to 100. Takes effect in the next raid.");
        GoalQuest = Percent("Objectives", "PMCs go questing, percent", 50, "How often a PMC sets out for a place that belongs to a task.");
        GoalHunt = Percent("Objectives", "PMCs go hunting, percent", 10, "How often a single PMC sets out for airdrops, homes of bosses and the richest places. Groups do it twice as often. PMCs with a sniper rifle also watch from high places.");
        PmcRun = Percent("Objectives", "PMCs run on their way, percent", 50, "How much of the time calm PMCs run on longer ways. They keep a reserve of stamina and walk near doors, the goal and enemies, so the real share is a little lower. 0: they walk. Takes effect in the next raid.");
        ScavRoam = Percent("Objectives", "Scavs roam and loot, percent", 20, "How often a scav strolls and loots near its post instead of guarding it. Takes effect in the next raid.");
        ScavMove = Percent("Objectives", "Scavs change place, percent", 10, "How often a scav moves to a neighbouring place, up to 200 m away, which becomes its new post.");
        LootTime = config.Bind("Looting", "Looting time, percent", 100,
            new ConfigDescription("100: 5 to 20 s for a container or a body, longer for bigger containers and backpacks. 0: as fast as the game does it. Needs Magpie. Takes effect in the next raid.", new AcceptableValueRange<int>(0, 300)));
        LeastPmcs = config.Bind("Placement", "Fewest PMCs alive", 5,
            new ConfigDescription("New PMC groups come, far from you and out of sight, so that at least this many are alive. From 3 on Outrider keeps one more, because a new group needs a minute or more. The number is for a large map; Factory gets 40 percent of it, Ground Zero 100, Reserve 90, Streets 110. Stops 15 minutes before the end. 0: none. Takes effect in the next raid.", new AcceptableValueRange<int>(0, 12)));
        LeastScavs = config.Bind("Placement", "Fewest scavs alive", 20,
            new ConfigDescription("The same for scavs, as far as the limit of all bots leaves room.", new AcceptableValueRange<int>(0, 30)));
        MostBots = config.Bind("Placement", "Most bots alive", 25,
            new ConfigDescription("All bots together, bosses included, for a large map; smaller maps get their share. Above it, scavs far from you and out of sight leave the raid. Every bot costs about 0.2 ms per frame. Takes effect in the next raid.", new AcceptableValueRange<int>(10, 40)));
        Sleep = config.Bind("Performance", "Stop distant scavs", true,
            "Scavs farther than 250 m from every player and away from PMCs are switched off until somebody comes closer than 200 m or aims at them. Saves frame time.");
        PlayerScavs = Percent("Placement", "Player scavs, percent", 25, "How many of the scav groups that come after a quarter of the raid behave like player scavs: alone or in pairs, they roam the whole map, loot and leave through an exit. Takes effect in the next raid.");
        Hostility = config.Bind("Placement", "PMCs against scavs", HostilityChoice.Balanced,
            "How often a PMC group and a scav group are enemies. AsSpt: untouched. Balanced: in 95 percent of all cases, both ways. Wiki: always, as in the live game. Custom: the two sliders below. Except with AsSpt, PMC squads of the same side are enemies too: 85 percent between solo PMCs, 95 with a squad of 2 or 3, always with a squad of 4. Bots that are not enemies still defend themselves. Never changes how bots see you.");
        PmcsAttackScavs = config.Bind("Placement", "PMCs attack scavs, percent", 95,
            new ConfigDescription("For Custom only.", new AcceptableValueRange<int>(0, 100)));
        ScavsAttackPmcs = config.Bind("Placement", "Scavs attack PMCs, percent", 95,
            new ConfigDescription("For Custom only.", new AcceptableValueRange<int>(0, 100)));
        MaxEvaluations = config.Bind("Performance", "Bot evaluations per frame", 4,
            new ConfigDescription("Upper limit. Lower spreads the work over more frames.", new AcceptableValueRange<int>(1, 20)));
        RecordingSize = developer.Bind("Developer", "Largest recording, MB", 96,
            new ConfigDescription("For Record decisions. Recording stops for that raid at this size.", new AcceptableValueRange<int>(1, 256)));
        RecordingsKept = developer.Bind("Developer", "Recordings to keep", 10,
            new ConfigDescription("For Record decisions. Older recordings and reports are deleted when a raid starts.", new AcceptableValueRange<int>(1, 100)));

        // Its own key, because the file still holds "Blackbox = true" from the time when Outrider recorded every raid.
        Module(ModuleId.Blackbox, false,
            "Records every decision of every bot, to find faults in Outrider. Not needed for playing: to watch your raids again, use the mod Outrider 3D Replay, which records them itself. Takes effect in the next raid.",
            "Developer", "Record decisions");
        Module(ModuleId.Developer, false,
            "Takes over idle bots one after another, moves them and gives them back. For testing only: bots will walk to random places.",
            "Developer", "Takeover test");
        TestCount = developer.Bind("Developer", "Takeovers per raid", 20,
            new ConfigDescription("Number of completed takeovers to aim for.", new AcceptableValueRange<int>(1, 100)));
        TestConcurrency = developer.Bind("Developer", "Bots at once", 3,
            new ConfigDescription("How many bots may be under test together.", new AcceptableValueRange<int>(1, 10)));
        Practice = developer.Bind("Developer", "Practice mode", false,
            "For testing: you take no damage and your stamina does not run out. Bots still see you and shoot. Works at once, in solo or as host only. The raid report says that it was on.");
        Unseen = developer.Bind("Developer", "Bots ignore you", false,
            "For testing: no bot counts you as an enemy, so you can watch them. Works at once, in solo or as host only. The raid report says that it was on.");
        StagedFights = developer.Bind("Developer", "Start the staged fights",
            Shortcut(KeyCode.F2), "Removes the ordinary bots of this raid and lets four USEC fight four BEAR, one fight after another, while you watch. Bots ignore you and you take no damage until you leave the raid. Press again to stop. Made for Factory. Solo or host only.");
        FightList = developer.Bind("Developer", "Staged fights", FightPlan.Default,
            "USEC against BEAR, separated by semicolons. Skill: Easy, Normal, Hard, VeryHard, Deadly. Style: Raiders, Operators, Ghosts, Rookies, Regulars. Takes effect in the next raid.");
        ShowSenses = developer.Bind("Developer", "Show senses", false,
            "For testing: draws around bots near you what they can see, green to red as they notice you, and how far they hear your last step (blue) and shot (violet), with a text over each bot. Shows bots through walls and costs frame time. Works at once, in solo or as host only. The raid report says that it was on.");
        SenseRange = developer.Bind("Developer", "Show senses within, metres", 100,
            new ConfigDescription("Bots farther from you are not shown.", new AcceptableValueRange<int>(20, 200)));
        ToggleSenses = developer.Bind("Developer", "Show senses on or off",
            Shortcut(KeyCode.F10), "Switches the setting above.");
        Mark = developer.Bind("Developer", "Mark this moment",
            Shortcut(KeyCode.F7), "Press when a bot does something odd. The recording then names the time, the place and the nearest bots. Solo or host only.");
        Script = developer.Bind("Developer", "Start the scripted test",
            Shortcut(KeyCode.F8), "Removes the ordinary bots of this raid and sends waves of test bots, each to check one feature. You take no damage meanwhile. Press again to stop. Solo or host only.");
        ScriptWaves = developer.Bind("Developer", "Only these waves of the scripted test", "",
            "Parts of wave names, separated by commas, such as: Peek, Retreat. Empty: all waves. Takes effect in the next raid.");
        BodyCost = developer.Bind("Developer", "Start the body cost test",
            Shortcut(KeyCode.F3), "Removes the ordinary bots of this raid, brings 20 distant scavs and measures how much frame time their bodies cost. Stand still for about six minutes. Press again to stop. Solo or host only.");
        Photograph = developer.Bind("Developer", "Photograph the map",
            Shortcut(KeyCode.F11), "Takes pictures of the whole map from above, one from outside and one per floor, from which the maps of the replay and of Paper Maps are drawn. They are saved in BepInEx/Outrider/maps. Stand still in a safe place for about a minute; the game stutters meanwhile. Press again to stop. Needed once per map. Solo or host only.");
        TakeNearest = developer.Bind("Developer", "Send nearest bot to aim point",
            Shortcut(KeyCode.F5), "Needs the takeover test to be on. Solo or host only.");
        ReleaseAll = developer.Bind("Developer", "Release all bots",
            Shortcut(KeyCode.F6), "Returns every controlled bot to the game's AI.");

        Version = config.Bind("Internal", "Settings version", 0,
            new ConfigDescription("Outrider uses this to renew old default values once. Do not change it.", null, new ConfigurationManagerAttributes()));
        Renew();

        void Module(ModuleId id, bool on, string text, string section = "Modules", string? key = null) =>
            _modules[id] = (section == "Developer" ? developer : config).Bind(section, key ?? id.ToString(), on, text);

        static KeyboardShortcut Shortcut(KeyCode key) => HidesDeveloper ? KeyboardShortcut.Empty : new KeyboardShortcut(key, KeyCode.LeftControl);

        ConfigEntry<int> Percent(string section, string key, int percent, string text) => config.Bind(section, key, percent,
            new ConfigDescription(text, new AcceptableValueRange<int>(0, 100)));

        ConfigEntry<int> Share(string key, int percent) => config.Bind("Difficulty", key, percent,
            new ConfigDescription("For Mixed only. The rest is normal.", new AcceptableValueRange<int>(0, 100)));

        ConfigEntry<int> Slider(string key, float value, string text) => config.Bind("Difficulty", key, (int)value,
            new ConfigDescription(text + " 50 is the game's own value, 0 is half as good, 100 twice as good. This is a normal PMC; easy and hard levels, scavs and bosses lie below or above it by a fixed amount. With Custom every scav and PMC is exactly like this. Not used by Vanilla. Takes effect in the next raid.", new AcceptableValueRange<int>(0, 100)));
    }

    /// <summary>The file keeps old defaults for ever, so a value that is still the old default gets the new one. Changed values stay.</summary>
    private void Renew()
    {
        foreach ((ConfigEntry<int> entry, int since, int old) in new[]
        {
            (ScavHard, 1, 20), (PmcHard, 1, 40), (PmcVeryHard, 1, 10), (Reaction, 1, 50), (AimSpeed, 1, 50), (Accuracy, 1, 50), (Sight, 1, 50), (Hearing, 1, 50),
        })
        {
            if (Version.Value < since && entry.Value == old)
            {
                entry.Value = (int)entry.DefaultValue;
            }
        }

        Version.Value = LatestVersion;
    }

    private const int LatestVersion = 1;

    private ConfigEntry<int> Version { get; }

    public ConfigEntry<DifficultyPreset> Difficulty { get; }

    public ConfigEntry<int> Reaction { get; }

    public ConfigEntry<int> AimSpeed { get; }

    public ConfigEntry<int> Accuracy { get; }

    public ConfigEntry<int> Sight { get; }

    public ConfigEntry<int> Hearing { get; }

    public ConfigEntry<int> ExtraHearing { get; }

    public ConfigEntry<int> ScopeSight { get; }

    public ConfigEntry<bool> DeadlyBosses { get; }

    public ConfigEntry<int> ScavEasy { get; }

    public ConfigEntry<int> ScavHard { get; }

    public ConfigEntry<int> PmcEasy { get; }

    public ConfigEntry<int> PmcHard { get; }

    public ConfigEntry<int> PmcVeryHard { get; }

    public ConfigEntry<PersonalityChoice> Personality { get; }

    public ConfigEntry<bool> Peek { get; }

    public ConfigEntry<bool> LeaveLightWounds { get; }

    public ConfigEntry<bool> FriendlyFire { get; }

    public ConfigEntry<SquadChoice> SquadStyle { get; }

    public ConfigEntry<bool> Corners { get; }

    public ConfigEntry<bool> Grenades { get; }

    public ConfigEntry<bool> FairHelp { get; }

    public ConfigEntry<bool> Suppress { get; }

    public ConfigEntry<int> HeadShots { get; }

    public ConfigEntry<bool> Flank { get; }

    public ConfigEntry<bool> Push { get; }

    public ConfigEntry<int> MostBots { get; }

    public ConfigEntry<bool> Sleep { get; }

    public ConfigEntry<bool> Leave { get; }

    public ConfigEntry<KeyboardShortcut> MarkHotSpot { get; }

    public ConfigEntry<HotZoneChoice> HotZoneSource { get; }

    public ConfigEntry<HotZonePull> HotZonePull { get; }

    public ConfigEntry<int> PlayerScavs { get; }

    public ConfigEntry<int> ScavLeash { get; }

    public ConfigEntry<bool> PlayerTasks { get; }

    public ConfigEntry<int> GoalLoot { get; }

    public ConfigEntry<int> GoalQuest { get; }

    public ConfigEntry<int> GoalHunt { get; }

    public ConfigEntry<int> PmcRun { get; }

    public ConfigEntry<int> ScavRoam { get; }

    public ConfigEntry<int> ScavMove { get; }

    public ConfigEntry<int> LootTime { get; }

    public ConfigEntry<int> LeastPmcs { get; }

    public ConfigEntry<int> LeastScavs { get; }

    public ConfigEntry<HostilityChoice> Hostility { get; }

    public ConfigEntry<int> PmcsAttackScavs { get; }

    public ConfigEntry<int> ScavsAttackPmcs { get; }

    public ConfigEntry<bool> Practice { get; }

    public ConfigEntry<bool> Unseen { get; }

    public ConfigEntry<KeyboardShortcut> StagedFights { get; }

    public ConfigEntry<string> FightList { get; }

    public ConfigEntry<bool> ShowSenses { get; }

    public ConfigEntry<int> SenseRange { get; }

    public ConfigEntry<KeyboardShortcut> ToggleSenses { get; }

    public ConfigEntry<KeyboardShortcut> Mark { get; }

    public ConfigEntry<KeyboardShortcut> Script { get; }

    public ConfigEntry<string> ScriptWaves { get; }

    public ConfigEntry<KeyboardShortcut> BodyCost { get; }

    public ConfigEntry<int> MaxEvaluations { get; }

    public ConfigEntry<int> RecordingSize { get; }

    public ConfigEntry<int> RecordingsKept { get; }

    public ConfigEntry<int> TestCount { get; }

    public ConfigEntry<int> TestConcurrency { get; }

    public ConfigEntry<KeyboardShortcut> Photograph { get; }

    public ConfigEntry<KeyboardShortcut> TakeNearest { get; }

    public ConfigEntry<KeyboardShortcut> ReleaseAll { get; }

    public MusterSettings ReadMuster() => new(LeastPmcs.Value, LeastScavs.Value, MostBots.Value);

    public GoalShares ReadGoals() => new(GoalLoot.Value, GoalQuest.Value, GoalHunt.Value);

    public DutyShares ReadDuties() => new(ScavRoam.Value, ScavMove.Value);

    public LevelShares ReadShares() => new(ScavEasy.Value, ScavHard.Value, PmcEasy.Value, PmcHard.Value, PmcVeryHard.Value);

    public SenseSettings ReadSenses() => new(ExtraHearing.Value, ScopeSight.Value);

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

/// <summary>Hides an entry from the F12 menu, which looks for a tag of exactly this name with this field.</summary>
internal sealed class ConfigurationManagerAttributes
{
    public bool? Browsable = false;
}
