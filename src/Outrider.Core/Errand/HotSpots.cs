using System.Text.Json;

namespace Outrider.Core;

/// <summary>A place that the user wants bots to visit.</summary>
/// <param name="Weight">How much it attracts, times. 0 turns it off.</param>
public sealed record HotSpot(string Name, float X, float Y, float Z, float Weight = 1);

/// <summary>The user's own hot zones, per map. Kept in a file that can be edited by hand.</summary>
public sealed class HotSpotFile
{
    private const float HighestWeight = 10;
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase, PropertyNameCaseInsensitive = true,
        AllowTrailingCommas = true, ReadCommentHandling = JsonCommentHandling.Skip,
    };

    public SortedDictionary<string, List<HotSpot>> Maps { get; init; } = new(StringComparer.OrdinalIgnoreCase);

    /// <exception cref="JsonException">The text is not valid.</exception>
    public static HotSpotFile Parse(string text)
    {
        var file = new HotSpotFile();
        foreach ((string map, List<HotSpot>? spots) in JsonSerializer.Deserialize<Dictionary<string, List<HotSpot>?>>(text, Options) ?? [])
        {
            file.Maps[map] = spots ?? [];
        }

        return file;
    }

    public IReadOnlyList<HotSpot> For(string map) => Maps.TryGetValue(map, out List<HotSpot>? spots)
        ? spots.Where(spot => spot is { Weight: > 0 }).Select(spot => spot with { Name = spot.Name ?? "hot zone", Weight = Math.Min(spot.Weight, HighestWeight) }).ToArray()
        : [];

    public HotSpot Add(string map, Vec3 place)
    {
        if (!Maps.TryGetValue(map, out List<HotSpot>? spots))
        {
            Maps.Add(map, spots = []);
        }

        var spot = new HotSpot($"hot zone {spots.Count + 1}", MathF.Round(place.X, 1), MathF.Round(place.Y, 1), MathF.Round(place.Z, 1));
        spots.Add(spot);
        return spot;
    }

    public string Write() => JsonSerializer.Serialize(Maps, Options);
}
