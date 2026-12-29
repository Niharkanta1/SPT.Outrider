using Outrider.Core;
using Xunit;

namespace Outrider.Tests;

public class MapLevelsTests
{
    [Fact]
    public void The_floor_stays_bright_and_deeper_is_darker()
    {
        Assert.Equal(1, MapLevels.Light(-2));
        Assert.Equal(1, MapLevels.Light(0.9f));
        Assert.True(MapLevels.Light(4) < 0.4f);
        Assert.True(MapLevels.Light(10) < MapLevels.Light(4));
        Assert.Equal(MapLevels.Light(12), MapLevels.Light(40), 3);
    }

    [Fact]
    public void A_line_runs_along_the_edge_but_not_along_a_slope()
    {
        const int size = 10;
        byte[] Draw(Func<int, float> height)
        {
            var picture = new byte[size * size * 3];
            Array.Fill(picture, (byte)100);
            float[] below = [.. Enumerable.Range(0, size * size).Select(i => height(i % size))];
            MapLevels.Apply(below, size, picture, size, 0, 0, 1);
            return [.. Enumerable.Range(0, size).Select(x => picture[(5 * size + x) * 3])];
        }

        byte[] edge = Draw(x => x < 5 ? 0 : 5);
        Assert.Equal(100, edge[1]);
        Assert.True(edge[4] > 200);
        Assert.True(edge[6] < 40);
        Assert.DoesNotContain(Draw(x => x * 0.5f), pixel => pixel > 100);
    }

    [Fact]
    public void Where_a_floor_has_nothing_the_outside_shows_faintly()
    {
        byte[] picture = [0, 0, 0, 90, 90, 90];
        MapLight.Finish(picture, 1, [250, 250, 250, 250, 250, 250]);
        Assert.InRange(picture[0], 30, 60);
        Assert.Equal(90, picture[3]);
    }
}
