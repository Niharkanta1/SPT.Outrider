using Outrider.Core;
using Outrider.Core.Recording;

namespace Outrider.Plugin;

/// <summary>
/// Gives every bot its personality and skill. Skill uses the game's own multipliers, which belong to one bot;
/// the detailed settings behind them are shared by all bots of a type and are never changed.
/// </summary>
internal sealed class Characters(PluginSettings settings, IReadOnlyDictionary<string, FightTeam> casting, Action<BlackboxRecord> record)
{
    private const float CheckInterval = 10;
    private readonly int _seed = Random.Shared.Next();
    private readonly DifficultyPreset _preset = settings.Difficulty.Value;
    private readonly Skill _custom = settings.ReadSkill();
    private readonly LevelShares _shares = settings.ReadShares();
    private readonly bool _deadlyBosses = settings.DeadlyBosses.Value;
    private readonly SenseSettings _senses = settings.ReadSenses();
    private readonly PersonalityChoice _personality = settings.Personality.Value;
    private readonly Dictionary<int, State> _states = [];
    private float _nextCheck;
    private float _now;

    public DifficultyPreset Preset => _preset;

    /// <summary>Bots whose values Outrider changed.</summary>
    public int Changed { get; private set; }

    /// <summary>Bots left alone because their values are shared with another bot. Should be zero.</summary>
    public int Shared { get; private set; }

    /// <summary>Scavs with the skills of PMCs.</summary>
    public int PlayerScavs { get; private set; }

    /// <summary>Times the game replaced a bot's values, so that they had to be set again.</summary>
    public int SetAgain { get; private set; }

    public SortedDictionary<PersonalityProfile, int> Profiles { get; } = [];

    /// <summary>How many bots of each kind got each level.</summary>
    public SortedDictionary<(BotGroup Group, SkillLevel Level), int> Levels { get; } = [];

    /// <summary>Per kind of bot: hearing and sight range as they are in the raid, headsets and scopes. From the moment they appeared.</summary>
    public SortedDictionary<string, List<(SkillValues Values, SenseGear Gear)>> Senses { get; } = [];

    /// <summary>Times a PMC changed to a weapon with another scope, or got or lost a headset.</summary>
    public int GearChanges { get; private set; }

    /// <summary>Times the gear of a bot could not be read. Should be zero.</summary>
    public int GearErrors { get; private set; }

    public void Create(BotHandle bot, float now)
    {
        _now = now;
        Personality personality = Personality.Draw(_personality, bot.MindType, die => Dice.Roll(_seed, bot.Id, die));
        bot.Personality = bot.Squad?.Shape(personality) ?? personality;
        PlayerScavs += bot.MindType != bot.BotType ? 1 : 0;
        Profiles[personality.Profile] = Profiles.GetValueOrDefault(personality.Profile) + 1;
        SkillLevel? level = DifficultyRules.LevelFor(_preset, _shares, bot.MindType, _deadlyBosses, Dice.Roll(_seed, bot.Id, 10));
        level = casting.TryGetValue(bot.ProfileId, out FightTeam? team) ? team.Level : level;
        bot.Rank = level;
        if (level is { } drawn)
        {
            Levels[(bot.Group, drawn)] = Levels.GetValueOrDefault((bot.Group, drawn)) + 1;
        }

        Skill? skill = DifficultyRules.For(_preset, level, _custom, bot.MindType, Dice.Roll(_seed, bot.Id, 9));
        bot.ReactionTime = (skill ?? Skill.Vanilla).ReactionTime;
        var state = new State { Factors = skill is { } own ? DifficultyRules.Factors(own) : null, NeverPanics = level == SkillLevel.Deadly, OwnHearing = bot.ReadSkill()?.HearingRange ?? 0 };
        _states.Add(bot.Id, state);
        SkillValues? before = bot.ReadSkill();
        Apply(state, bot);
        SkillValues? after = state.Settings != IntPtr.Zero ? bot.ReadSkill() : null;
        if (after is { } values)
        {
            string kind = BotTypes.IsElite(bot.BotType) ? "Boss, guard or other elite" : bot.MindType != bot.BotType ? "Player scav" : bot.Group.ToString();
            if (!Senses.TryGetValue(kind, out var list))
            {
                Senses.Add(kind, list = []);
            }

            list.Add((values, state.Gear));
        }

        bot.Description = new CharacterRecord(now, bot.Id, personality.Profile.ToString(), personality.Aggression, personality.Courage,
            personality.Composure, personality.Persistence, skill, before, after, level, state.Gear.Headset, state.Gear.Zoom);
        record(bot.Description);
    }

    /// <summary>Worse aim under fire, for as long as the bot's composure decides. Vanilla leaves the aim alone.</summary>
    public void SeeDanger(BotHandle bot, bool underFire, float now)
    {
        if (!_states.TryGetValue(bot.Id, out State? state) || state.Factors is null || state.NeverPanics)
        {
            return;
        }

        if (underFire)
        {
            state.CalmAt = now + bot.Personality.PanicTime;
        }

        bool panics = now < state.CalmAt;
        if (panics != state.Panics)
        {
            state.Panics = panics;
            bot.SetPanic(panics ? bot.Personality.PanicSpread : 1);
        }
    }

    public void Update(IEnumerable<BotHandle> bots, float now)
    {
        if (now < _nextCheck)
        {
            return;
        }

        _nextCheck = now + CheckInterval;
        _now = now;
        foreach (BotHandle bot in bots)
        {
            if (!_states.TryGetValue(bot.Id, out State? state) || state.Settings == IntPtr.Zero || !bot.IsAlive())
            {
                continue;
            }

            if (bot.SkillPointer() != state.Settings)
            {
                SetAgain++;
                state.Panics = false;
                bot.ForgetSkill();
                Apply(state, bot);
            }
            else if (bot.Group == BotGroup.Pmc && ReadGear(bot) is var gear && gear != state.Gear)
            {
                GearChanges++;
                state.Gear = gear;
                SetSenses(state, bot);
            }
        }
    }

    public void Remove(BotHandle bot) => _states.Remove(bot.Id);

    private void Apply(State state, BotHandle bot)
    {
        state.Settings = IntPtr.Zero;
        IntPtr settingsOfBot = bot.SkillPointer();
        if (state.Factors is not { } factors || settingsOfBot == IntPtr.Zero)
        {
            return;
        }

        if (_states.Values.Any(other => other.Settings == settingsOfBot))
        {
            Shared++;
            return;
        }

        bot.SetSkill(factors);
        state.Gear = ReadGear(bot);
        SetSenses(state, bot);
        state.Settings = settingsOfBot;
        Changed++;
    }

    /// <summary>Odd equipment must not cost a bot its skill, so an error counts as no gear.</summary>
    private SenseGear ReadGear(BotHandle bot)
    {
        try
        {
            return bot.ReadGear();
        }
        catch (Exception error)
        {
            if (GearErrors++ == 0)
            {
                record(new NoteRecord(_now, $"Could not read the gear of bot {bot.Id}: {error.GetType().Name}: {error.Message}"));
            }

            return SenseGear.None;
        }
    }

    private void SetSenses(State state, BotHandle bot)
    {
        bool elite = BotTypes.IsElite(bot.BotType);
        BotGroup group = BotTypes.GroupOf(bot.MindType);
        bot.SetSenses(SenseRules.Sight(group, elite, state.Gear.Zoom, _senses), SenseRules.Hearing(group, elite, state.Gear.Headset, state.OwnHearing, _senses));
    }

    private sealed class State
    {
        public SkillFactors? Factors;
        public bool NeverPanics;
        public float OwnHearing;
        public SenseGear Gear = SenseGear.None;
        public IntPtr Settings;
        public float CalmAt;
        public bool Panics;
    }
}
