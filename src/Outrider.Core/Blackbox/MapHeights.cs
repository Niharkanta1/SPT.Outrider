using System.Buffers.Binary;
using System.IO.Compression;

namespace Outrider.Core;

/// <summary>Square cells over the whole picture of a map, from its top left.</summary>
public readonly record struct MapCells(float MinX, float MinZ, float Size, int Wide, int High)
{
    public int Count => Wide * High;

    public static MapCells Over(MapFrame frame, float size) =>
        new(frame.MinX, frame.MinZ, size, (int)MathF.Ceiling(frame.Width / size), (int)MathF.Ceiling(frame.Height / size));

    public (float X, float Z) Middle(int cell) => (MinX + ((cell % Wide + 0.5f) * Size), MinZ + ((High - (cell / Wide) - 0.5f) * Size));

    /// <summary>The cell of a place, or -1 outside.</summary>
    public int At(float x, float z)
    {
        int column = (int)MathF.Floor((x - MinX) / Size), row = High - 1 - (int)MathF.Floor((z - MinZ) / Size);
        return column < 0 || row < 0 || column >= Wide || row >= High ? -1 : (row * Wide) + column;
    }
}

/// <summary>
/// How high the ground or whatever stands on it lies in each cell. Saved as packed 16-bit numbers, little end first:
/// 0 where nothing is, else steps of <see cref="Step"/> metres above <see cref="Lowest"/>, plus 1.
/// </summary>
public sealed class MapHeights(MapCells cells, float lowest)
{
    public const float Step = 0.05f;
    private readonly ushort[] _values = new ushort[cells.Count];

    public MapCells Cells => cells;

    public float Lowest => lowest;

    public float? this[int cell]
    {
        get => _values[cell] == 0 ? null : lowest + ((_values[cell] - 1) * Step);
        set => _values[cell] = value is { } height ? (ushort)Math.Clamp(MathF.Round((height - lowest) / Step) + 1, 1, ushort.MaxValue) : (ushort)0;
    }

    /// <summary>The share of places where something can stand whose ground is known within half a metre.</summary>
    public float Agreement(IEnumerable<Vec3> places)
    {
        int all = 0, right = 0;
        foreach (Vec3 place in places)
        {
            if (cells.At(place.X, place.Z) is >= 0 and var cell)
            {
                all++;
                right += this[cell] is { } height && Math.Abs(height - place.Y) < 0.5f ? 1 : 0;
            }
        }

        return all == 0 ? 0 : right / (float)all;
    }

    public void Save(string path)
    {
        var bytes = new byte[_values.Length * 2];
        for (int i = 0; i < _values.Length; i++)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(i * 2), _values[i]);
        }

        MapWalls.Pack(path, bytes);
    }
}

/// <summary>What stands on one floor, saved as one packed byte for each cell.</summary>
public sealed class MapWalls(MapCells cells)
{
    public const byte Unknown = 0;
    public const byte Free = 1;

    /// <summary>Something to look over, such as a counter or a low shelf.</summary>
    public const byte Low = 2;

    /// <summary>A wall, or anything else as high as a chest.</summary>
    public const byte Tall = 3;
    public const byte Door = 4;

    /// <summary>Metres around a place where bots can stand that belong to its floor.</summary>
    private const float Around = 14;
    private const float SameFloor = 1.6f;
    private readonly byte[] _values = new byte[cells.Count];

    public MapCells Cells => cells;

    public byte this[int cell]
    {
        get => _values[cell];
        set => _values[cell] = value;
    }

    /// <summary>The cells near places on this floor. Only these are worth looking at.</summary>
    public List<int> Near(IEnumerable<Vec3> places, float floor)
    {
        var near = new bool[cells.Count];
        int reach = (int)(Around / cells.Size);
        foreach (Vec3 place in places)
        {
            if (Math.Abs(place.Y - floor) > SameFloor || cells.At(place.X, place.Z) is not (>= 0 and var middle))
            {
                continue;
            }

            int column = middle % cells.Wide, row = middle / cells.Wide;
            for (int y = Math.Max(0, row - reach); y <= Math.Min(cells.High - 1, row + reach); y++)
            {
                int wide = (int)MathF.Sqrt((reach * reach) - ((y - row) * (y - row)));
                int first = Math.Max(0, column - wide), last = Math.Min(cells.Wide - 1, column + wide);
                near.AsSpan((y * cells.Wide) + first, last - first + 1).Fill(true);
            }
        }

        return [.. Enumerable.Range(0, near.Length).Where(cell => near[cell])];
    }

    public void Save(string path) => Pack(path, _values);

    internal static void Pack(string path, byte[] bytes)
    {
        using var packed = new GZipStream(File.Create(path), CompressionLevel.Fastest);
        packed.Write(bytes);
    }
}
