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
    public void Drawn_maps_replace_photos_of_the_same_and_keep_the_other_floors()
    {
        var drawn = new MapPicture("a", -10, -10, 120, 120, [new MapImage("outside", null), new MapImage("drawn21", 21)]);
        var photos = new MapPicture("a", 0, 0, 100, 100, [new MapImage("photo", null), new MapImage("photo21", 21.4f), new MapImage("photo27", 27)], Shaded: true);
        MapPicture both = drawn.Before(photos);
        Assert.Equal(["outside", "drawn21", "photo27"], both.Images.Select(image => image.File));
        Assert.Equal((-10, null, new MapArea(0, 0, 100, 100), true), (both.MinX, both.Images[0].Area, both.Images[2].Area, both.Shaded));
    }

    [Fact]
    public void Shots_on_the_page_belong_to_their_shooter()
    {
        var at = new Vec3(1, 2, 3);
        string page = RaidPage.Make(
            [
                new HeaderRecord(0, HeaderRecord.CurrentFormat, "1", "1", "Woods", RaidRole.Host, default, "", new EngineSettings()),
                new SpawnRecord(1, 5, "assault", false, 70), new PlayerRecord(1, 90, false, at), new PlayerRecord(1, 80, true, at),
                new ShotRecord(2, 70, at, 45, 10), new ShotRecord(3, 90, at, 45, 10), new ShotRecord(4, 12345, at, 45, 10),
            ], new MapFolder("missing", "/maps"), new MapFolder("missing", "/ready"), new MapFolder("missing", "/paper"), null);
        Assert.Contains("\"shots\":[2,5,1,3,45,10,3,-2,1,3,45,10]", page);
    }

    [Fact]
    public void The_page_knows_names_and_kills_by_people()
    {
        var at = new Vec3(1, 2, 3);
        string page = RaidPage.Make(
            [
                new HeaderRecord(0, HeaderRecord.CurrentFormat, "1", "1", "Woods", RaidRole.Host, default, "", new EngineSettings()),
                new SpawnRecord(1, 5, "assault", false, 70, "Vasya"), new SpawnRecord(1, 6, "assault", false, 71), new SpawnRecord(1, 7, "assault", false, 72),
                new PlayerRecord(1, 90, true, at, "Me"),
                new BotEndRecord(2, 5, "died", "Bullet by a human (player 90), Head"), new BotEndRecord(3, 6, "died", "Bullet by assault (player 70), Head"),
                new BotEndRecord(4, 7, "died", "Bullet by a human, Head"),
            ], new MapFolder("missing", "/maps"), new MapFolder("missing", "/ready"), new MapFolder("missing", "/paper"), null);
        Assert.Contains("\"name\":\"Vasya\"", page);
        Assert.Contains("\"name\":\"Me\"", page);
        Assert.Contains("{\"time\":2,\"bot\":5,\"by\":-1,\"cause\":\"Bullet by a human, Head\"}", page);
        Assert.Contains("{\"time\":3,\"bot\":6,\"by\":5,", page);
        Assert.Contains("{\"time\":4,\"bot\":7,\"by\":-1,", page);
    }

    [Fact]
    public void The_page_knows_the_profile_of_a_bot()
    {
        BlackboxRecord[] records =
        [
            new HeaderRecord(0, 1, "1", "1", "Sandbox", RaidRole.Host, DateTime.UtcNow, "Core", new EngineSettings()),
            new SpawnRecord(1, 1, "assault", false, 7, "Vasya"), new ProfileRecord(1, 1, 14, "hard", [new GearItem("Backpack", "</script>")], [new GameSkill("Endurance", 9)]),
        ];
        BlackboxRecord[] read = [.. records.Select(record => JsonSerializer.Deserialize<BlackboxRecord>(JsonSerializer.Serialize(record, RecordJson.Options), RecordJson.Options)!)];
        var nowhere = new MapFolder("missing", "/maps");
        string page = RaidPage.Make([.. read], nowhere, nowhere, nowhere, null);
        Assert.Contains("\"level\":14", page);
        Assert.Contains("{\"name\":\"Endurance\",\"level\":9}", page);
        Assert.DoesNotContain("\"</script>", page);
    }

    [Fact]
    public void The_page_knows_dangerous_ground()
    {
        BlackboxRecord[] records = [new HeaderRecord(0, 1, "1", "1", "Woods", RaidRole.Host, DateTime.UtcNow, "Core", new EngineSettings()), new AreaRecord(1, "mines", [1, 2, 3, 4, 5, 6.5f])];
        BlackboxRecord[] read = [.. records.Select(record => JsonSerializer.Deserialize<BlackboxRecord>(JsonSerializer.Serialize(record, RecordJson.Options), RecordJson.Options)!)];
        var nowhere = new MapFolder("missing", "/maps");
        Assert.Contains("\"outline\":[1,2,3,4,5,6.5]", RaidPage.Make([.. read], nowhere, nowhere, nowhere, null));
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
