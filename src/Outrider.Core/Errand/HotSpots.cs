using System.Text.Json;

namespace Outrider.Core;

/// <summary>A place that the user wants bots to visit.</summary>
/// <param name="Weight">How much it attracts, times. 0 turns it off.</param>
/// <param name="Priority">1 attracts most, higher numbers less; 0 when only the weight counts.</param>
public sealed record HotSpot(string Name, float X, float Y, float Z, float Weight = 1, int Priority = 0);

/// <summary>The user's own hot zones, per map. Kept in a file that can be edited by hand.</summary>
public sealed class HotSpotFile
{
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

    /// <returns>All entries, also those turned off with weight 0.</returns>
    public IReadOnlyList<HotSpot> For(string map) => Maps.TryGetValue(map, out List<HotSpot>? spots)
        ? spots.Where(spot => spot is not null).Select(spot => spot with { Name = spot.Name ?? "hot zone" }).ToArray()
        : [];

    /// <summary>The first place marked on a map is the most important one, the next ones follow in order.</summary>
    public HotSpot Add(string map, Vec3 place)
    {
        if (!Maps.TryGetValue(map, out List<HotSpot>? spots))
        {
            Maps.Add(map, spots = []);
        }

        int next = spots.Select(old => old?.Priority ?? 0).Append(spots.Count).Max() + 1;
        var spot = new HotSpot($"hot zone {next}", MathF.Round(place.X, 1), MathF.Round(place.Y, 1), MathF.Round(place.Z, 1), 1, next);
        spots.Add(spot);
        return spot;
    }

    public string Write() => JsonSerializer.Serialize(Maps, Options);
}
