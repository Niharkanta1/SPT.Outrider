namespace Outrider.Core;

public enum DifficultyPreset
{
    /// <summary>The game's own values, untouched.</summary>
    Vanilla,
    Easy,
    Normal,
    Hard,
    Realistic,

    /// <summary>The player's own sliders.</summary>
    Custom,
}

/// <summary>0 to 100 each; 50 is the game's own value.</summary>
public readonly record struct Skill(float Reaction, float AimSpeed, float Accuracy, float Sight, float Hearing)
{
    public static readonly Skill Vanilla = new(50, 50, 50, 50, 50);

    /// <summary>Moves every slider by the same amount and keeps it between 0 and 100.</summary>
    public Skill Shift(float by) => new(Move(Reaction, by), Move(AimSpeed, by), Move(Accuracy, by), Move(Sight, by), Move(Hearing, by));

    private static float Move(float value, float by) => Math.Clamp(value + by, 0, 100);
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
    /// <summary>Largest personal difference between bots of one type.</summary>
    public const float PersonalShift = 8;

    public static Skill Of(DifficultyPreset preset, Skill custom) => preset switch
    {
        DifficultyPreset.Easy => new(25, 30, 25, 40, 40),
        DifficultyPreset.Hard => new(65, 65, 65, 55, 55),
        DifficultyPreset.Realistic => new(55, 60, 50, 45, 50),
        DifficultyPreset.Custom => custom,
        _ => Skill.Vanilla,
    };

    /// <param name="luck">0 to 1, fixed for the bot.</param>
    /// <returns>Null when the bot keeps the game's own values.</returns>
    public static Skill? For(DifficultyPreset preset, Skill custom, string type, bool changeBosses, float luck)
    {
        if (preset == DifficultyPreset.Vanilla || (BotTypes.IsProtected(type) && !changeBosses))
        {
            return null;
        }

        return Of(preset, custom).Shift(TypeShift(type) + (((luck * 2) - 1) * PersonalShift));
    }

    /// <summary>0 halves a skill, 100 doubles it.</summary>
    public static SkillFactors Factors(Skill skill) => new(
        Better(skill.Reaction), 1 / Better(skill.AimSpeed), 1 / Better(skill.Accuracy), Better(skill.Sight), Better(skill.Hearing));

    private static float Better(float value) => MathF.Pow(2, (value - 50) / 50);

    private static float TypeShift(string type) => BotTypes.GroupOf(type) switch
    {
        BotGroup.Scav => -10,
        BotGroup.Pmc => 5,
        BotGroup.Raider => 10,
        _ => 0,
    };
}
