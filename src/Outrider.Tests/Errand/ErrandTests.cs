using Outrider.Core;
using Xunit;

namespace Outrider.Tests;

public class ErrandTests
{
    private static readonly ErrandSettings Settings = new();

    private static float Any(ErrandPlace place) => 1;

    private static ErrandPlanner Planner(params ErrandPlace[] places) => new([.. places], Settings, () => 0.5f);

    private static ErrandPlace Place(int id, float x, PlaceKind kind = PlaceKind.Task) => new(id, $"p{id}", new Vec3(x, 0, 0)) { Kind = kind };

    [Fact]
    public void AnUnvisitedPlaceOfThePlayersTaskWinsOverANearerOne()
    {
        ErrandPlace near = Place(1, 50), wanted = Place(2, 400, PlaceKind.PlayerTask);
        ErrandPlanner planner = Planner(near, wanted);
        Assert.Same(wanted, planner.Choose(1, default, 0, Any));
        planner.Arrived(wanted);
        planner.Done(wanted, 100, true);
        Assert.Same(near, planner.Choose(1, default, 101, Any));
    }

    [Fact]
    public void NoMoreThanTwoGroupsHeadForOnePlace()
    {
        ErrandPlanner planner = Planner(Place(1, 100));
        Assert.NotNull(planner.Choose(1, default, 0, Any));
        Assert.NotNull(planner.Choose(2, default, 0, Any));
        Assert.Null(planner.Choose(3, default, 0, Any));
    }

    [Fact]
    public void AnUnreachablePlaceIsNotTriedAgain()
    {
        ErrandPlace place = Place(1, 100);
        ErrandPlanner planner = Planner(place);
        for (int bot = 1; bot <= 3; bot++)
        {
            Assert.Same(place, planner.Choose(bot, default, 0, Any));
            planner.Unreachable(place, bot);
            Assert.Null(planner.Choose(bot, default, 0, Any));
        }

        Assert.Null(planner.Choose(4, default, 0, Any)); // Three bots failed, so nobody else tries.
    }

    [Fact]
    public void AVisitedPlaceIsFreshAgainLater()
    {
        ErrandPlace place = Place(1, 100);
        ErrandPlanner planner = Planner(place);
        planner.Choose(1, default, 0, Any);
        planner.Done(place, 5, false); // Died on the way.
        Assert.Same(place, planner.Choose(2, default, 6, Any));
        planner.Done(place, 10, true);
        Assert.Null(planner.Choose(1, default, 300, Any));
        Assert.Same(place, planner.Choose(1, default, 611, Any));
    }

    [Fact]
    public void ALeashOfZeroLetsBotsRoam()
    {
        Assert.True(new PostSettings(60).TooFar(61));
        Assert.False(new PostSettings(60).TooFar(59));
        Assert.False(new PostSettings(0).TooFar(500));
        Assert.Equal(float.MaxValue, new PostSettings(0).SearchLimit);
    }

    [Fact]
    public void PeeksEndInsideCover()
    {
        var jiggle = new PeekPlan(PeekKind.Jiggle, 10);
        Assert.True(jiggle.IsOut(10.1f));
        Assert.False(jiggle.IsOut(10.8f));
        Assert.True(jiggle.IsOut(11.2f));
        Assert.False(jiggle.IsOut(13.2f));
        Assert.Null(jiggle.IsOut(13.4f));
        Assert.True(new PeekPlan(PeekKind.Slow, 0).IsOut(2.5f));
    }

    [Fact]
    public void CoverDecidesHowABotCanPeek()
    {
        var calm = new Personality(PersonalityProfile.Tactical, 50, 50, 100, 50);
        Assert.Null(PeekRules.Choose(calm, false, false, 0));
        Assert.Equal(PeekKind.Over, PeekRules.Choose(calm, false, true, 0));
        Assert.Equal(PeekKind.Slow, PeekRules.Choose(calm, true, true, 0.4f));
        Assert.Equal(PeekKind.Jiggle, PeekRules.Choose(calm, true, true, 0.99f));
    }

    [Fact]
    public void OnlyARealFallIsRepaired()
    {
        var watch = new FallWatch();
        var safe = new Vec3(5, 10, 5);
        Assert.Null(watch.See(1, safe, true));
        Assert.Null(watch.See(1, new Vec3(5, 7, 5), false)); // Jumped off a wall.
        Assert.Null(watch.See(1, new Vec3(5, 6, 5), true));
        Assert.Null(watch.See(1, new Vec3(5, 1, 5), false));
        Assert.Equal(new Vec3(5, 6, 5), watch.See(1, new Vec3(5, -14, 5), false));
        Assert.Null(watch.See(2, new Vec3(0, -500, 0), false)); // Never stood anywhere, so there is no safe place.
    }
}
