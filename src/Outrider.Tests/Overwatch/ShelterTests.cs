using Outrider.Core;
using Xunit;

namespace Outrider.Tests;

public class ShelterTests
{
    private static readonly ShelterSettings Settings = new();

    private static Danger Shot(float courage = 0.03f, string? decision = "shootFromPlace") =>
        new(courage, 1, false, 0.9f, false, false, true, 40, decision);

    [Fact]
    public void ABotShotInTheOpenTakesCover() => Assert.Equal(ShelterKind.Cover, ShelterRules.Choose(Shot(), Settings));

    [Fact]
    public void ABoldBotStandsUntilItIsHit()
    {
        Assert.Equal(ShelterKind.None, ShelterRules.Choose(Shot(0.94f), Settings));
        Assert.Equal(ShelterKind.Cover, ShelterRules.Choose(Shot(0.94f) with { JustHit = true }, Settings));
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
    public void ABotDoesNotTreatItselfInCoverThatHidesNothing()
    {
        Danger healing = Shot(decision: "heal") with { InCover = true };
        Assert.Equal(ShelterKind.None, ShelterRules.Choose(healing, Settings));
        Assert.Equal(ShelterKind.Cover, ShelterRules.Choose(healing with { InCover = false }, Settings));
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
        Assert.Null(Score(5, 0));
        Assert.Null(Score(-1, 0));
        Assert.Null(Score(-40, 0));
        Assert.True(Score(-6, 0) < Score(-20, 0)); // The nearest wall wins.
    }

    [Fact]
    public void ABotThatStopsJustBeforeItsWallRecoversThere()
    {
        var plan = new ShelterPlan(ShelterKind.Retreat, 0, Settings);
        Assert.Equal(ShelterOrder.Run, plan.Tick(1, JourneyResult.Pending, 5, 10, false));
        Assert.Equal(ShelterOrder.Run, plan.Tick(2, JourneyResult.Pending, 13, 2, false));
        Assert.Equal(ShelterOrder.Run, plan.Tick(2.5f, JourneyResult.Pending, 13, 2, false));
        Assert.Equal(ShelterOrder.Recover, plan.Tick(3.1f, JourneyResult.Pending, 13, 2, false));
        Assert.Equal(2, plan.StoppedShort);
    }

    [Theory]
    [InlineData(false, ShelterOrder.Recover)]
    [InlineData(true, ShelterOrder.Run)]
    public void ABotThatStopsFarFromItsWallRecoversOnlyWhenHidden(bool seen, ShelterOrder expected)
    {
        var plan = new ShelterPlan(ShelterKind.Retreat, 0, Settings);
        plan.Exposure(1, seen, 100);
        plan.Tick(1, JourneyResult.Pending, 8, 6, false);
        Assert.Equal(expected, plan.Tick(4, JourneyResult.Pending, 8, 6, false));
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
        Assert.Equal(ShelterOrder.Finished, limping.Tick(4, JourneyResult.Pending, 3, 17, false));
        Assert.Equal("too slow", limping.Outcome);

        var nearlyThere = new ShelterPlan(ShelterKind.Cover, 0, Settings);
        Assert.Equal(ShelterOrder.Run, nearlyThere.Tick(3, JourneyResult.Pending, 3, 2, false));
    }

    [Fact]
    public void OnlyACancelledTreatmentThatGoesOnIsStuck()
    {
        var watch = new StuckWatch(StuckWatch.CancelPatience);
        Assert.False(watch.IsStuck(1, true, 10));
        Assert.False(watch.IsStuck(1, true, 11));
        Assert.False(watch.IsStuck(1, false, 11.5f)); // It ended by itself.
        Assert.False(watch.IsStuck(1, true, 20));
        Assert.False(watch.IsStuck(2, true, 21.5f));
        Assert.True(watch.IsStuck(1, true, 22));
        Assert.False(watch.IsStuck(1, true, 23)); // Tried once, now waits again.
        Assert.True(watch.IsStuck(1, true, 25));
    }

    [Fact]
    public void FirstAidThatWorksIsNeverCutShort()
    {
        var watch = new StuckWatch(StuckWatch.FirstAidPatience);
        for (float time = 0; time <= 7; time++)
        {
            Assert.False(watch.IsStuck(1, true, time));
        }

        Assert.False(watch.IsStuck(1, false, 8)); // The game's pause between two of them.
        Assert.False(watch.IsStuck(1, true, 12));
        Assert.True(watch.IsStuck(1, true, 21));
    }

    [Fact]
    public void SurgeryThatWorksIsNeverCutShort()
    {
        var watch = new StuckWatch(StuckWatch.SurgeryPatience);
        for (float time = 0; time <= 22; time++)
        {
            Assert.False(watch.IsStuck(1, true, time));
        }

        Assert.True(watch.IsStuck(1, true, 24));
    }

    [Theory]
    [InlineData(null, true)] // Surgery, or nothing at all.
    [InlineData(5f, true)]
    [InlineData(30f, false)]
    public void ATimerOnlyEndsItsOwnFirstAid(float? running, bool forgotten) => Assert.Equal(forgotten, HealRules.IsForgottenTimer(running));

    [Fact]
    public void FirstAidWaitsLongerAfterAWholeSurgery()
    {
        Assert.True(HealRules.PauseAfterSurgery(18.8f) > 4.5f);
        Assert.True(HealRules.PauseAfterSurgery(3) < 2);
    }

    [Fact]
    public void SurgeryWaitsUntilTheWeaponIsBack()
    {
        var hands = new HandsWatch();
        Assert.False(hands.See(true, false, 0)); // First aid.
        Assert.False(hands.See(false, false, 6)); // It just ended.
        Assert.False(hands.See(false, true, 7));
        Assert.True(hands.See(false, true, 8.5f));
        Assert.False(hands.See(true, false, 9));
        Assert.False(hands.See(false, false, 10));
        Assert.True(hands.See(false, false, 18)); // No weapon at all.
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
        Assert.Equal(ShelterOrder.Recover, heal.Tick(50, JourneyResult.Arrived, 20, 2, false)); // Surgery alone takes 33 s.
        Assert.Equal(ShelterOrder.Finished, heal.Tick(95, JourneyResult.Arrived, 20, 2, false));
    }

    [Fact]
    public void AShelterCountsAsFoundOnlyAfterTheBotHadTimeToDuck()
    {
        var plan = new ShelterPlan(ShelterKind.Retreat, 0, new ShelterSettings());
        Assert.Null(plan.Exposure(1, true, 0));
        plan.Tick(4, JourneyResult.Arrived, 20, 0, false);
        Assert.Null(plan.Exposure(5, true, 9));
        Assert.Null(plan.Exposure(4.1f, false, 0.3f));
        Assert.Equal("hit in shelter", plan.Exposure(6, false, 0.3f));
        Assert.Equal("found by the enemy", plan.Exposure(7.1f, true, 9));
    }

    [Theory]
    [InlineData(5, 40, true)]
    [InlineData(30, 40, false)]
    [InlineData(5, 200, false)]
    public void OtherEnemiesCountWhileTheirPlaceIsFreshAndNear(float sinceSeen, float distance, bool counts) =>
        Assert.Equal(counts, ShelterRules.AlsoThreatens(sinceSeen, distance));

    [Fact]
    public void AHurtBotThatIsFoundMovesOnButNotForeverAndNotInFrontOfTheEnemy()
    {
        Assert.True(ShelterRules.MovesOn(ShelterKind.Retreat, 0, 30, Settings));
        Assert.False(ShelterRules.MovesOn(ShelterKind.Retreat, 2, 30, Settings));
        Assert.False(ShelterRules.MovesOn(ShelterKind.Retreat, 0, 5, Settings));
        Assert.False(ShelterRules.MovesOn(ShelterKind.Cover, 0, 30, Settings));
    }

    [Fact]
    public void APlaceMustNotBeNextToAnotherEnemy()
    {
        Assert.False(ShelterRules.IsClearOf(default, [new Vec3(50, 0, 0), new Vec3(5, 0, 0)], Settings));
        Assert.True(ShelterRules.IsClearOf(default, [new Vec3(50, 0, 0)], Settings));
        Assert.True(ShelterRules.IsClearOf(default, [], Settings));
    }

    [Fact]
    public void AFarEnemyMayStepAsideFurtherButNotWithoutEnd()
    {
        Assert.Equal(2, ShelterRules.StepAside(20), 3);
        Assert.Equal(6, ShelterRules.StepAside(120), 3);
    }

    [Theory]
    [InlineData(20, 20, true)]
    [InlineData(2, 20, false)]
    [InlineData(20, 2, false)]
    public void CalmBotsTreatWoundsOnceItIsQuiet(float sinceHit, float sinceEnemy, bool starts) =>
        Assert.Equal(starts, TendRules.IsQuiet(sinceHit, sinceEnemy));

    [Theory]
    [InlineData(14, 9999, false)]
    [InlineData(15, 9999, true)]
    [InlineData(2, 30, true)]
    public void HealingThatDoesNotBeginIsNoticed(float idle, float sinceStall, bool stalled) => Assert.Equal(stalled, TendRules.HasStalled(idle, sinceStall));

    [Fact]
    public void AnInterruptedTreatmentIsTriedAgainSoon()
    {
        Assert.True(TendRules.PauseAfter("met an enemy", false) < 10);
        Assert.True(TendRules.PauseAfter("no longer requested", false) < 10);
        Assert.True(TendRules.PauseAfter("native AvoidDanger", false) < 10);
        Assert.True(TendRules.PauseAfter("took too long", false) > 60);
        Assert.InRange(TendRules.PauseAfter("done", true), 10, 60);
        Assert.True(TendRules.PauseAfter("done", false, 2) > TendRules.PauseAfter("done", false, 1));
        Assert.Equal(TendRules.PauseAfter("done", false, 9), TendRules.PauseAfter("done", false, 99)); // It has a limit.
    }
}
