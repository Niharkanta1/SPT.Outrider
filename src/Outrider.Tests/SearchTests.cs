using Outrider.Core;
using Outrider.Core.Recording;
using Xunit;

namespace Outrider.Tests;

public class SearchTests
{
    private static readonly SearchSettings Settings = new();
    private static readonly Vec3[] Places = [new(10, 0, 0), new(20, 0, 0), new(30, 0, 0)];

    private static KnowledgeRecord Known(float sinceGroup, float believed = 30, string sight = "NotVisible", float real = 0) =>
        new(0, 1, 2, true, sight, true, sinceGroup, sinceGroup, new Vec3(believed, 0, 0), new Vec3(real, 0, 0), "holdPosition");

    [Theory]
    [InlineData(2, 30, "NotVisible", false)] // Too early.
    [InlineData(15, 30, "NotVisible", true)]
    [InlineData(15, 30, "Visible", false)]
    [InlineData(15, 30, "Sence", false)]
    [InlineData(100, 30, "NotVisible", false)] // Too long ago.
    [InlineData(9999, 30, "NotVisible", false)] // Never seen by anybody.
    [InlineData(15, 200, "NotVisible", false)] // Too far.
    [InlineData(15, 1, "NotVisible", false)] // Already there.
    public void StartsOnlyWhenItMakesSense(float sinceGroup, float believed, string sight, bool expected) =>
        Assert.Equal(expected, SearchRules.ShouldStart(Known(sinceGroup, believed, sight), default, Settings));

    [Fact]
    public void WhereTheTargetReallyIsChangesNothing()
    {
        foreach (float real in new[] { 0, 30, 500 })
        {
            Assert.True(SearchRules.ShouldStart(Known(15, real: real), default, Settings));
        }
    }

    [Fact]
    public void BotsLosePatienceAtDifferentTimes()
    {
        float[] waits = Enumerable.Range(1, 5).Select(bot => SearchRules.PatienceOf(bot, Settings)).ToArray();
        Assert.All(waits, wait => Assert.InRange(wait, 5, 12));
        Array.Sort(waits);
        Assert.All(waits.Zip(waits.Skip(1)), pair => Assert.True(pair.Second - pair.First > 0.5f));
    }

    [Theory]
    [InlineData("heal", true)]
    [InlineData("shootFromCover", true)]
    [InlineData("runToCover", true)]
    [InlineData("holdPosition", false)]
    [InlineData("search", false)]
    [InlineData(null, false)]
    public void LeavesBusyBotsAlone(string? decision, bool busy) => Assert.Equal(busy, SearchRules.IsBusy(decision));

    [Fact]
    public void VisitsEveryPlaceAndLooksAround()
    {
        var plan = new SearchPlan(Places, 0, Settings);
        Assert.Equal(SearchOrder.Go, plan.Tick(0, JourneyResult.Pending));
        Assert.Equal(SearchOrder.Walk, plan.Tick(5, JourneyResult.Pending));
        Assert.Equal(SearchOrder.LookAround, plan.Tick(10, JourneyResult.Arrived));
        Assert.Equal(SearchOrder.LookAround, plan.Tick(12, JourneyResult.Arrived));
        Assert.Equal(SearchOrder.Go, plan.Tick(12.6f, JourneyResult.Arrived));
        Assert.Equal(Places[1], plan.Place);
        Assert.Equal(SearchOrder.Go, plan.Tick(20, JourneyResult.NoPath));
        Assert.Equal(Places[2], plan.Place);
        plan.Tick(30, JourneyResult.Arrived);
        Assert.Equal(SearchOrder.Finished, plan.Tick(33, JourneyResult.Arrived));
        Assert.Equal(("found nothing", 2), (plan.Outcome, plan.Checked));
    }

    [Fact]
    public void GivesUpWithoutAWayOrAfterTooLong()
    {
        var plan = new SearchPlan(Places, 0, Settings);
        plan.Tick(0, JourneyResult.Pending);
        Assert.Equal(SearchOrder.Finished, plan.Tick(1, JourneyResult.NoPath));
        Assert.Equal("no way there", plan.Outcome);
        plan = new SearchPlan(Places, 0, Settings);
        plan.Tick(0, JourneyResult.Pending);
        Assert.Equal(SearchOrder.Finished, plan.Tick(75, JourneyResult.Pending));
    }
}
