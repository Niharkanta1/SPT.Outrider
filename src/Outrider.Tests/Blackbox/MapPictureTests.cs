using System.Text.Json;
using Outrider.Core;
using Outrider.Core.Recording;
using Xunit;

namespace Outrider.Tests;

public class MapPictureTests
{
    [Theory]
    [InlineData("Interchange", "interchange")]
    [InlineData("Sandbox_high", "sandbox")]
    [InlineData("Sandbox_start", "sandbox")]
    [InlineData("factory4_night", "factory4")]
    [InlineData("../x", "___x")]
    public void Variants_of_a_map_share_a_folder(string map, string folder) => Assert.Equal(folder, MapPicture.Folder(map));

    [Fact]
    public void Tiles_cover_the_map_and_keep_it_in_the_middle()
    {
        MapFrame frame = MapFrame.Around(-300, -100, 500, 200, 50, 1024, 4);
        Assert.Equal((4, 2), (frame.Columns, frame.Rows));
        Assert.Equal(225, frame.TileMetres, 1);
        Assert.True(frame.MinX <= -350 + 0.1f && frame.MinX + frame.Width >= 550 - 0.1f);
        Assert.True(frame.MinZ <= -150 && frame.MinZ + frame.Height >= 250);
        Assert.Equal((frame.MinX + 112.5f, frame.MinZ + 112.5f), frame.Middle(0));
        Assert.Equal(frame.MinZ + 337.5f, frame.Middle(5).Z, 1);
    }

    [Fact]
    public void Finds_floors_above_each_other_and_ignores_open_ground()
    {
        var finder = new FloorFinder();
        for (int x = 0; x < 60; x += 5)
        {
            for (int z = 0; z < 60; z += 5)
            {
                finder.Add(new Vec3(x, 21 + x * 0.005f, z));
                finder.Add(new Vec3(x, 27, z));
                finder.Add(new Vec3(x + 500, 50 + z, z));
            }
        }

        Assert.Equal([21, 27], finder.Find(5).Select(floor => MathF.Round(floor)));
        Assert.Single(finder.Find(1));
        Assert.Empty(new FloorFinder().Find(5));
    }

    [Fact]
    public void Each_building_keeps_its_own_floors()
    {
        // Customs: the dorms beside a factory hall. One set of floors for the whole map missed them.
        var finder = new FloorFinder();
        for (int x = 0; x < 60; x += 3)
        {
            for (int z = 0; z < 12; z += 3)
            {
                foreach (float floor in new[] { 0, 3, 6f })
                {
                    finder.Add(new Vec3(x, floor, z));
                }

                foreach (float floor in new[] { 1.2f, 4.5f, 7.6f })
                {
                    finder.Add(new Vec3(x + 300, floor, z));
                }

                // A slope of 30 degrees is no building.
                finder.Add(new Vec3(x + 600, x * 0.58f, z));
            }
        }

        IReadOnlyList<float[]> stacks = finder.Stacks();
        Assert.Equal([0, 0, 0, 3, 6], Assert.Single(stacks, stack => stack[0] == 0 && stack[1] == 0));
        Assert.Equal([50, 0, 1.2f, 4.5f, 7.6f], Assert.Single(stacks, stack => stack[0] == 50 && stack[1] == 0));
        Assert.DoesNotContain(stacks, stack => stack[0] > 90);
        IReadOnlyList<float> pictures = finder.Find(12);
        Assert.All(new[] { 0, 1.2f, 3, 4.5f, 6, 7.6f }, floor => Assert.Contains(pictures, picture => Math.Abs(picture - floor) < 1));
    }

    [Fact]
    public void Level_floors_go_before_slopes_and_the_floor_one_stands_on_is_always_there()
    {
        // The resort of Shoreline above villages on slopes, which used up all places for floors.
        var finder = new FloorFinder();
        for (int i = 0; i < 40; i++)
        {
            foreach (float floor in new[] { -4.2f, 2.1f })
            {
                finder.Add(new Vec3(i * 6, floor, 0));
            }

            finder.Add(new Vec3(i * 6, -0.8f, i < 5 ? 0 : 600));
        }

        for (int i = 0; i < 200; i++)
        {
            finder.Add(new Vec3(i * 6, -60 + i * 0.15f, 300));
            finder.Add(new Vec3(i * 6, -57 + i * 0.15f, 300));
        }

        Assert.Equal([-4.2f, 2.1f], finder.Find(2));
        Assert.Contains(-0.8f, finder.Find(3, new Vec3(1, -0.8f, 1)));
        Assert.DoesNotContain(50f, finder.Find(3, new Vec3(5000, 50, 1)));
    }

    [Fact]
    public void A_map_with_a_single_level_has_that_floor()
    {
        // The Labyrinth: without a floor its walls were not measured.
        var finder = new FloorFinder();
        for (int i = 0; i < 40; i++)
        {
            finder.Add(new Vec3(i * 4, 0.1f, 0));
        }

        finder.Add(new Vec3(0, -3, 50));
        Assert.Equal([0.1f], finder.Find(12, new Vec3(0, -3, 50)));
        Assert.Empty(finder.Stacks());
    }

    [Fact]
    public void New_records_survive_the_file()
    {
        BlackboxRecord[] records =
        [
            new PlayerRecord(3, 1, true, new Vec3(1, 2, 3)), new SquadRecord(4, 2, 1),
            new PlaceRecord(5, "exit", "Emercom", new Vec3(1, 2, 3)), new SpawnRecord(1, 1, "assault", false, 7, "Vasya"),
            new ShotRecord(6, 7, new Vec3(1, 2, 3), 90, 40),
        ];
        foreach (BlackboxRecord record in records)
        {
            Assert.Equal(record, JsonSerializer.Deserialize<BlackboxRecord>(JsonSerializer.Serialize(record, RecordJson.Options), RecordJson.Options));
        }
    }
}
