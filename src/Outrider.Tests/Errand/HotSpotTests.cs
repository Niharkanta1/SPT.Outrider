using System.Text.Json;
using Outrider.Core;
using Xunit;

namespace Outrider.Tests;

public class HotSpotTests
{
    [Fact]
    public void What_was_written_can_be_read()
    {
        var file = new HotSpotFile();
        file.Add("bigmap", new Vec3(1.26f, 2, 3));
        HotSpot spot = Assert.Single(HotSpotFile.Parse(file.Write()).For("BigMap"));
        Assert.Equal(1.3f, spot.X, 0.01f);
        Assert.Equal("hot zone 1", spot.Name);
        Assert.Equal(1, spot.Priority);
        Assert.Equal(2, file.Add("bigmap", default).Priority);
    }

    [Fact]
    public void Text_edited_by_hand_may_have_comments_and_missing_values()
    {
        HotSpotFile file = HotSpotFile.Parse("""{ "Woods": [ { "x": 1, "z": 2, }, { "name": "off", "weight": 0 }, { "weight": 99 } ], /* later */ "bigmap": null }""");
        Assert.Equal([1f, 10f], HotZones.For("woods", file.For("woods"), HotZoneChoice.Mine, HotZonePull.Normal).Select(spot => spot.Weight));
        Assert.Empty(file.For("bigmap"));
        Assert.Empty(file.For("unknown"));
    }

    [Theory]
    [InlineData(-1.7f, 27.2f, -44.6f, true)]
    [InlineData(-12, 27, -44, true)]
    [InlineData(-3, 37, -44, false)]
    [InlineData(30, 27, -44, false)]
    public void Somebody_close_by_on_the_same_floor_is_at_the_zone(float x, float y, float z, bool expected) =>
        Assert.Equal(expected, HotZones.IsAt(new Vec3(x, y, z), new Vec3(-3.6f, 27.2f, -43.8f)));

    [Fact]
    public void A_higher_priority_attracts_more()
    {
        float[] pulls = Enumerable.Range(1, 7).Select(priority => HotZones.Pull(new HotSpot("", 0, 0, 0, 1, priority), HotZonePull.Normal)).ToArray();
        Assert.Equal(pulls.OrderDescending(), pulls);
        Assert.Equal(2, pulls[0], 0.01f);
        Assert.Equal(0.8f, pulls[6], 0.01f);
        Assert.Equal(1, HotZones.Pull(new HotSpot("", 0, 0, 0), HotZonePull.Normal));
        Assert.True(HotZones.Pull(new HotSpot("", 0, 0, 0, 1, 99), HotZonePull.Low) > 0);
    }

    [Fact]
    public void Built_in_places_work_without_a_file_and_give_way_to_an_own_entry()
    {
        Assert.Equal(7, HotZones.For("interchange", [], HotZoneChoice.BuiltInAndMine, HotZonePull.Normal).Count);
        Assert.Empty(HotZones.For("interchange", [], HotZoneChoice.Mine, HotZonePull.Normal));
        Assert.Empty(HotZones.For("interchange", [], HotZoneChoice.Off, HotZonePull.Normal));
        HotSpot[] mine = [new("mine", -3, 27, -44, 1, 5), new("off", -203, 21, -353, 0), new("new", 200, 27, 200)];
        IReadOnlyList<HotSpot> both = HotZones.For("Interchange", mine, HotZoneChoice.BuiltInAndMine, HotZonePull.Normal);
        Assert.Equal(7, both.Count);
        Assert.DoesNotContain(both, spot => spot.Name is "mall centre" or "power station" or "off");
        Assert.Equal(7, HotZones.For("Interchange", mine, HotZoneChoice.BuiltIn, HotZonePull.High).Count);
    }

    [Theory]
    [InlineData("bigmap", 7, "three-storey dorms")]
    [InlineData("Woods", 6, "sawmill")]
    [InlineData("TarkovStreets", 6, "LexOs")]
    [InlineData("Shoreline", 7, "resort, west wing")]
    [InlineData("factory4_day", 3, "office")]
    [InlineData("factory4_night", 3, "office")]
    public void Marked_maps_have_their_zones_in_order(string map, int count, string first)
    {
        IReadOnlyList<HotSpot> zones = HotZones.For(map, [], HotZoneChoice.BuiltIn, HotZonePull.Normal);
        Assert.Equal(count, zones.Count);
        Assert.Equal(first, zones.MaxBy(zone => zone.Weight)!.Name);
        Assert.Equal(Enumerable.Range(1, count), zones.Select(zone => zone.Priority));
    }

    [Theory]
    [InlineData("RezervBase", 9, 3)]
    [InlineData("Lighthouse", 7, 3)]
    [InlineData("Sandbox", 7, 3)]
    [InlineData("Sandbox_high", 7, 3)]
    [InlineData("laboratory", 6, 2)]
    [InlineData("Labyrinth", 6, 3)]
    public void Ranked_maps_have_zones_of_every_rank_and_none_twice(string map, int count, int ranks)
    {
        IReadOnlyList<HotSpot> zones = HotZones.For(map, [], HotZoneChoice.BuiltIn, HotZonePull.Normal);
        Assert.Equal(count, zones.Count);
        Assert.Equal(count, zones.Select(zone => zone.Name).Distinct().Count());
        Assert.Equal(Enumerable.Range(1, ranks), zones.Select(zone => zone.Priority).Distinct());
    }

    [Fact]
    public void A_mark_at_a_known_place_gets_its_name_and_counts_once()
    {
        HotSpot[] mine = [new("hot zone 1", 75, 2.6f, 281, 1, 1), new("hot zone 6", -400, 0, 0, 1, 6), new("hot zone 7", -400, 0, 0, 1, 7), new("my corner", -89, 3.4f, 276.8f, 1, 2)];
        Assert.Equal(["LexOs", "hot zone 6", "my corner"], HotZones.For("TarkovStreets", mine, HotZoneChoice.Mine, HotZonePull.Normal).Select(spot => spot.Name));
    }

    [Fact]
    public void Loot_near_a_hot_zone_attracts_more_whichever_came_first()
    {
        var near = new ErrandPlace(0, "near", new Vec3(10, 0, 0)) { Kind = PlaceKind.Loot };
        var far = new ErrandPlace(1, "far", new Vec3(500, 0, 0)) { Kind = PlaceKind.Loot };
        var late = new ErrandPlace(3, "late", new Vec3(0, 0, 10)) { Kind = PlaceKind.Loot };
        var planner = new ErrandPlanner([near, far], new ErrandSettings(), () => 0.5f);
        planner.Add(new ErrandPlace(2, "zone", default) { Kind = PlaceKind.Favourite, Weight = 2 });
        planner.Add(late);
        Assert.Equal([5f, 1f, 5f], new[] { near, far, late }.Select(place => GoalRules.Fit(Goal.Loot, place)));
    }

    [Fact]
    public void The_best_hot_zones_are_visited_again_sooner()
    {
        var best = new ErrandPlace(0, "best", new Vec3(100, 0, 0)) { Kind = PlaceKind.Favourite, Weight = 2 };
        var planner = new ErrandPlanner([best], new ErrandSettings(), () => 0.5f);
        planner.Done(best, 0, true);
        Assert.Null(planner.Choose(1, default, 299, place => 1));
        Assert.NotNull(planner.Choose(1, default, 301, place => 1));
    }

    [Fact]
    public void Broken_text_is_refused() => Assert.Throws<JsonException>(() => HotSpotFile.Parse("{ nonsense"));
}
