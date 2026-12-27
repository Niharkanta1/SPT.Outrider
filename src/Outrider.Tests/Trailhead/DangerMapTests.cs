using Outrider.Core;
using Xunit;

namespace Outrider.Tests;

public class DangerMapTests
{
    private static readonly float Diagonal = MathF.Sqrt(0.5f);

    /// <summary>A field of 20 by 4 m around the middle, turned by 45 degrees.</summary>
    private static readonly DangerMap Map = new([new DangerBox(new(0, 0, 0), new(Diagonal, 0, Diagonal), new(0, 1, 0), new(-Diagonal, 0, Diagonal), new(10, 5, 2))]);

    [Fact]
    public void KnowsPlacesInATurnedField()
    {
        Assert.True(Map.IsNear(new(6, 0, 6), 0));
        Assert.False(Map.IsNear(new(6, 0, -6), 0));
        Assert.True(Map.IsNear(new(6, 0, -6), 7));
        Assert.False(DangerMap.None.IsNear(new(0, 0, 0), 100));
    }

    [Fact]
    public void AWayThroughTheFieldIsBlockedEvenWhenItsCornersAreSafe()
    {
        Assert.True(Map.Blocks([new(20, 0, -20), new(-20, 0, 20)]));
        Assert.False(Map.Blocks([new(20, 0, -20), new(20, 0, 20)]));
    }

    [Fact]
    public void ABotInTheFieldMayWalkOutButNotDeeperIn()
    {
        Assert.False(Map.Blocks([new(0, 0, 0), new(20, 0, -20)]));
        Assert.True(Map.Blocks([new(0, 0, 0), new(4, 0, 4)]));
        Assert.True(Map.Blocks([new(0, 0, 0), new(20, 0, -20), new(-20, 0, 20)]));
    }

    [Fact]
    public void AWayThatEndsInTheFieldIsBlocked() => Assert.True(Map.Blocks([new(20, 0, -20), new(1, 0, -1)]));
}
