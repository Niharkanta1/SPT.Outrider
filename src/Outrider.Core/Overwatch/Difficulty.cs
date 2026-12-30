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
public sealed record LevelShares(int ScavEasy = 10, int ScavHard = 60, int PmcEasy = 10, int PmcHard = 60, int PmcVeryHard = 20);

/// <summary>50 is the game's own value, 100 twice as good, 0 half as good. The player's sliders end at 100, levels may go higher.</summary>
public readonly record struct Skill(float Reaction, float AimSpeed, float Accuracy, float Sight, float Hearing)
{
    public const float Best = 150;
    public static readonly Skill Vanilla = new(50, 50, 50, 50, 50);

    /// <summary>A normal PMC, unless the player moves the sliders. All other levels lie around it.</summary>
    public static readonly Skill Usual = new(80, 90, 55, 75, 52);

    /// <summary>Seconds from a clear line of fire until the bot must be shooting, before it has aimed.</summary>
    public float ReactionTime => Math.Clamp(0.75f - (0.0055f * Reaction), 0.05f, 0.75f);

    /// <summary>Moves every value by the same amount.</summary>
    public Skill Shift(float by) => new(Move(Reaction, by), Move(AimSpeed, by), Move(Accuracy, by), Move(Sight, by), Move(Hearing, by));

    public static Skill operator +(Skill skill, Skill by) => new(Move(skill.Reaction, by.Reaction), Move(skill.AimSpeed, by.AimSpeed),
        Move(skill.Accuracy, by.Accuracy), Move(skill.Sight, by.Sight), Move(skill.Hearing, by.Hearing));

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

    /// <param name="sliders">Skill of a normal PMC; with Custom, of every scav and PMC.</param>
    /// <param name="luck">0 to 1, fixed for the bot.</param>
    /// <returns>Null when the bot keeps the game's own values.</returns>
    public static Skill? For(DifficultyPreset preset, SkillLevel? level, Skill sliders, string type, float luck)
    {
        BotGroup group = BotTypes.GroupOf(type);
        Skill? skill = level is { } own ? Of(own, group, sliders)
            : preset == DifficultyPreset.Custom && group is BotGroup.Scav or BotGroup.Pmc && !BotTypes.IsElite(type) ? sliders
            : null;
        return skill?.Shift(((luck * 2) - 1) * PersonalShift);
    }

    /// <summary>Scavs react almost like PMCs. They gain more aim speed and accuracy, because the game's own values for them are far worse: they still aim slower than PMCs.</summary>
    /// <param name="usual">Skill of a normal PMC.</param>
    public static Skill Of(SkillLevel level, BotGroup group, Skill usual) => usual + (level, group) switch
    {
        (SkillLevel.Deadly, _) => new(50, 35, 25, 8, 8),
        (SkillLevel.Easy, BotGroup.Scav) => new(-20, -25, -20, -15, -7),
        (SkillLevel.Normal, BotGroup.Scav) => new(-2, 12, -3, -5, -2),
        (SkillLevel.Hard, BotGroup.Scav) => new(18, 35, 20, 0, 3),
        (SkillLevel.VeryHard, BotGroup.Scav) => new(30, 45, 30, 5, 8),
        (SkillLevel.Easy, _) => new(-20, -25, -15, -10, -2),
        (SkillLevel.Normal, _) => default(Skill),
        (SkillLevel.Hard, _) => new(20, 20, 15, 4, 4),
        _ => new(40, 30, 23, 8, 8),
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
