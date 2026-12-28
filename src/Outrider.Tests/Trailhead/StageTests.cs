using Outrider.Core;
using Xunit;

namespace Outrider.Tests;

public class StageTests
{
    [Fact]
    public void PartsEndBeforeTheEdgeAndGetShorterAfterFailures()
    {
        Assert.InRange(StageRules.Share(0), 0.7f, 0.95f);
        Assert.True(StageRules.Share(1) < StageRules.Share(0));
        Assert.True(StageRules.Share(2) < StageRules.Share(1));
        Assert.Equal(StageRules.Share(2), StageRules.Share(9));
    }

    [Fact]
    public void FindsThePointAlongTheCorners()
    {
        Vec3[] way = [new(0, 0, 0), new(10, 0, 0), new(10, 0, 0), new(10, 0, 30)];
        Assert.True(StageRules.PointAt(way, 0.5f).DistanceTo(new Vec3(10, 0, 10)) < 0.01f);
        Assert.True(StageRules.PointAt(way, 0.1f).DistanceTo(new Vec3(4, 0, 0)) < 0.01f);
        Assert.True(StageRules.PointAt(way, 1).DistanceTo(new Vec3(10, 0, 30)) < 0.01f);
        Assert.Equal(new Vec3(1, 2, 3), StageRules.PointAt([new Vec3(1, 2, 3)], 0.5f));
    }
}
