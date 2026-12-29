using Outrider.Core;
using Xunit;

namespace Outrider.Tests;

public class DeathGroundTests
{
    [Fact]
    public void A_place_is_no_cover_right_after_somebody_died_there()
    {
        var ground = new DeathGround();
        Assert.False(ground.IsNear(default, 0));
        ground.Add(new Vec3(10, 0, 10), 100);
        Assert.True(ground.IsNear(new Vec3(12, 0, 10), 110));
        Assert.False(ground.IsNear(new Vec3(14, 0, 10), 110));
        Assert.False(ground.IsNear(new Vec3(10, 4, 10), 110));
        Assert.False(ground.IsNear(new Vec3(10, 0, 10), 146));
    }

    [Theory]
    [InlineData("runToCover", true)]
    [InlineData("runToCoverZigZag", true)]
    [InlineData("goToCoverPointTactical", true)]
    [InlineData("shootFromCover", false)]
    [InlineData("heal", false)]
    [InlineData(null, false)]
    public void Only_bots_on_their_way_are_sent_elsewhere(string? decision, bool expected) => Assert.Equal(expected, DeathGround.IsOnItsWay(decision));
}
