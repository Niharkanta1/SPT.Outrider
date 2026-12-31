using Outrider.Core.Recording;

namespace Outrider.Core;

/// <summary>
/// A small, deliberate help: the game keeps the place where an enemy was last seen, so bots stare at an empty corner while the enemy
/// already stands beside it. A good player guesses better, so for a while a bot looks closer to where the enemy really is.
/// </summary>
public static class GuessRules
{
    /// <summary>Seconds after the last news; later nobody can guess.</summary>
    public const float KnowsFor = 20;

    /// <summary>Metres that the enemy may have moved.</summary>
    private const float Farthest = 30;

    /// <summary>A bot turns round when it looks this far away from the place, in degrees.</summary>
    private const float LooksAway = 50;
    private const float TurnsWithin = 45;
    private const float TurnsFor = 60;

    /// <summary>How much of the way from the last known to the real place the guess covers, 0 to 1. It is never exact.</summary>
    public static float Share(SkillLevel? level) => level switch
    {
        SkillLevel.Deadly => 0.9f,
        SkillLevel.VeryHard => 0.8f,
        SkillLevel.Hard => 0.7f,
        SkillLevel.Normal => 0.55f,
        SkillLevel.Easy => 0.4f,
        _ => 0.5f,
    };

    public static Vec3 Place(Vec3 believed, Vec3 real, float sinceNews, SkillLevel? level)
    {
        if (sinceNews > KnowsFor || believed.DistanceTo(real) > Farthest)
        {
            return believed;
        }

        float share = Share(level);
        return new(believed.X + ((real.X - believed.X) * share), believed.Y + ((real.Y - believed.Y) * share), believed.Z + ((real.Z - believed.Z) * share));
    }

    public static KnowledgeRecord Sharpen(KnowledgeRecord known, SkillLevel? level) =>
        known with { Believed = Place(known.Believed, known.Real, known.SinceGroup, level) };

    /// <summary>Whether a bot that the game controls must turn to an enemy it does not see.</summary>
    /// <param name="off">Degrees between its look and the place.</param>
    public static bool MustTurn(float off, float distance, float sinceNews) => off > LooksAway && distance <= TurnsWithin && sinceNews <= TurnsFor;
}
