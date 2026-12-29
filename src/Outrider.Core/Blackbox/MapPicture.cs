namespace Outrider.Core;

/// <summary>One picture of a map from above.</summary>
/// <param name="Floor">Height of the floor it shows, or null for the picture from outside.</param>
/// <param name="Walls">File with what stands on this floor; see <see cref="MapWalls"/>.</param>
/// <param name="Area">What it shows, if that is not the same as for the whole <see cref="MapPicture"/>.</param>
/// <param name="Heights">File with the heights of what the picture shows; see <see cref="MapHeights"/>.</param>
public sealed record MapImage(string File, float? Floor, string? Heights = null, MapArea? Area = null, string? Walls = null);

/// <summary>A part of the game world, in metres.</summary>
public sealed record MapArea(float MinX, float MinZ, float Width, float Height);

/// <summary>Where the pictures of a map belong in the game world. Up in a picture is +Z, right is +X.</summary>
/// <param name="Shaded">The pictures of floors already show darkly what lies below and outside.</param>
/// <param name="Water">File with the heights of water surfaces, in the form of <see cref="MapHeights"/>.</param>
/// <param name="Straight">The ground lies where it belongs. In older pictures it is up to 7 m out of place.</param>
/// <param name="Stacks">Where buildings have several floors: number of the cell along X and Z, then the heights of the floors there, lowest first.</param>
/// <param name="StackCell">Side of those cells in metres.</param>
/// <param name="HeightsFrom">Metres that the lowest number in the height files stands for.</param>
public sealed record MapPicture(string Map, float MinX, float MinZ, float Width, float Height, IReadOnlyList<MapImage> Images, bool Shaded = false,
    float HeightsFrom = 0, float HeightStep = 0, int HeightsWide = 0, int HeightsHigh = 0, float HeightCell = 0,
    int WallsWide = 0, int WallsHigh = 0, float WallCell = 0, string? Water = null, bool Straight = false,
    IReadOnlyList<float[]>? Stacks = null, float StackCell = 0)
{
    public const string FileName = "map.json";

    /// <summary>Floors closer than this are the same one.</summary>
    private const float SameFloor = 0.9f;

    /// <summary>These pictures, and from the others only those that these lack.</summary>
    public MapPicture Before(MapPicture others)
    {
        var area = new MapArea(others.MinX, others.MinZ, others.Width, others.Height);
        return this with
        {
            Images = [.. Images, .. others.Images.Where(other => !Images.Any(own => IsSame(own.Floor, other.Floor))).Select(other => other with { Area = other.Area ?? area })],
            Shaded = Shaded || others.Shaded,
            Stacks = Stacks ?? others.Stacks,
            StackCell = Stacks is null ? others.StackCell : StackCell,
        };
    }

    private static bool IsSame(float? one, float? other) => one is { } a && other is { } b ? Math.Abs(a - b) < SameFloor : one is null && other is null;

    /// <summary>Variants of one place share their pictures.</summary>
    public static string Folder(string map)
    {
        foreach (string ending in new[] { "_high", "_start", "_day", "_night" })
        {
            if (map.EndsWith(ending, StringComparison.OrdinalIgnoreCase))
            {
                map = map[..^ending.Length];
                break;
            }
        }

        return string.Concat(map.ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '_'));
    }
}

/// <summary>How a map is cut into square tiles that together make one picture.</summary>
public readonly record struct MapFrame(float MinX, float MinZ, float TileMetres, int Columns, int Rows, int TilePixels)
{
    public int Tiles => Columns * Rows;

    public float Width => Columns * TileMetres;

    public float Height => Rows * TileMetres;

    public (float X, float Z) Middle(int tile) => (MinX + (tile % Columns + 0.5f) * TileMetres, MinZ + (tile / Columns + 0.5f) * TileMetres);

    /// <summary>The longer side gets all tiles, so the picture is as sharp as its size allows.</summary>
    public static MapFrame Around(float minX, float minZ, float maxX, float maxZ, float margin, int tilePixels, int mostTiles)
    {
        float width = Math.Max(maxX - minX + 2 * margin, 1);
        float height = Math.Max(maxZ - minZ + 2 * margin, 1);
        float tile = Math.Max(width, height) / mostTiles;
        int columns = Math.Clamp((int)MathF.Ceiling(width / tile - 0.001f), 1, mostTiles);
        int rows = Math.Clamp((int)MathF.Ceiling(height / tile - 0.001f), 1, mostTiles);
        return new MapFrame((minX + maxX - columns * tile) / 2, (minZ + maxZ - rows * tile) / 2, tile, columns, rows, tilePixels);
    }
}

/// <summary>
/// Finds the floors of buildings: heights where bots can stand above other places where bots can stand.
/// Each building has its own, so they are kept for each part of the map, and the pictures are taken at the heights that fit most of them.
/// </summary>
public sealed class FloorFinder
{
    public const float Cell = 6;
    private const float LeastGap = 2.3f;

    /// <summary>Two places this close to each other from above, with a floor between them, are in a building and not on a slope.</summary>
    private const float Beside = 3;
    private const float Level = 0.6f;

    /// <summary>One picture serves all floors within a range of this height.</summary>
    private const float Served = 1;
    private const float LeastBetweenPictures = 1.05f;
    private const int LeastPlaces = 12;

    /// <summary>What lies in the cell itself says more than what lies next to it.</summary>
    private const int OwnWeight = 3;
    private readonly Dictionary<(int X, int Z), List<Vec3>> _cells = [];
    private Dictionary<(int X, int Z), float[]>? _stacks;

    /// <summary>Adds a place where bots can stand.</summary>
    public void Add(Vec3 place)
    {
        _stacks = null;
        if (!_cells.TryGetValue(CellOf(place), out List<Vec3>? places))
        {
            _cells[CellOf(place)] = places = [];
        }

        places.Add(place);
    }

    /// <returns>For <see cref="MapPicture.Stacks"/>.</returns>
    public IReadOnlyList<float[]> Stacks() =>
        [.. Found().OrderBy(entry => entry.Key).Select(entry => (float[])[entry.Key.X, entry.Key.Z, .. entry.Value.Select(floor => MathF.Round(floor, 1))])];

    /// <param name="wanted">Somebody stands there. That floor is taken in any case, if it is in a building.</param>
    /// <returns>Heights for the pictures, lowest first.</returns>
    public IReadOnlyList<float> Find(int most, Vec3? wanted = null)
    {
        List<float> heights = [.. Found().Values.SelectMany(floors => floors).Order()];
        var found = new List<float>();
        if (wanted is { } here && Found().ContainsKey(CellOf(here)))
        {
            Take(here.Y);
        }

        while (found.Count < most && Densest(heights, Served) is { Count: >= LeastPlaces } best)
        {
            Take(best.Middle);
        }

        found.Sort();
        return found;

        void Take(float floor)
        {
            found.Add(floor);
            heights.RemoveAll(height => MathF.Abs(height - floor) < LeastBetweenPictures);
        }
    }

    private Dictionary<(int X, int Z), float[]> Found()
    {
        if (_stacks is not null)
        {
            return _stacks;
        }

        HashSet<(int X, int Z)> buildings = [.. _cells.Where(entry => IsStacked(entry.Value)).Select(entry => entry.Key)];
        _stacks = [];
        foreach ((int x, int z) in buildings.SelectMany(Around).Distinct())
        {
            List<float> heights = [];
            foreach ((int X, int Z) cell in Around((x, z)))
            {
                bool own = cell == (x, z);
                if ((own || buildings.Contains(cell)) && _cells.TryGetValue(cell, out List<Vec3>? places))
                {
                    heights.AddRange(places.SelectMany(place => Enumerable.Repeat(place.Y, own ? OwnWeight : 1)));
                }
            }

            heights.Sort();
            var floors = new List<float>();
            while (Densest(heights, Level) is { Count: > 0 } best)
            {
                floors.Add(best.Middle);
                heights.RemoveAll(height => MathF.Abs(height - best.Middle) < LeastGap);
            }

            if (floors.Count > 1)
            {
                _stacks[(x, z)] = [.. floors.Order()];
            }
        }

        return _stacks;
    }

    private static bool IsStacked(List<Vec3> places)
    {
        for (int i = 0; i < places.Count; i++)
        {
            for (int j = i + 1; j < places.Count; j++)
            {
                float x = places[i].X - places[j].X, z = places[i].Z - places[j].Z;
                if (MathF.Abs(places[i].Y - places[j].Y) >= LeastGap && x * x + z * z <= Beside * Beside)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>The range of this height that holds most.</summary>
    /// <param name="heights">Lowest first.</param>
    private static (float Middle, int Count) Densest(List<float> heights, float range)
    {
        int bestStart = 0, bestCount = 0;
        for (int start = 0, end = 0; start < heights.Count; start++)
        {
            while (end < heights.Count && heights[end] <= heights[start] + range)
            {
                end++;
            }

            if (end - start > bestCount)
            {
                (bestStart, bestCount) = (start, end - start);
            }
        }

        return bestCount == 0 ? (0, 0) : (heights[bestStart + bestCount / 2], bestCount);
    }

    private static (int X, int Z) CellOf(Vec3 place) => ((int)MathF.Floor(place.X / Cell), (int)MathF.Floor(place.Z / Cell));

    private static IEnumerable<(int X, int Z)> Around((int X, int Z) cell)
    {
        for (int z = -1; z <= 1; z++)
        {
            for (int x = -1; x <= 1; x++)
            {
                yield return (cell.X + x, cell.Z + z);
            }
        }
    }
}
