using Outrider.Core;
using Xunit;

namespace Outrider.Tests;

public class GoalTests
{
    private static readonly GoalShares Goals = new();

    private static Personality Who(float aggression) => new(PersonalityProfile.Tactical, aggression, 50, 50, 50);

    private static ErrandPlace Place(int id, float x, PlaceKind kind, float weight = 1, bool hot = false) =>
        new(id, $"p{id}", new Vec3(x, 0, 0)) { Kind = kind, Weight = weight, Hot = hot };

    private static double Share(Goal goal, bool group, bool sniper = false)
    {
        int hits = 0;
        for (int i = 0; i < 1000; i++)
        {
            hits += GoalRules.Draw(Goals, group, sniper, (((i * 7) % 1000) / 1000f, i / 1000f)) == goal ? 1 : 0;
        }

        return hits / 1000.0;
    }

    [Fact]
    public void SinglePmcsQuestThenLootAndRarelyHunt()
    {
        Assert.Equal(0.4, Share(Goal.Loot, false), 2);
        Assert.Equal(0.5, Share(Goal.Quest, false), 2);
        Assert.Equal(0.1, Share(Goal.Hunt, false), 2);
        Assert.Equal(0, Share(Goal.Overlook, false));
    }

    [Fact]
    public void GroupsHuntMoreAndSnipersWatch()
    {
        Assert.Equal(0.18, Share(Goal.Hunt, true), 2);
        Assert.InRange(Share(Goal.Overlook, false, sniper: true), 0.35, 0.45);
    }

    [Fact]
    public void SharesOfZeroStillGiveAGoal() => Assert.Equal(Goal.Quest, GoalRules.Draw(new GoalShares(0, 0, 0), true, false, (0.5f, 0.5f)));

    [Fact]
    public void ScavsMostlyGuard()
    {
        var shares = new DutyShares();
        Duty[] drawn = Enumerable.Range(0, 100).Select(i => GoalRules.Draw(shares, i / 100f)).ToArray();
        Assert.Equal(70, drawn.Count(duty => duty == Duty.Guard));
        Assert.Equal(20, drawn.Count(duty => duty == Duty.Roam));
        Assert.Equal(10, drawn.Count(duty => duty == Duty.Move));
    }

    [Fact]
    public void EveryGoalGetsAFittingPlaceOrAnotherGoal()
    {
        ErrandPlace loot = Place(0, 100, PlaceKind.Loot), task = Place(1, 100, PlaceKind.Task), boss = Place(2, 300, PlaceKind.Boss);
        var planner = new ErrandPlanner([loot, task, boss], new ErrandSettings(), () => 0.5f);
        Assert.Equal((boss, Goal.Hunt), planner.Choose(1, default, 0, Goal.Hunt));
        Assert.Equal((task, Goal.Quest), planner.Choose(2, default, 0, Goal.Quest));
        Assert.Equal((task, Goal.Quest), planner.Choose(3, default, 0, Goal.Overlook)); // No high place on this map.
        loot.Gone = task.Gone = boss.Gone = true;
        Assert.Null(planner.Choose(4, default, 0, Goal.Loot));
        var drop = Place(3, 400, PlaceKind.Airdrop);
        planner.Add(drop);
        Assert.Equal((drop, Goal.Hunt), planner.Choose(4, default, 0, Goal.Loot));
    }

    [Fact]
    public void PmcsFromTheEdgeHeadForTheBusyPlaces()
    {
        // The bot stands at 0, the busy middle lies at 700.
        ErrandPlace near = Place(0, 80, PlaceKind.Task), far = Place(1, 650, PlaceKind.Task), rich = Place(2, 700, PlaceKind.Loot, 1, hot: true);
        ErrandPlanner Planner() => new([near, far, rich], new ErrandSettings(), () => 0.5f);
        Assert.Same(near, Planner().Choose(1, default, 0, Goal.Quest)?.Place);
        Assert.Same(far, Planner().Choose(1, default, 0, Goal.Quest, inwards: true)?.Place);
        Assert.Equal(1, Planner().Heat(rich.Position));
        Assert.InRange(Planner().Heat(far.Position), 0.5f, 1);
        Assert.InRange(Planner().Heat(near.Position), 0, 0.05f);
        Assert.Equal(1, new ErrandPlanner([Place(0, 80, PlaceKind.Task)], new ErrandSettings(), () => 0.5f).Heat(default));
    }

    [Fact]
    public void AMapWithOnlyAreasStillKeepsBotsMoving()
    {
        ErrandPlace zone = Place(0, 100, PlaceKind.Zone);
        var planner = new ErrandPlanner([zone], new ErrandSettings(), () => 0.5f);
        Assert.Same(zone, planner.Choose(1, default, 0, Goal.Hunt)?.Place);
    }

    [Fact]
    public void DistantNoisesDoNotStopABot()
    {
        Assert.False(NoiseRules.Matters(Who(90), 60, false));
        Assert.True(NoiseRules.Matters(Who(10), 60, false));
        Assert.True(NoiseRules.Matters(Who(90), 60, true)); // Gunfire counts from farther away,
        Assert.False(NoiseRules.Matters(Who(10), 200, true)); // but not from the other end of the map.
        Assert.InRange(NoiseRules.Patience(Who(100), false, false, true), 10, 10.1);
        Assert.True(NoiseRules.Patience(Who(0), true, false, false) <= 10);
        Assert.InRange(NoiseRules.Patience(Who(0), true, true, true), 34.9, 35.1);
        Assert.Equal(2, NoiseRules.Patience(Who(0), true, true, false));
    }

    [Fact]
    public void SoonAfterOneStopTheNextIsShort()
    {
        Assert.Equal(3, NoiseRules.Settled(15, 20));
        Assert.Equal(2, NoiseRules.Settled(2, 20));
        Assert.Equal(15, NoiseRules.Settled(15, 60));
        Assert.Equal(15, NoiseRules.Settled(15, float.PositiveInfinity));
    }

    [Theory]
    [InlineData(40, 5, false)]
    [InlineData(5, 0, false)]
    [InlineData(5, 4, true)]
    public void OnlyACarThatComesCloseIsFeared(float distance, float speed, bool feared) =>
        Assert.Equal(feared, VehicleRules.ShouldFear(distance, speed));

    [Fact]
    public void ABotInAHurryStopsOnlyForWhatIsClose()
    {
        Assert.False(NoiseRules.MattersInHurry(Who(50), 60, float.PositiveInfinity));
        Assert.True(NoiseRules.MattersInHurry(Who(50), 20, float.PositiveInfinity));
        Assert.False(NoiseRules.MattersInHurry(Who(50), 20, 10));
        Assert.True(NoiseRules.MattersInHurry(Who(50), 8, 10));
        Assert.True(NoiseRules.MattersInHurry(Who(50), 20, 60));
        Assert.True(NoiseRules.Matters(Who(50), 60, false));
    }

    [Fact]
    public void MembersCatchUpUntilTheyAreClose()
    {
        Assert.False(FollowRules.ShouldFollow(false, 20));
        Assert.True(FollowRules.ShouldFollow(false, 30));
        Assert.True(FollowRules.ShouldFollow(true, 20));
        Assert.False(FollowRules.ShouldFollow(true, 8));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 20)]
    [InlineData(2, 40)]
    [InlineData(9, 80)]
    public void MembersThatAreLedAwayAgainStayLonger(int returns, float seconds) => Assert.Equal(seconds, FollowRules.Stay(returns));

    [Fact]
    public void LeadersWaitForMembersButNotForever()
    {
        Assert.False(WaitRules.ShouldWait(false, 50, false, 0));
        Assert.True(WaitRules.ShouldWait(false, 70, false, 0));
        Assert.True(WaitRules.ShouldWait(true, 50, false, 20));
        Assert.False(WaitRules.ShouldWait(true, 20, false, 20));
        Assert.False(WaitRules.ShouldWait(true, 70, false, 60));
        Assert.True(WaitRules.ShouldWait(true, 70, true, 60));
        Assert.False(WaitRules.ShouldWait(true, 70, true, 200));
        Assert.True(WaitRules.ShouldWait(true, 70, true, 10, true));
        Assert.False(WaitRules.ShouldWait(true, 70, true, 30, true));
    }

    [Fact]
    public void LootingTakesLongerForBiggerThings()
    {
        var time = new LootTime();
        Assert.InRange(time.BeforePoint(0) + 3, 5, 5.1); // With the shortest pause of the game itself.
        Assert.InRange(time.BeforePoint(100) + 10, 20, 20.1);
        Assert.Equal(8, time.AtBody(0));
        Assert.Equal(14, time.AtBody(30), 3);
        Assert.Equal(20, time.AtBody(80));
        Assert.False(new LootTime(0).IsOn);
    }

    [Fact]
    public void ABotWaitsOncePerLootPoint()
    {
        var wait = new LootWait();
        Assert.False(wait.Ask(1, 0, () => 1));
        Assert.True(wait.Began);
        Assert.False(wait.Ask(1, 0.5f, () => 1));
        Assert.False(wait.Began);
        Assert.True(wait.Ask(1, 1.1f, () => 1));
        Assert.False(wait.Ask(2, 1.2f, () => 1)); // Another container.
        Assert.False(wait.Ask(2, 9, () => 1)); // It was away, so it begins again.
    }

    [Fact]
    public void RecklessBotsGoToBodiesAtOnce()
    {
        Assert.InRange(LootRules.Wait(Who(80), 1), 1, 3);
        Assert.True(LootRules.Wait(Who(20), 0) > 15);
        Assert.True(LootRules.WantsToCheck(Who(80), false, 0.99f));
        Assert.False(LootRules.WantsToCheck(Who(50), false, 0.6f));
        Assert.False(LootRules.WantsToCheck(Who(50), true, 0.4f));
    }

    [Fact]
    public void VisitorsComeFromTimeToTime()
    {
        var clock = new VisitClock(() => 0.5f);
        Assert.False(clock.IsDue(60));
        Assert.True(clock.IsDue(120));
        clock.Tried(120, false);
        Assert.True(clock.IsDue(150));
        clock.Tried(150, true);
        Assert.False(clock.IsDue(400));
        Assert.True(clock.IsDue(480));
    }

    [Theory]
    [InlineData("Simple Target Extended", true)]
    [InlineData("AdvAssaultTarget", true)]
    [InlineData("LootPatrol", false)]
    [InlineData("MarksmanTarget", false)]
    [InlineData(null, false)]
    public void KnowsTheLayersForNoises(string? layer, bool expected) => Assert.Equal(expected, NativeLayers.IsNoise(layer));
}
