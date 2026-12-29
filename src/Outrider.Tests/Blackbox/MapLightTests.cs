using Outrider.Core;
using Xunit;

namespace Outrider.Tests;

public class MapLightTests
{
    private static byte[] Fill(int size, params byte[] pixel) => [.. Enumerable.Range(0, size * size).SelectMany(_ => pixel)];

    [Fact]
    public void A_tile_lands_in_its_place_and_the_rest_stays_empty()
    {
        var picture = new byte[4 * 4 * 3];
        MapLight.Place(Fill(2, 100, 50, 20, 0), Fill(2, 128, 255, 128, 0), 2, picture, 4, 2, 2);
        for (int y = 0; y < 4; y++)
        {
            for (int x = 0; x < 4; x++)
            {
                Assert.Equal(x >= 2 && y >= 2, picture[(y * 4 + x) * 3] > 0);
            }
        }

        Assert.Equal(0.25f, MapLight.Finish(picture, 1), 3);
    }

    [Fact]
    public void Flat_ground_is_brighter_than_a_wall_in_the_shade()
    {
        var ground = new byte[3];
        var wall = new byte[3];
        MapLight.Place([100, 100, 100, 0], [128, 255, 128, 0], 1, ground, 1, 0, 0);
        MapLight.Place([100, 100, 100, 0], [255, 128, 128, 0], 1, wall, 1, 0, 0);
        Assert.True(ground[0] > wall[0]);
    }

    [Fact]
    public void Dark_pictures_get_brighter_but_not_without_limit()
    {
        Assert.InRange(MapLight.Gain(Fill(8, 70, 60, 50)), 2.4f, 2.6f);
        Assert.Equal(3.5f, MapLight.Gain(Fill(8, 5, 5, 5)));
        Assert.Equal(1, MapLight.Gain(Fill(8, 250, 200, 200)));
        Assert.Equal(1, MapLight.Gain(new byte[30]));
    }
}
