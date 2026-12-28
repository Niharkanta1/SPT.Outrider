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
