namespace Outrider.Core;

/// <summary>
/// The game sends every bot within 40 m of the armoured car on Streets and Woods into cover, and keeps it there until the car
/// is gone. The car stops for minutes in the middle of the map, so bots on their way stood still all that time.
/// </summary>
public static class VehicleRules
{
    /// <summary>From the middle of the car, which is about 8 m long.</summary>
    private const float InItsWay = 12;
    private const float Standing = 0.5f;

    /// <param name="speed">Of the car, metres per second.</param>
    public static bool ShouldFear(float distance, float speed) => distance < InItsWay && speed > Standing;
}
