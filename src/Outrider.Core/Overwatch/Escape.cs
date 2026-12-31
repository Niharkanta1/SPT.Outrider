namespace Outrider.Core;

/// <summary>The way to a hiding place counts as much as the place: most bots that died on a retreat were hit right after setting off.</summary>
public static class RouteRules
{
    /// <summary>Metres between two looks along the way.</summary>
    public const float Step = 2;
    public const int MostSteps = 8;

    /// <summary>One step more in view is worth less than a place that hides better.</summary>
    private const float PerQuality = 4;
    private const float Short = 3;
    private const float Longest = 14;
    private const float DangerousWithin = 45;

    /// <param name="quality">0 to 3, how well the place hides.</param>
    /// <param name="inView">Metres of the way that the enemy can see.</param>
    public static float Worth(int quality, float inView) => (quality * PerQuality) - inView;

    /// <summary>Nothing better is worth looking for.</summary>
    public static bool IsGoodEnough(int quality, float inView) => quality >= 3 && inView <= Short;

    /// <summary>Running this far in front of a near enemy is worse than fighting.</summary>
    public static bool IsDeadly(float inView, float enemy) => inView > Longest && enemy < DangerousWithin;
}

/// <summary>Without a known hiding place, a bot looks for anything near that breaks the line of sight.</summary>
public static class BreakAwayRules
{
    private const int Directions = 8;
    private static readonly float[] Distances = [3.5f, 8];

    public static IEnumerable<Vec3> Places(Vec3 bot, Vec3 enemy, float tooClose)
    {
        // Away from the enemy first, then more and more to the sides.
        float away = MathF.Atan2(bot.Z - enemy.Z, bot.X - enemy.X);
        foreach (float distance in Distances)
        {
            for (int i = 0; i < Directions; i++)
            {
                float angle = away + ((i + 1) / 2 * (i % 2 == 0 ? 1 : -1) * (MathF.Tau / Directions));
                var place = new Vec3(bot.X + (MathF.Cos(angle) * distance), bot.Y, bot.Z + (MathF.Sin(angle) * distance));
                if (place.DistanceTo(enemy) >= tooClose)
                {
                    yield return place;
                }
            }
        }
    }

    /// <summary>Lower is better.</summary>
    public static float Score(float way, float inView) => inView + (way * 0.3f);
}

/// <summary>Reloading before the magazine is empty, and not in front of the enemy.</summary>
public static class ReloadRules
{
    /// <summary>Of a magazine. Below this a bot in the open goes behind cover.</summary>
    public const float Low = 0.3f;

    /// <summary>Below this a bot reloads while nobody sees it.</summary>
    public const float WhenQuiet = 0.5f;
    public const float Pause = 20;
    private const float QuietFor = 2;
    private const float Nearest = 12;

    public static bool Hides(float magazine, bool inDanger, bool inCover, float distance, bool canReload) =>
        magazine < Low && inDanger && !inCover && distance >= Nearest && canReload;

    public static bool InLull(float magazine, float sinceShot, float sinceHit) => magazine < WhenQuiet && sinceShot >= QuietFor && sinceHit >= QuietFor;
}

/// <summary>Shots at the place where the enemy hides, so that a friend can move.</summary>
public static class SuppressRules
{
    public const float LeastMagazine = 0.5f;
    public const float StopsAt = 0.3f;
    public const float BurstTime = 0.7f;
    public const float BurstPause = 0.6f;
    public const float Lasts = 5;
    public const float Pause = 15;

    /// <summary>The wall in front of the enemy may be this many metres before it; farther off, the shots would show nothing.</summary>
    public const float WallWithin = 4;

    /// <summary>Friends this far apart still help each other.</summary>
    public const float FriendWithin = 80;
    private const float Nearest = 12;
    private const float Farthest = 90;
    private const float FreshFor = 12;

    /// <summary>What a friend does while it needs the enemy to keep its head down.</summary>
    private static readonly string[] Moves = ["go round the side", "push", "search for lost target", "retreat", "change position and heal", "behind cover to reload", "out of sight"];

    public static bool NeedsHelp(string? reason) => reason is not null && Moves.Contains(reason);

    public static bool Suits(float distance, float sinceNews, float magazine) =>
        distance is >= Nearest and <= Farthest && sinceNews <= FreshFor && magazine >= LeastMagazine;
}
