using Outrider.Core;
using Xunit;

namespace Outrider.Tests;

public sealed class FootstepTests
{
    private const float Ears = 1.6f;

    [Theory]
    [InlineData(0.05f, 2, false)] // stands still
    [InlineData(0.45f, 9, true)] // creeps, as in the raid of 2026-12-28
    [InlineData(0.45f, 14, false)]
    [InlineData(3, 25, true)]
    [InlineData(3, 35, false)]
    [InlineData(5.5f, 40, true)]
    [InlineData(30, 5, false)] // put somewhere else
    public void FasterStepsAreHeardFarther(float speed, float distance, bool expected) =>
        Assert.Equal(expected, FootstepRules.Hears(default, new(distance, 0, 0), speed, Ears, false));

    [Fact]
    public void WallsFloorsAndPoorEarsHelpTheSneaker()
    {
        Assert.True(FootstepRules.Hears(default, new(20, 0, 0), 3, Ears, false));
        Assert.False(FootstepRules.Hears(default, new(20, 0, 0), 3, Ears, true));
        Assert.False(FootstepRules.Hears(default, new(20, 4, 0), 3, Ears, false));
        Assert.False(FootstepRules.Hears(default, new(20, 0, 0), 3, Ears / 2, false));
        Assert.True(FootstepRules.Reach(9) * 1.5f <= FootstepRules.Farthest);
    }
}
