using System.Text.Json;
using Outrider.Core;
using Xunit;

namespace Outrider.Tests;

public class MapStartTests
{
    [Theory]
    [InlineData(true, 4)]
    [InlineData(false, 2)]
    public void Every_raid_starts_with_a_number_of_PMCs_from_the_range(bool squads, int largest)
    {
        var random = new Random(5);
        MapStart start = MapStarts.Defaults["interchange"];
        var totals = new HashSet<int>();
        for (int raid = 0; raid < 1000; raid++)
        {
            List<int> groups = MapStarts.Groups(start, squads, random.NextDouble);
            totals.Add(groups.Sum());
            Assert.All(groups, size => Assert.InRange(size, 1, largest));
        }

        Assert.Equal([9, 10, 11, 12, 13], totals.Order());
    }

    [Fact]
    public void Dice_at_their_limits_and_odd_ranges_do_no_harm()
    {
        Assert.Equal(13, MapStarts.Groups(new([13, 9], 5, []), true, () => 1).Sum());
        Assert.Empty(MapStarts.Groups(new([0, 0], 0, []), true, () => 0.5));
        Assert.Empty(MapStarts.Groups(new([], 0, []), true, () => 0.5));
        Assert.Equal(6, MapStarts.Groups(new([6], 0, []), true, () => 0).Sum());
    }

    [Theory]
    [InlineData(5, 9, 1)]
    [InlineData(3, 2, 2)]
    [InlineData(0, 9, 0)]
    public void Scavs_of_the_start_spread_over_the_waves(int scavs, int waves, int most)
    {
        int[] counts = MapStarts.Share(scavs, waves, new Random(1).NextDouble);
        Assert.Equal(scavs, counts.Sum());
        Assert.Equal(most, counts.Max());
        Assert.Empty(MapStarts.Share(scavs, 0, () => 1));
        Assert.Equal(scavs, MapStarts.Share(scavs, waves, () => 1).Sum());
    }

    [Fact]
    public void The_start_leaves_room_below_the_limit_of_bots()
    {
        foreach ((string map, MapStart start) in MapStarts.Defaults)
        {
            if (MapPlan.For(map, new MusterSettings()) is { } plan)
            {
                Assert.True(start.MostPmcs + start.StartScavs <= plan.MostBots, map);
            }
        }
    }

    [Theory]
    [InlineData("bossBully", true)]
    [InlineData("sectantPriest", true)]
    [InlineData("arenaFighterEvent", true)]
    [InlineData("pmcBEAR", false)]
    [InlineData("pmcBot", false)]
    [InlineData("exUsecFree", false)]
    [InlineData("sentry", false)]
    [InlineData(null, false)]
    public void Only_bosses_get_a_chance_from_the_table(string? name, bool boss) => Assert.Equal(boss, MapStarts.IsBoss(name));

    [Fact]
    public void The_config_file_holds_the_same_numbers_as_the_code()
    {
        string? folder = AppContext.BaseDirectory;
        while (folder is not null && !File.Exists(Path.Combine(folder, "src", "Outrider.Server", "config.json")))
        {
            folder = Path.GetDirectoryName(folder);
        }

        using JsonDocument file = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder!, "src", "Outrider.Server", "config.json")),
            new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        var maps = file.RootElement.GetProperty("maps").Deserialize<Dictionary<string, MapStart>>(new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
        Assert.Equal(MapStarts.Defaults.Keys.Order(), maps.Keys.Order());
        foreach ((string map, MapStart start) in maps)
        {
            MapStart own = MapStarts.Defaults[map];
            Assert.Equal(own.Pmcs, start.Pmcs);
            Assert.Equal(own.StartScavs, start.StartScavs);
            Assert.Equal(own.Bosses, start.Bosses);
        }

        Assert.NotNull(MapStarts.Find(maps, "Interchange"));
        Assert.Null(MapStarts.Find(maps, "hideout"));
    }
}
