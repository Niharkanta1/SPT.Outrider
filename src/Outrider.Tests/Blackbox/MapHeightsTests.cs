using System.IO.Compression;
using Outrider.Core;
using Xunit;

namespace Outrider.Tests;

public class MapHeightsTests
{
    private static readonly MapCells Cells = new(100, -50, 2, 4, 3);

    private static byte[] Saved(Action<string> save)
    {
        string file = Path.GetTempFileName();
        try
        {
            save(file);
            using var packed = new GZipStream(File.OpenRead(file), CompressionMode.Decompress);
            using var all = new MemoryStream();
            packed.CopyTo(all);
            return all.ToArray();
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public void Cells_are_counted_from_the_top_left()
    {
        Assert.Equal((101, -45), Cells.Middle(0));
        Assert.Equal((107, -49), Cells.Middle(11));
        for (int cell = 0; cell < Cells.Count; cell++)
        {
            (float x, float z) = Cells.Middle(cell);
            Assert.Equal(cell, Cells.At(x, z));
        }

        Assert.Equal(-1, Cells.At(99, -45));
        Assert.Equal(-1, Cells.At(101, -43));
    }

    [Fact]
    public void Heights_survive_and_are_compared_with_places()
    {
        var heights = new MapHeights(Cells, 10) { [0] = 12, [11] = 15.02f };
        Assert.Equal(12, heights[0]!.Value, 2);
        Assert.Null(heights[1]);
        Assert.Equal(0.5f, heights.Agreement([new Vec3(101, 12.2f, -45), new Vec3(107, 27, -49), new Vec3(0, 0, 0)]));
        byte[] bytes = Saved(heights.Save);
        Assert.Equal(Cells.Count * 2, bytes.Length);
        Assert.Equal(41, bytes[0] + (bytes[1] << 8));
        Assert.Equal(101, bytes[22] + (bytes[23] << 8));
    }

    [Fact]
    public void Walls_are_looked_for_only_near_places_of_the_floor()
    {
        var cells = new MapCells(0, 0, 1, 200, 200);
        var walls = new MapWalls(cells) { [3] = MapWalls.Tall };
        List<int> near = walls.Near([new Vec3(50, 20.5f, 50), new Vec3(150, 30, 150)], 21);
        Assert.Contains(cells.At(60, 50), near);
        Assert.DoesNotContain(cells.At(70, 50), near);
        Assert.DoesNotContain(cells.At(150, 150), near);
        Assert.Equal(MapWalls.Tall, Saved(walls.Save)[3]);
    }
}
