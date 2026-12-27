using Outrider.Core;
using Outrider.Core.Recording;

namespace Outrider.Plugin;

/// <summary>
/// Gives every bot its personality and skill. Skill uses the game's own multipliers, which belong to one bot;
/// the detailed settings behind them are shared by all bots of a type and are never changed.
/// </summary>
internal sealed class Characters(PluginSettings settings, Action<BlackboxRecord> record)
{
    private const float CheckInterval = 10;
    private readonly int _seed = Random.Shared.Next();
    private readonly DifficultyPreset _preset = settings.Difficulty.Value;
    private readonly Skill _custom = settings.ReadSkill();
    private readonly LevelShares _shares = settings.ReadShares();
    private readonly bool _deadlyBosses = settings.DeadlyBosses.Value;
    private readonly PersonalityChoice _personality = settings.Personality.Value;
    private readonly Dictionary<int, State> _states = [];
    private float _nextCheck;

    public DifficultyPreset Preset => _preset;

    /// <summary>Bots whose values Outrider changed.</summary>
    public int Changed { get; private set; }

    /// <summary>Bots left alone because their values are shared with another bot. Should be zero.</summary>
    public int Shared { get; private set; }

    /// <summary>Times the game replaced a bot's values, so that they had to be set again.</summary>
    public int SetAgain { get; private set; }

    public SortedDictionary<PersonalityProfile, int> Profiles { get; } = [];

    /// <summary>How many bots of each kind got each level.</summary>
    public SortedDictionary<(BotGroup Group, SkillLevel Level), int> Levels { get; } = [];

    public void Create(BotHandle bot, float now)
    {
        Personality personality = Personality.Draw(_personality, bot.BotType, die => Dice.Roll(_seed, bot.Id, die));
        bot.Personality = personality;
        Profiles[personality.Profile] = Profiles.GetValueOrDefault(personality.Profile) + 1;
        SkillLevel? level = DifficultyRules.LevelFor(_preset, _shares, bot.BotType, _deadlyBosses, Dice.Roll(_seed, bot.Id, 10));
        if (level is { } drawn)
        {
            Levels[(bot.Group, drawn)] = Levels.GetValueOrDefault((bot.Group, drawn)) + 1;
        }

        Skill? skill = DifficultyRules.For(_preset, level, _custom, bot.BotType, Dice.Roll(_seed, bot.Id, 9));
        bot.ReactionTime = (skill ?? Skill.Vanilla).ReactionTime;
        var state = new State { Factors = skill is { } own ? DifficultyRules.Factors(own) : null, NeverPanics = level == SkillLevel.Deadly };
        _states.Add(bot.Id, state);
        SkillValues? before = bot.ReadSkill();
        Apply(state, bot);
        record(new CharacterRecord(now, bot.Id, personality.Profile.ToString(), personality.Aggression, personality.Courage,
            personality.Composure, personality.Persistence, skill, before, state.Settings != IntPtr.Zero ? bot.ReadSkill() : null, level));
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
        foreach (BotHandle bot in bots)
        {
            if (_states.TryGetValue(bot.Id, out State? state) && state.Settings != IntPtr.Zero && bot.IsAlive() && bot.SkillPointer() != state.Settings)
            {
                SetAgain++;
                state.Panics = false;
                bot.ForgetSkill();
                Apply(state, bot);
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
        state.Settings = settingsOfBot;
        Changed++;
    }

    private sealed class State
    {
        public SkillFactors? Factors;
        public bool NeverPanics;
        public IntPtr Settings;
        public float CalmAt;
        public bool Panics;
    }
}
