using Outrider.Core.Recording;

namespace Outrider.Core;

/// <summary>
/// A lost enemy is just round the corner. Trained bots then stop running: they wait with the gun on the place where it must appear,
/// or walk there with the gun up, and shoot a moment before they could see it.
/// </summary>
public static class AngleRules
{
    private const float Nearest = 3;
    private const float Farthest = 28;
    private const float SameFloor = 3;
    private const float FreshFor = 15;

    /// <summary>Seconds until the bot gets back to the game's own ways.</summary>
    public const float Longest = 14;
    public const float HoldsFor = 5;
    public const float Pause = 4;

    /// <summary>Seconds until it looks again when there was no way and no place to aim at.</summary>
    public const float PauseWithoutWay = 2;

    /// <summary>Metres. A longer way round is no corner.</summary>
    public const float LongestWay = 45;

    /// <summary>Seconds of one burst, and the pause to the next one.</summary>
    public const float BurstTime = 0.6f;
    public const float BurstPause = 1.5f;
    private const int MostBursts = 3;

    /// <summary>It shoots at a guess only while the last news are this young, in seconds.</summary>
    private const float SureFor = 14;
    private const float CloseToCorner = 3;
    private const float Lead = 0.5f;
    private const float LongestLead = 2;

    /// <summary>Sine of the angle between the walk and the enemy. Straight ahead there is no side to lean to.</summary>
    private const float LeansFrom = 0.15f;

    /// <summary>Share of the magazine that must be left for shots at a guess.</summary>
    public const float LeastMagazine = 0.3f;

    /// <summary>The game's actions without shooting. "runToCover" is not among them: a bot on its way to cover goes on.</summary>
    private static readonly string[] Open = ["goToEnemy", "runToEnemy", "attackMoving", "holdPosition", "search", "goToPoint"];

    /// <summary>Bosses, their guards and other elites, and PMCs from the level "hard" on.</summary>
    public static bool Masters(BotGroup group, SkillLevel? level) =>
        level == SkillLevel.Deadly || (group == BotGroup.Pmc && level is SkillLevel.Hard or SkillLevel.VeryHard);

    /// <param name="known">With the steps it heard, see <see cref="PursuitRules.Merge"/>.</param>
    public static bool Suits(KnowledgeRecord known, Vec3 position, string? decision) =>
        known.Sight == "NotVisible" && known.SinceGroup <= FreshFor
        && position.DistanceTo(known.Believed) is >= Nearest and <= Farthest && Math.Abs(position.Y - known.Believed.Y) <= SameFloor
        && decision is not null && Open.Any(word => decision.StartsWith(word, StringComparison.Ordinal));

    /// <summary>Lets the enemy come instead of walking into its line of fire. Likely when it is heard moving, or the bot is careful.</summary>
    /// <param name="aggression">0 to 100.</param>
    /// <param name="dice">0 to 1.</param>
    public static bool Holds(bool hearsIt, float aggression, float dice) => dice < (hearsIt ? 0.75f : 0.45f) - (aggression / 400);

    /// <summary>Whether it shoots now although it sees nobody.</summary>
    /// <param name="opens">The view to the place is open, or will be with the next step.</param>
    /// <param name="toCorner">While it holds: metres from the enemy's supposed place to where it must appear; null on the way.</param>
    public static bool FiresAhead(bool opens, float sinceNews, float? toCorner, int bursts) =>
        opens && bursts < MostBursts && sinceNews <= (toCorner is null ? SureFor : PursuitRules.HearsNow) && toCorner is null or <= CloseToCorner;

    /// <summary>
    /// Which way to lean while walking round a corner: to the side on which the view opens, so that the gun comes round before the body.
    /// A lean goes by where the bot looks, not by where it walks. It looks at the enemy, so an enemy to the right of its way is reached
    /// round an edge on the left of its gun.
    /// </summary>
    /// <param name="walk">Direction of the walk.</param>
    /// <param name="toEnemy">From the bot to the place where the enemy should be.</param>
    /// <param name="blocked">A wall still hides that place.</param>
    /// <param name="left">Leaning to the left would show it.</param>
    /// <param name="right">Leaning to the right would show it.</param>
    /// <returns>-1 left, 1 right, 0 upright.</returns>
    public static int Lean(Vec3 walk, Vec3 toEnemy, bool blocked, bool left = false, bool right = false)
    {
        if (blocked && left != right)
        {
            return left ? -1 : 1;
        }

        float size = MathF.Sqrt(((walk.X * walk.X) + (walk.Z * walk.Z)) * ((toEnemy.X * toEnemy.X) + (toEnemy.Z * toEnemy.Z)));
        if (!blocked || size < 0.0001f)
        {
            return 0;
        }

        float side = ((walk.X * toEnemy.Z) - (walk.Z * toEnemy.X)) / size;
        return side > LeansFrom ? 1 : side < -LeansFrom ? -1 : 0;
    }

    /// <summary>Where somebody who walks on will be when the bullet arrives.</summary>
    /// <param name="walk">Metres per second.</param>
    public static Vec3 Predict(Vec3 place, Vec3 walk)
    {
        float speed = default(Vec3).DistanceTo(walk);
        float time = speed * Lead > LongestLead ? LongestLead / speed : Lead;
        return new(place.X + (walk.X * time), place.Y, place.Z + (walk.Z * time));
    }
}

/// <summary>Who aims for the head, and how often. The game's bots choose a part of the body by chance, mostly the chest.</summary>
public static class HeadRules
{
    /// <summary>Beyond this the body is the better target, in metres.</summary>
    public const float Farthest = 70;

    /// <summary>Seconds that a choice holds.</summary>
    public const float ChoiceTime = 4;

    /// <summary>Metres from the middle of the head that still count as the head.</summary>
    public const float HeadSize = 0.25f;

    /// <param name="percent">For bosses and other elites.</param>
    /// <returns>0 to 1.</returns>
    public static float Chance(BotGroup group, SkillLevel? level, int percent) => percent / 100f * (level switch
    {
        SkillLevel.Deadly => 1,
        SkillLevel.VeryHard when group == BotGroup.Pmc => 0.8f,
        SkillLevel.Hard when group == BotGroup.Pmc => 0.5f,
        _ => 0,
    });
}
