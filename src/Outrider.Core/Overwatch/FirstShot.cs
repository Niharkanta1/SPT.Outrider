namespace Outrider.Core;

/// <summary>
/// A bot that comes at its enemy with the gun up shoots as soon as it sees it. Without this the game takes over, chooses an action,
/// and only then begins to aim: about a second in which the enemy stands in full view.
/// </summary>
public static class FirstShotRules
{
    /// <summary>Seconds of aiming by Outrider. Then the game's own action for shooting goes on.</summary>
    public const float OwnAim = 0.8f;

    /// <summary>Seconds until the game's combat gets the bot back.</summary>
    public const float Longest = 2.5f;

    /// <summary>A short break in the line of fire does not end it, in seconds.</summary>
    public const float LostFor = 0.5f;

    /// <summary>It puts the gun up on its way once the view to an enemy within this distance opens, in metres.</summary>
    public const float GunUpWithin = 30;

    private const float TargetSize = 0.3f;

    /// <summary>Seconds from the first sight to the finger. Somebody whose gun is on the place already needs half of the time.</summary>
    public static float Delay(float reactionTime, bool aimedAlready) => aimedAlready ? reactionTime / 2 : reactionTime;

    /// <summary>Degrees that the gun may be off when the finger moves: a body at that distance.</summary>
    public static float AimedWithin(float distance) => Math.Clamp(MathF.Atan2(TargetSize, Math.Max(distance, 0.1f)) * 180 / MathF.PI, 1.2f, 8);

    /// <summary>How far beside the target the bot aims, in metres. It grows with the distance and shrinks with the skill.</summary>
    public static float Miss(SkillLevel? level, float distance) => distance * level switch
    {
        SkillLevel.Deadly => 0.007f,
        SkillLevel.VeryHard => 0.011f,
        SkillLevel.Hard => 0.016f,
        SkillLevel.Easy => 0.035f,
        _ => 0.025f,
    };
}
