namespace Outrider.Core;

/// <summary>Whose hot zones count.</summary>
public enum HotZoneChoice
{
    BuiltInAndMine,
    BuiltIn,
    Mine,
    Off,
}

/// <summary>How much hot zones attract compared with other places.</summary>
public enum HotZonePull
{
    Low,
    Normal,
    High,
}

/// <summary>Joins the hot zones that come with Outrider with those of the user's file.</summary>
public static class HotZones
{
    private const float SamePlace = 15;
    private const float HighestPull = 10;
    private const float Radius = 20;

    /// <summary>Less than a floor.</summary>
    private const float Height = 4;

    /// <summary>Marked by hand on the map itself. The names say what lies there; only the places and their order count.</summary>
    private static readonly Dictionary<string, HotSpot[]> BuiltIn = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Interchange"] =
        [
            new("mall centre", -3.6f, 27.2f, -43.8f, 1, 1),
            new("Goshan side", -105, 27.1f, -63.7f, 1, 2),
            new("behind IDEA", -2.5f, 27.1f, -300.2f, 1, 3),
            new("towards OLI, lower floor", 68.9f, 27.1f, 43.4f, 1, 4),
            new("towards OLI, upper floor", 92.6f, 36.6f, 61, 1, 5),
            new("OLI", 1.5f, 27.2f, 121.4f, 1, 6),
            new("power station", -203, 21.4f, -353, 1, 7),
        ],
    };

    /// <returns>Places that attract; their weight already contains the priority and the setting.</returns>
    /// <param name="mine">All entries of the user for this map. One at a built-in place replaces it, also to turn it off with weight 0.</param>
    public static IReadOnlyList<HotSpot> For(string map, IReadOnlyList<HotSpot> mine, HotZoneChoice choice, HotZonePull pull)
    {
        HotSpot[] own = choice is HotZoneChoice.BuiltInAndMine or HotZoneChoice.Mine ? mine.ToArray() : [];
        HotSpot[] known = choice is HotZoneChoice.BuiltInAndMine or HotZoneChoice.BuiltIn && BuiltIn.TryGetValue(map, out HotSpot[]? list) ? list : [];
        return own.Concat(known.Where(spot => !own.Any(other => Place(other).DistanceTo(Place(spot)) <= SamePlace)))
            .Where(spot => spot.Weight > 0)
            .Select(spot => spot with { Weight = Pull(spot, pull) })
            .ToArray();
    }

    /// <summary>Whether somebody is at the zone, on the same floor.</summary>
    public static bool IsAt(Vec3 body, Vec3 zone) =>
        Math.Abs(body.Y - zone.Y) <= Height && new Vec3(body.X, zone.Y, body.Z).DistanceTo(zone) <= Radius;

    /// <summary>Priority 1 attracts twice as much as a place without priority, 6 the same, 7 a little less.</summary>
    public static float Pull(HotSpot spot, HotZonePull pull) =>
        Math.Clamp(spot.Weight * (spot.Priority > 0 ? Math.Max(0.5f, 2 - (0.2f * (spot.Priority - 1))) : 1) * Factor(pull), 0, HighestPull);

    private static float Factor(HotZonePull pull) => pull switch
    {
        HotZonePull.Low => 0.5f,
        HotZonePull.High => 2,
        _ => 1,
    };

    private static Vec3 Place(HotSpot spot) => new(spot.X, spot.Y, spot.Z);
}
