using Outrider.Core;
using Xunit;

namespace Outrider.Tests;

public class EscapeTests
{
    [Fact]
    public void A_hidden_way_beats_a_slightly_better_place()
    {
        Assert.True(RouteRules.Worth(2, 1) > RouteRules.Worth(3, 9));
        Assert.True(RouteRules.Worth(3, 4) > RouteRules.Worth(2, 2));
        Assert.True(RouteRules.IsGoodEnough(3, 2));
        Assert.False(RouteRules.IsGoodEnough(3, 6));
        Assert.False(RouteRules.IsGoodEnough(2, 0));
    }

    [Theory]
    [InlineData(20, 30, true)]
    [InlineData(20, 90, false)]
    [InlineData(10, 30, false)]
    public void Nobody_runs_far_in_front_of_a_near_enemy(float inView, float enemy, bool deadly) => Assert.Equal(deadly, RouteRules.IsDeadly(inView, enemy));

    [Fact]
    public void Breaking_away_starts_with_the_way_back_and_never_ends_at_the_enemy()
    {
        var enemy = new Vec3(12, 0, 0);
        Vec3[] places = BreakAwayRules.Places(default, enemy, 10).ToArray();
        Assert.True(places[0].X < -3);
        Assert.All(places, place => Assert.True(place.DistanceTo(enemy) >= 10));
        Assert.Equal(places.Length, places.Distinct().Count());
        Assert.Equal(16, BreakAwayRules.Places(default, new Vec3(60, 0, 0), 10).Count());
    }

    [Theory]
    [InlineData(0.2f, true, false, 30, true, true)]
    [InlineData(0.6f, true, false, 30, true, false)]
    [InlineData(0.2f, false, false, 30, true, false)] // Nobody looks.
    [InlineData(0.2f, true, true, 30, true, false)] // Already behind cover.
    [InlineData(0.2f, true, false, 6, true, false)] // Too close to turn away.
    [InlineData(0.2f, true, false, 30, false, false)] // No magazine left.
    public void An_almost_empty_magazine_sends_a_bot_behind_cover(float magazine, bool danger, bool covered, float distance, bool can, bool hides) =>
        Assert.Equal(hides, ReloadRules.Hides(magazine, danger, covered, distance, can));

    [Theory]
    [InlineData(0.4f, 3, 3, true)]
    [InlineData(0.8f, 3, 3, false)]
    [InlineData(0.4f, 1, 3, false)]
    [InlineData(0.4f, 3, 1, false)]
    public void Bots_reload_in_a_lull(float magazine, float shot, float hit, bool reloads) => Assert.Equal(reloads, ReloadRules.InLull(magazine, shot, hit));

    [Theory]
    [InlineData("go round the side", true)]
    [InlineData("retreat", true)]
    [InlineData("keep its head down", false)]
    [InlineData(null, false)]
    public void Suppressing_fire_is_for_a_friend_who_moves(string? friend, bool helps) => Assert.Equal(helps, SuppressRules.NeedsHelp(friend));

    [Theory]
    [InlineData(40, 5, 0.9f, true)]
    [InlineData(5, 5, 0.9f, false)]
    [InlineData(40, 30, 0.9f, false)]
    [InlineData(40, 5, 0.3f, false)]
    public void It_needs_a_fresh_place_and_a_full_magazine(float distance, float news, float magazine, bool suits) =>
        Assert.Equal(suits, SuppressRules.Suits(distance, news, magazine));
}
