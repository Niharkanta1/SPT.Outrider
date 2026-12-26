using Outrider.Core;
using Xunit;

namespace Outrider.Tests;

public class ShelterTests
{
    private static readonly ShelterSettings Settings = new();

    // Bot 13 is careful (boldness 0.03), bot 8 is bold (0.94).
    private static Danger Shot(int bot = 13, string? decision = "shootFromPlace") =>
        new(bot, 1, false, 0.9f, false, false, true, 40, decision);

    [Fact]
    public void ABotShotInTheOpenTakesCover() => Assert.Equal(ShelterKind.Cover, ShelterRules.Choose(Shot(), Settings));

    [Fact]
    public void ABoldBotStandsUntilItIsHit()
    {
        Assert.Equal(ShelterKind.None, ShelterRules.Choose(Shot(8), Settings));
        Assert.Equal(ShelterKind.Cover, ShelterRules.Choose(Shot(8) with { JustHit = true }, Settings));
    }

    [Fact]
    public void NothingHappensWithoutNeed()
    {
        Assert.Equal(ShelterKind.None, ShelterRules.Choose(Shot() with { Exposed = 0 }, Settings));
        Assert.Equal(ShelterKind.None, ShelterRules.Choose(Shot() with { Exposed = 0.1f }, Settings));
        Assert.Equal(ShelterKind.None, ShelterRules.Choose(Shot() with { InCover = true }, Settings));
        Assert.Equal(ShelterKind.None, ShelterRules.Choose(Shot() with { ThreatDistance = 5, Health = 0.1f }, Settings));
        Assert.Equal(ShelterKind.None, ShelterRules.Choose(Shot(decision: "attackMoving") with { Moving = true }, Settings));
        Assert.Equal(ShelterKind.Cover, ShelterRules.Choose(Shot(decision: "attackMoving"), Settings));
    }

    [Theory]
    [InlineData("runToCover")]
    [InlineData("goToCoverPoint")]
    [InlineData("shootFromCover")]
    [InlineData("runAwayGrenade")]
    public void NativeCoverAndEscapesAreLeftAlone(string decision) =>
        Assert.Equal(ShelterKind.None, ShelterRules.Choose(Shot(decision: decision), Settings));

    [Fact]
    public void ABadlyHurtBotRetreatsEvenFromCover()
    {
        Danger hurt = Shot(decision: "shootFromCover") with { Health = 0.3f, InCover = true };
        Assert.Equal(ShelterKind.Retreat, ShelterRules.Choose(hurt, Settings));
        Assert.Equal(ShelterKind.None, ShelterRules.Choose(hurt with { Decision = "heal" }, Settings));
        Assert.Equal(ShelterKind.None, ShelterRules.Choose(hurt with { Exposed = 0, EnemyVisible = false }, Settings));
    }

    [Fact]
    public void CoverIsNearAndNotTowardsTheThreat()
    {
        Vec3 threat = new(40, 0, 0);
        float? Score(float x, float z) => ShelterRules.Score(ShelterKind.Cover, default, threat, new Vec3(x, 0, z), Settings);
        Assert.NotNull(Score(0, 8));
        Assert.True(Score(-5, 0) < Score(-15, 0));
        Assert.Null(Score(10, 0));
        Assert.Null(Score(-30, 0));
        Assert.Null(Score(0, 0.5f));
    }

    [Fact]
    public void ARetreatGainsDistance()
    {
        Vec3 threat = new(40, 0, 0);
        float? Score(float x, float z) => ShelterRules.Score(ShelterKind.Retreat, default, threat, new Vec3(x, 0, z), Settings);
        Assert.NotNull(Score(-20, 0));
        Assert.Null(Score(0, 15));
        Assert.Null(Score(-5, 0));
        Assert.Null(Score(-60, 0));
    }

    [Fact]
    public void CoverEndsOnArrivalAndRetreatAfterRecovery()
    {
        var cover = new ShelterPlan(ShelterKind.Cover, 0, Settings);
        Assert.Equal(ShelterOrder.Run, cover.Tick(1, JourneyResult.Pending, 20, 2, false));
        Assert.Equal(ShelterOrder.Finished, cover.Tick(3, JourneyResult.Arrived, 20, 2, false));
        Assert.Equal("reached cover", cover.Outcome);

        var retreat = new ShelterPlan(ShelterKind.Retreat, 0, Settings);
        Assert.Equal(ShelterOrder.Recover, retreat.Tick(5, JourneyResult.Arrived, 20, 2, false));
        Assert.Equal(ShelterOrder.Recover, retreat.Tick(15, JourneyResult.Arrived, 20, 2, false));
        Assert.Equal(ShelterOrder.Finished, retreat.Tick(16, JourneyResult.Arrived, 20, 2, true));
        Assert.Equal("recovered", retreat.Outcome);
    }

    [Fact]
    public void ABotThatCannotRunFightsInstead()
    {
        var limping = new ShelterPlan(ShelterKind.Retreat, 0, Settings);
        Assert.Equal(ShelterOrder.Run, limping.Tick(2, JourneyResult.Pending, 2, 18, false));
        Assert.Equal(ShelterOrder.Finished, limping.Tick(3, JourneyResult.Pending, 3, 17, false));
        Assert.Equal("too slow", limping.Outcome);

        var nearlyThere = new ShelterPlan(ShelterKind.Cover, 0, Settings);
        Assert.Equal(ShelterOrder.Run, nearlyThere.Tick(3, JourneyResult.Pending, 3, 2, false));
    }

    [Fact]
    public void NothingLastsForever()
    {
        var run = new ShelterPlan(ShelterKind.Retreat, 0, Settings);
        Assert.Equal(ShelterOrder.Finished, run.Tick(12, JourneyResult.Pending, 20, 2, false));
        var blocked = new ShelterPlan(ShelterKind.Cover, 0, Settings);
        Assert.Equal(ShelterOrder.Finished, blocked.Tick(1, JourneyResult.Stuck, 20, 2, false));
        var heal = new ShelterPlan(ShelterKind.Retreat, 0, Settings);
        heal.Tick(5, JourneyResult.Arrived, 20, 2, false);
        Assert.Equal(ShelterOrder.Finished, heal.Tick(50, JourneyResult.Arrived, 20, 2, false));
    }
}
