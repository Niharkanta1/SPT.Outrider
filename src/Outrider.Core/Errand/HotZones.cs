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
    private const float SameMark = 1;
    private const float HighestPull = 10;
    private const float Radius = 20;

    /// <summary>Less than a floor.</summary>
    private const float Height = 4;

    private static readonly HotSpot[] Factory =
    [
        new("office", 17.2f, 8.1f, 39.9f, 1, 1),
        new("medical tent", -17.8f, 0.1f, -25.1f, 1, 2),
        new("rooms", 35.5f, 3.6f, -27, 1, 3),
    ];

    private static readonly HotSpot[] GroundZero =
    [
        new("TerraGroup", -20, 24.2f, 36, 1, 1),
        new("Capital Insight", 121, 23.4f, 283, 1, 1),
        new("Empire", 38.6f, 23.4f, 151.1f, 1, 2),
        new("Nakatani", 7, 22.8f, 327.2f, 1, 2),
        new("crossing between Empire and Fusion", 71.6f, 22.8f, 121.9f, 1, 2),
        new("park at TerraGroup", 18.5f, 24.2f, 64.5f, 1, 3),
        new("square before Capital Insight", 54.7f, 23.4f, 239.2f, 1, 3),
    ];

    /// <summary>
    /// Marked by hand on the map itself, or placed from its scan where bots have walked. The names say what lies there; only the places
    /// and their order count. Places of the same rank have the same number.
    /// </summary>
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
        ["bigmap"] =
        [
            new("three-storey dorms", 177, 5.8f, 159.2f, 1, 1),
            new("stronghold", 196.3f, 1.8f, -110.2f, 1, 2),
            new("new gas station", 410.6f, 1.2f, 30.3f, 1, 3),
            new("two-storey dorms", 230.6f, -0.1f, 144.5f, 1, 4),
            new("Big Red", -211.5f, 1.1f, -118.6f, 1, 5),
            new("old gas station", 325.5f, 1.1f, -173.2f, 1, 6),
            new("military checkpoint", 388.3f, 1.1f, -66.9f, 1, 7),
        ],
        ["Woods"] =
        [
            new("sawmill", 23.4f, -2.7f, -57.1f, 1, 1),
            new("military camp", -194.9f, -1.8f, 205.7f, 1, 2),
            new("USEC camp", 291.7f, 23, -504.7f, 1, 3),
            new("scav town", 279.6f, 23, -440.3f, 1, 4),
            new("checkpoint", 240.6f, -1.8f, -70.8f, 1, 5),
            new("outskirts", 396.7f, -12.8f, 230.4f, 1, 6),
        ],
        ["TarkovStreets"] =
        [
            new("LexOs", 74.2f, 2.6f, 280.1f, 1, 1),
            new("Concordia", 154.6f, 3.5f, 357.7f, 1, 2),
            new("Pinewood hotel", -121.1f, 0.8f, 53.5f, 1, 3),
            new("Klimov mall", -144.1f, 0.7f, -32.3f, 1, 4),
            new("post office", 41.2f, 1.2f, 117.3f, 1, 5),
            new("abandoned factory", -89.1f, 3.4f, 276.8f, 1, 6),
        ],
        ["Shoreline"] =
        [
            new("resort, west wing", -168.6f, -0.8f, -82.5f, 1, 1),
            new("resort, east wing", -310.2f, 2.1f, -82.6f, 1, 2),
            new("power station", -226.2f, -41, 180.7f, 1, 3),
            new("pier", -294.6f, -61.5f, 482.5f, 1, 4),
            new("weather station", -491.9f, -25.8f, 253.6f, 1, 5),
            new("villa", 143.1f, -48.4f, 91, 1, 6),
            new("scav farm", -639.6f, -26.8f, -209.3f, 1, 7),
        ],
        ["RezervBase"] =
        [
            new("command bunker", -100, -14.6f, 40, 1, 1),
            new("Black Knight", 12.5f, -6.8f, -13.3f, 1, 2),
            new("White Knight", 71.7f, -7, -20.7f, 1, 2),
            new("Black Bishop", -118, -5.4f, -23, 1, 2),
            new("White Bishop", -70, -6.9f, -31, 1, 2),
            new("Black Pawn", -164, -6.2f, 55, 1, 2),
            new("White Pawn", -101, -6.2f, 92, 1, 2),
            new("train yard", 151, -5, -143, 1, 3),
            new("radar dome", -18, 18.9f, 170, 1, 3),
        ],
        ["Lighthouse"] =
        [
            new("water treatment, building 1", 41.2f, 4.9f, -627.4f, 1, 1),
            new("water treatment, building 2", -99.9f, 5, -742.2f, 1, 1),
            new("water treatment, building 3", -190.8f, 5, -661.8f, 1, 1),
            new("chalet", -129.8f, 39.9f, 94, 1, 2),
            new("USEC cottages", -94.8f, 17.6f, -66.2f, 1, 2),
            new("long road, middle", 9, 6, 20, 1, 3),
            new("long road, towards Shoreline", -2.9f, 6, 292, 1, 3),
        ],
        ["laboratory"] =
        [
            new("main working area under the manager's office", -168.3f, 0.1f, -349.1f, 1, 1),
            new("security, upper level", -243.7f, 4.1f, -322.9f, 1, 1),
            new("laboratory, upper level", -120.1f, 4.1f, -360.4f, 1, 1),
            new("recreation", -214.7f, 0.1f, -346, 1, 2),
            new("testing", -134, 0.1f, -346, 1, 2),
            new("technical level", -165, -4, -322, 1, 2),
        ],
        ["Labyrinth"] =
        [
            new("assembly room", -6.5f, 0.1f, 30.2f, 1, 1),
            new("central hall", -1.8f, 0.1f, 38.5f, 1, 1),
            new("hall with the tractor", -4.7f, 0.1f, 18.2f, 1, 2),
            new("shrine, north", -25.1f, 0.1f, 19.4f, 1, 2),
            new("shrine, south", 16.3f, 0.1f, 17.6f, 1, 2),
            new("before the observation room", 9.1f, 0.1f, 9.2f, 1, 3),
        ],
        ["Sandbox"] = GroundZero,
        ["Sandbox_high"] = GroundZero,
        ["factory4_day"] = Factory,
        ["factory4_night"] = Factory,
    };

    /// <returns>Places that attract; their weight already contains the priority and the setting.</returns>
    /// <param name="mine">All entries of the user for this map. One at a built-in place replaces it, also to turn it off with weight 0.</param>
    public static IReadOnlyList<HotSpot> For(string map, IReadOnlyList<HotSpot> mine, HotZoneChoice choice, HotZonePull pull)
    {
        HotSpot[] all = BuiltIn.GetValueOrDefault(map) ?? [];
        HotSpot[] known = choice is HotZoneChoice.BuiltInAndMine or HotZoneChoice.BuiltIn ? all : [];
        List<HotSpot> own = [];
        foreach (HotSpot spot in choice is HotZoneChoice.BuiltInAndMine or HotZoneChoice.Mine ? mine : [])
        {
            // The same place marked twice by accident counts once.
            if (!own.Any(other => other.Weight > 0 && Place(other).DistanceTo(Place(spot)) < SameMark))
            {
                own.Add(Named(spot, all));
            }
        }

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

    /// <summary>A mark made in the game has only a number. At a known place it gets the name of that place.</summary>
    private static HotSpot Named(HotSpot mark, HotSpot[] known) =>
        mark.Name.StartsWith("hot zone ", StringComparison.Ordinal) && known.FirstOrDefault(spot => Place(spot).DistanceTo(Place(mark)) <= SamePlace) is { } place ? mark with { Name = place.Name } : mark;

    private static Vec3 Place(HotSpot spot) => new(spot.X, spot.Y, spot.Z);
}
