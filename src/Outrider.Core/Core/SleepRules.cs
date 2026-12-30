namespace Outrider.Core;

/// <summary>
/// Which scavs may stop completely, because nobody can meet them soon. A calm distant scav costs about 0.09 ms per frame
/// (measured with 20 of them on Customs); switching one on again takes 1.5 ms.
/// </summary>
public static class SleepRules
{
    public const float SleepBeyond = 250;
    public const float WakeWithin = 200;
    private const float TravellerBeyond = 140;
    private const float TravellerWithin = 100;

    /// <summary>Somebody who was aimed at stays awake this long, so that a second look finds the same bot.</summary>
    public const float AwakeAfterAim = 30;
    private const float FarthestAim = 700;
    private const float AimCosine = 0.97f;

    /// <summary>
    /// The camera of somebody who watches after the own death hangs on a bot and may jump to any other one. On a switched-off body
    /// the camera is off as well. Without players nobody would wake the sleepers, and other bots shoot at them without effect.
    /// </summary>
    /// <param name="players">Living humans.</param>
    /// <param name="watching">The person at this computer looks at the raid from somewhere else than the own body.</param>
    public static bool MaySleep(int players, bool watching) => players > 0 && !watching;

    /// <param name="toPlayer">Metres to the nearest human.</param>
    /// <param name="toTraveller">Metres to the nearest bot that crosses the map, such as a PMC.</param>
    /// <returns>Whether the bot should sleep now. The two limits lie apart, so that it does not change all the time.</returns>
    public static bool ShouldSleep(bool asleep, float toPlayer, float toTraveller) => asleep
        ? toPlayer > WakeWithin && toTraveller > TravellerWithin
        : toPlayer > SleepBeyond && toTraveller > TravellerBeyond;

    /// <summary>A player who aims, perhaps through a scope, must not see an empty place where a scav should stand.</summary>
    /// <param name="direction">Where the player looks; any length.</param>
    /// <returns>Whether the bot lies within about 14 degrees of the aim. Walls do not count.</returns>
    public static bool IsAimedAt(Vec3 player, Vec3 direction, Vec3 bot)
    {
        (float x, float y, float z) = (bot.X - player.X, bot.Y - player.Y, bot.Z - player.Z);
        float distance = MathF.Sqrt((x * x) + (y * y) + (z * z));
        float length = MathF.Sqrt((direction.X * direction.X) + (direction.Y * direction.Y) + (direction.Z * direction.Z));
        return distance <= FarthestAim && length > 0
            && ((x * direction.X) + (y * direction.Y) + (z * direction.Z)) >= AimCosine * distance * length;
    }
}
