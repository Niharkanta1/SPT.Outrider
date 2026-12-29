using Outrider.Core;
using Xunit;

namespace Outrider.Tests;

public class GuardTests
{
    private static readonly GuardSettings Settings = new();
    private static readonly Vec3 Friend = default;
    private static readonly Vec3 Threat = new(40, 0, 0);

    [Fact]
    public void OnlyAHealthyFriendNearbyGuards()
    {
        Assert.True(GuardRules.Suits(20, 40, 0.8f, Settings));
        Assert.False(GuardRules.Suits(40, 40, 0.8f, Settings));
        Assert.False(GuardRules.Suits(20, 5, 0.8f, Settings));
        Assert.False(GuardRules.Suits(20, 40, 0.2f, Settings));
    }

    [Fact]
    public void ThePostIsNearTheFriendAndRatherInFront()
    {
        Vec3 self = new(0, 0, 5);
        float? Score(float x, float z) => GuardRules.Score(self, Friend, Threat, new Vec3(x, 0, z), Settings);
        Assert.True(Score(5, 5) < Score(-5, 5));
        Assert.Null(Score(20, 0));
        Assert.Null(GuardRules.Score(new Vec3(0, 0, 40), Friend, Threat, new Vec3(0, 0, 5), Settings));
        Assert.Null(GuardRules.Score(self, Friend, new Vec3(10, 0, 0), new Vec3(5, 0, 0), Settings));
    }

    [Fact]
    public void TheGuardStaysBetweenTwoWounds()
    {
        Assert.Null(GuardRules.End(0, 10, true, Settings));
        Assert.Null(GuardRules.End(5, 10, true, Settings));
        Assert.Equal(GuardRules.Done, GuardRules.End(7, 20, true, Settings));
        Assert.Equal("friend died", GuardRules.End(0, 10, false, Settings));
        Assert.Equal("took too long", GuardRules.End(0, 61, true, Settings));
    }

    [Fact]
    public void SquadsOfOneSideAreToldApartByTheirLeaders()
    {
        Assert.True(GuardRules.AreTogether(1, null, 2, 1, true));
        Assert.True(GuardRules.AreTogether(2, 1, 3, 1, true));
        Assert.False(GuardRules.AreTogether(2, 1, 5, 4, true));
        Assert.False(GuardRules.AreTogether(1, null, 5, 4, true));
        Assert.True(GuardRules.AreTogether(1, null, 2, null, true));
        Assert.False(GuardRules.AreTogether(1, null, 2, null, false));
    }
}
