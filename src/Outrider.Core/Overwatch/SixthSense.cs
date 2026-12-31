namespace Outrider.Core;

/// <summary>
/// The game forgets a living enemy about 50 s after it was last seen and sends the bot back on patrol. With this help a bot keeps it
/// and feels roughly where it went, so that it comes after it, holds its position or heals, but never just walks away.
/// </summary>
public static class SixthSense
{
    /// <summary>Metres. Whoever gets farther away has escaped.</summary>
    public const float Reach = 120;

    /// <summary>Seconds without sight before the feeling begins; until then the last look counts.</summary>
    public const float From = 4;

    /// <summary>Seconds that the game's own clock is kept short of forgetting.</summary>
    private const float Margin = 10;
    private const float LeastError = 2;

    public static bool Keeps(float sinceSeen, float distance, float memory) => sinceSeen >= 0 && sinceSeen <= memory && distance <= Reach;

    /// <summary>
    /// The age to give the last sight in the game's clock, or null to leave it. It stays old, so the game does not take the enemy for
    /// one it has just seen.
    /// </summary>
    /// <param name="forgets">Seconds after which the game forgets.</param>
    public static float? Age(float age, float forgets) => forgets > Margin * 2 && age > forgets - Margin ? forgets - Margin : null;

    /// <summary>Seconds between two feelings.</summary>
    public static float Every(SkillLevel? level) => level switch
    {
        SkillLevel.Deadly => 4,
        SkillLevel.VeryHard => 5,
        SkillLevel.Hard => 6,
        SkillLevel.Easy => 12,
        _ => 8,
    };

    /// <summary>Metres by which the feeling may be off: a share of the distance, never exact.</summary>
    public static float Error(SkillLevel? level, float distance) => Math.Max(LeastError, distance * level switch
    {
        SkillLevel.Deadly => 0.06f,
        SkillLevel.VeryHard => 0.09f,
        SkillLevel.Hard => 0.12f,
        SkillLevel.Easy => 0.25f,
        _ => 0.17f,
    });

    /// <param name="turn">0 to 1, the direction of the error.</param>
    /// <param name="size">0 to 1, how much of the error.</param>
    public static Vec3 Place(Vec3 real, float error, float turn, float size)
    {
        // At least a third, so that a bot never knows the exact spot.
        float off = error * ((1 + (2 * size)) / 3);
        float angle = turn * MathF.Tau;
        return new(real.X + (MathF.Cos(angle) * off), real.Y, real.Z + (MathF.Sin(angle) * off));
    }
}

/// <summary>A hurt bot that lost sight of its enemy uses the moment: it changes its position and treats itself before it goes on.</summary>
public static class LullRules
{
    public const float CheckEvery = 2;
    private const float Quiet = 4;
    private const float Hurt = 0.7f;

    public static bool Suits(float sinceSeen, float sinceHit, float distance, float health, bool bleeds, bool destroyed, float tooClose) =>
        sinceSeen >= Quiet && sinceHit >= Quiet && distance >= tooClose && (health < Hurt || bleeds || destroyed);
}
