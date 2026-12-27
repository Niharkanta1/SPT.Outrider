using Outrider.Core;
using Xunit;

namespace Outrider.Tests;

public class PeekTests
{
    [Theory]
    [InlineData(3, 0, true)] // A friend still sees the enemy.
    [InlineData(1, 0, false)]
    [InlineData(40, 5, true)]
    [InlineData(20, 20, false)]
    [InlineData(-1, 0, false)]
    [InlineData(-1, 5, true)]
    public void ABotPeeksAfterItLostSightItself(float own, float group, bool peeks) => Assert.Equal(peeks, PeekRules.IsTime(own, group));

    [Fact]
    public void WaitingBehindCoverIsNotBusy()
    {
        Assert.False(PeekRules.IsBusy("shootFromCover", 5));
        Assert.True(PeekRules.IsBusy("shootFromCover", 0.5f));
        Assert.True(PeekRules.IsBusy("shootFromPlace", 5));
        Assert.True(PeekRules.IsBusy("heal", 5));
        Assert.False(PeekRules.IsBusy("holdPosition", 5));
    }

    [Fact]
    public void ABotThatWalksInViewWithoutShootingStopsAndShoots()
    {
        var walking = new ShotChance(1.5f, 10, false, 0.5f, "attackMoving");
        Assert.True(SnapRules.ShouldShoot(walking, 0.4f));
        Assert.False(SnapRules.ShouldShoot(walking with { ClearFor = 0.7f }, 0.4f));
        Assert.False(SnapRules.ShouldShoot(walking with { SinceShot = 1.5f }, 0.4f));
    }

    [Fact]
    public void ABotInCoverWithAClearViewShootsInTheEnd()
    {
        var waiting = new ShotChance(2, 10, true, 0.1f, "shootFromCover");
        Assert.True(SnapRules.ShouldShoot(waiting, 0.6f));
        Assert.False(SnapRules.ShouldShoot(waiting with { ClearFor = 1.5f }, 0.6f));
        Assert.False(SnapRules.ShouldShoot(waiting with { SinceShot = 1 }, 0.6f));
    }

    [Fact]
    public void ABotThatCannotRunOnlyTakesANearWall()
    {
        ShelterSettings settings = new();
        Vec3 threat = new(40, 0, 0);
        Assert.NotNull(ShelterRules.Score(ShelterKind.Retreat, default, threat, new Vec3(-6, 0, 0), settings, false));
        Assert.Null(ShelterRules.Score(ShelterKind.Retreat, default, threat, new Vec3(-15, 0, 0), settings, false));
    }
}
