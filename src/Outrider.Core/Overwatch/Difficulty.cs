namespace Outrider.Core;

public enum DifficultyPreset
{
    /// <summary>The game's own values, untouched.</summary>
    Vanilla,

    /// <summary>Every bot draws its own level; see <see cref="LevelShares"/>.</summary>
    Mixed,
    Easy,
    Normal,
    Hard,
    VeryHard,

    /// <summary>The player's own sliders.</summary>
    Custom,
}

public enum SkillLevel
{
    Easy,
    Normal,
    Hard,
    VeryHard,

    /// <summary>Bosses, their guards, cultists, raiders and rogues.</summary>
    Deadly,
}

/// <summary>Percent of bots at each level; the rest is normal.</summary>
public sealed record LevelShares(int ScavEasy = 10, int ScavHard = 20, int PmcEasy = 10, int PmcHard = 40, int PmcVeryHard = 10);

/// <summary>50 is the game's own value, 100 twice as good, 0 half as good. The player's sliders end at 100, levels may go higher.</summary>
public readonly record struct Skill(float Reaction, float AimSpeed, float Accuracy, float Sight, float Hearing)
{
    public const float Best = 150;
    public static readonly Skill Vanilla = new(50, 50, 50, 50, 50);

    /// <summary>Seconds from a clear line of fire until the bot must be shooting, before it has aimed.</summary>
    public float ReactionTime => Math.Clamp(0.75f - (0.0055f * Reaction), 0.05f, 0.75f);

    /// <summary>Moves every value by the same amount.</summary>
    public Skill Shift(float by) => new(Move(Reaction, by), Move(AimSpeed, by), Move(Accuracy, by), Move(Sight, by), Move(Hearing, by));

    private static float Move(float value, float by) => Math.Clamp(value + by, 0, Best);
}

/// <summary>What the game multiplies its own values by. 1 changes nothing.</summary>
/// <param name="SightGain">Higher notices faster.</param>
/// <param name="AimTime">Higher aims slower.</param>
/// <param name="Spread">Higher shoots worse.</param>
public readonly record struct SkillFactors(float SightGain, float AimTime, float Spread, float SightRange, float HearingRange)
{
    public static readonly SkillFactors None = new(1, 1, 1, 1, 1);
}

public static class DifficultyRules
{
    /// <summary>Largest personal difference between bots of one level.</summary>
    public const float PersonalShift = 4;

    /// <param name="roll">0 to 1, fixed for the bot.</param>
    /// <returns>Null when the bot has no level: untouched, or by the player's sliders.</returns>
    public static SkillLevel? LevelFor(DifficultyPreset preset, LevelShares shares, string type, bool deadlyBosses, float roll)
    {
        if (preset == DifficultyPreset.Vanilla)
        {
            return null;
        }

        if (BotTypes.IsElite(type))
        {
            return deadlyBosses ? SkillLevel.Deadly : null;
        }

        BotGroup group = BotTypes.GroupOf(type);
        if (group is not (BotGroup.Scav or BotGroup.Pmc))
        {
            // Infected, the BTR gunner and event characters.
            return null;
        }

        return preset switch
        {
            DifficultyPreset.Mixed => Draw(shares, group, roll * 100),
            DifficultyPreset.Custom => null,
            _ => (SkillLevel)(preset - DifficultyPreset.Easy),
        };
    }

    /// <param name="luck">0 to 1, fixed for the bot.</param>
    /// <returns>Null when the bot keeps the game's own values.</returns>
    public static Skill? For(DifficultyPreset preset, SkillLevel? level, Skill custom, string type, float luck)
    {
        BotGroup group = BotTypes.GroupOf(type);
        Skill? skill = level is { } own ? Of(own, group)
            : preset == DifficultyPreset.Custom && group is BotGroup.Scav or BotGroup.Pmc && !BotTypes.IsElite(type) ? custom
            : null;
        return skill?.Shift(((luck * 2) - 1) * PersonalShift);
    }

    /// <summary>Scavs react like ordinary people but shoot worse; trained bots are better in everything at the same level.</summary>
    public static Skill Of(SkillLevel level, BotGroup group) => (level, group) switch
    {
        (SkillLevel.Deadly, _) => new(130, 125, 80, 60, 60),
        (SkillLevel.Easy, BotGroup.Scav) => new(55, 60, 30, 45, 45),
        (SkillLevel.Normal, BotGroup.Scav) => new(75, 85, 45, 50, 50),
        (SkillLevel.Hard, BotGroup.Scav) => new(95, 105, 60, 55, 55),
        (SkillLevel.VeryHard, BotGroup.Scav) => new(110, 115, 75, 60, 60),
        (SkillLevel.Easy, _) => new(60, 65, 40, 50, 50),
        (SkillLevel.Normal, _) => new(80, 90, 55, 52, 52),
        (SkillLevel.Hard, _) => new(100, 110, 70, 56, 56),
        _ => new(120, 120, 78, 60, 60),
    };

    /// <summary>0 halves a skill, 100 doubles it.</summary>
    public static SkillFactors Factors(Skill skill) => new(
        Better(skill.Reaction), 1 / Better(skill.AimSpeed), 1 / Better(skill.Accuracy), Better(skill.Sight), Better(skill.Hearing));

    private static SkillLevel Draw(LevelShares shares, BotGroup group, float roll)
    {
        (int easy, int hard, int veryHard) = group == BotGroup.Scav ? (shares.ScavEasy, shares.ScavHard, 0) : (shares.PmcEasy, shares.PmcHard, shares.PmcVeryHard);
        return roll < easy ? SkillLevel.Easy
            : roll < easy + hard ? SkillLevel.Hard
            : roll < easy + hard + veryHard ? SkillLevel.VeryHard
            : SkillLevel.Normal;
    }

    private static float Better(float value) => MathF.Pow(2, (value - 50) / 50);
}
