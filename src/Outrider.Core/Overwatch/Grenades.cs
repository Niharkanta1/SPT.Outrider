namespace Outrider.Core;

public enum GrenadeUse
{
    None,

    /// <summary>On an enemy behind cover, to drive it out.</summary>
    Flush,

    /// <summary>Between itself and the enemy, to get away behind it.</summary>
    Escape,
}

/// <param name="Distance">Metres to where the enemy should be.</param>
/// <param name="SinceNews">Seconds since anybody of the group saw or heard it.</param>
/// <param name="Hidden">Something solid stands between the two, so the bot can take its hands off the weapon.</param>
/// <param name="Health">0 to 1.</param>
/// <param name="Weak">It has to reload or to treat a wound.</param>
/// <param name="Aggression">0 to 100.</param>
public readonly record struct GrenadeChance(float Distance, float SinceNews, bool Hidden, float Health, bool Weak, float Aggression);

/// <summary>When a bot throws a grenade, and where to. The throw itself is the game's own.</summary>
public static class GrenadeRules
{
    /// <summary>Metres. A grenade closer than this hurts the bot itself.</summary>
    public const float Nearest = 9;
    public const float Farthest = 35;
    private const float FlushFrom = 12;
    private const float EscapeWithin = 25;
    private const float FreshFor = 10;
    private const float Healthy = 0.5f;

    /// <summary>No friend may be this close to where it lands.</summary>
    public const float FriendsAway = 11;

    /// <summary>Seconds until the same bot throws again, and until another one of its group does.</summary>
    public const float Pause = 30;
    public const float GroupPause = 12;

    /// <summary>Seconds until it thinks about a grenade again after it decided against one or found no way to throw.</summary>
    public const float PauseAfterNo = 5;

    /// <summary>Seconds. Drawing and throwing takes two to three.</summary>
    public const float LongestThrow = 6;

    /// <summary>A bot that escapes runs this far.</summary>
    public const float RunsAway = 14;
    public const float LongestRun = 6;

    /// <summary>After a throw at an enemy it waits this long with its gun on the place, for whoever runs out.</summary>
    public const float WaitsAfter = 4;

    /// <param name="dice">0 to 1.</param>
    public static GrenadeUse Choose(in GrenadeChance chance, float dice)
    {
        if (!chance.Hidden || chance.SinceNews > FreshFor || chance.Distance is < Nearest or > Farthest)
        {
            return GrenadeUse.None;
        }

        if (chance.Distance <= EscapeWithin && (chance.Health < Healthy || chance.Weak))
        {
            return dice < 0.6f ? GrenadeUse.Escape : GrenadeUse.None;
        }

        return chance.Distance >= FlushFrom && dice < 0.15f + (chance.Aggression / 250) ? GrenadeUse.Flush : GrenadeUse.None;
    }

    /// <summary>On the enemy, or on its way to the bot but never so close that it hurts the bot.</summary>
    public static Vec3 Target(GrenadeUse use, Vec3 bot, Vec3 enemy)
    {
        float distance = bot.DistanceTo(enemy);
        if (use != GrenadeUse.Escape || distance <= Nearest)
        {
            return enemy;
        }

        float share = Math.Max(Nearest, distance * 0.6f) / distance;
        return new(bot.X + ((enemy.X - bot.X) * share), bot.Y + ((enemy.Y - bot.Y) * share), bot.Z + ((enemy.Z - bot.Z) * share));
    }
}
