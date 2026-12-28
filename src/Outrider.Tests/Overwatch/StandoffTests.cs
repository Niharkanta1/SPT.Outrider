using Outrider.Core;
using Xunit;

namespace Outrider.Tests;

public class StandoffTests
{
    private static readonly StandoffSettings Settings = new();

    [Fact]
    public void ADuelWithoutEffectAddsUp()
    {
        var clock = new StandoffClock();
        clock.Update(100, 4, default, 0.8f, 500, Settings);
        Assert.Equal(30, clock.Update(130, 4, new Vec3(1, 0, 1), 0.8f, 530, Settings));
        Assert.Equal(40, clock.Update(140, 4, default, 0.95f, 540, Settings));
    }

    [Theory]
    [InlineData(5, 0, 0.8f, 530)]
    [InlineData(4, 10, 0.8f, 530)]
    [InlineData(4, 0, 0.7f, 530)]
    [InlineData(4, 0, 0.8f, 3)]
    public void AnythingThatHappensStartsItAgain(int enemy, float x, float health, float sinceHit)
    {
        var clock = new StandoffClock();
        clock.Update(100, 4, default, 0.8f, 500, Settings);
        Assert.Equal(0, clock.Update(130, enemy, new Vec3(x, 0, 0), health, sinceHit, Settings));
    }

    [Fact]
    public void PlacesAsideNeverLeadTowardsTheEnemy()
    {
        Vec3 enemy = new(0, 0, 80);
        Vec3[] places = StandoffRules.Aside(default, enemy, 0.2f).ToArray();
        Assert.NotEmpty(places);
        Assert.All(places, place => Assert.True(place.DistanceTo(enemy) >= 80));
    }

    [Theory]
    [InlineData("PatrolFollower", true)]
    [InlineData("LootPatrol", true)]
    [InlineData("PmcBear", false)]
    public void FollowersOnPatrolAreCalm(string layer, bool calm) => Assert.Equal(calm, NativeLayers.IsPatrol(layer));

    [Fact]
    public void GoingWhereTheGameSendsAMemberCanWait()
    {
        Assert.True(NativeLayers.CanWait("PcReq:goToPoint"));
        Assert.False(NativeLayers.IsPatrol("PcReq:goToPoint"));
        Assert.False(NativeLayers.CanWait("PmcBear"));
    }
}
