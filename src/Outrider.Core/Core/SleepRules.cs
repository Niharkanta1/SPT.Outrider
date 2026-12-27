namespace Outrider.Core;

/// <summary>
/// Which scavs may stop completely, because nobody can meet them soon. Every living bot costs about 0.2 ms per frame,
/// also one at the other end of the map.
/// </summary>
public static class SleepRules
{
    public const float SleepBeyond = 360;
    public const float WakeWithin = 300;
    private const float TravellerBeyond = 180;
    private const float TravellerWithin = 130;

    /// <param name="toPlayer">Metres to the nearest human.</param>
    /// <param name="toTraveller">Metres to the nearest bot that crosses the map, such as a PMC.</param>
    /// <returns>Whether the bot should sleep now. The two limits lie apart, so that it does not change all the time.</returns>
    public static bool ShouldSleep(bool asleep, float toPlayer, float toTraveller) => asleep
        ? toPlayer > WakeWithin && toTraveller > TravellerWithin
        : toPlayer > SleepBeyond && toTraveller > TravellerBeyond;
}
