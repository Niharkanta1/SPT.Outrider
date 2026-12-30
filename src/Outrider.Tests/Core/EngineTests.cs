using Outrider.Core;
using Xunit;

namespace Outrider.Tests;

internal static class Make
{
    public static BotSnapshot Bot(int id = 1, float time = 0, float distance = 100, bool enemy = false) =>
        new(time, id, default, distance, enemy, false, false, false, false, "PatrolAssault", 2, "goToPoint", null, 0);

    public static ActivityRequest Loot => new(ModuleId.Magpie, Activity.Looting, "loot");

    public static ActivityRequest Quest => new(ModuleId.Errand, Activity.Objective, "objective");

    public static ActivityRequest Fight => new(ModuleId.Overwatch, Activity.Combat, "fight");
}

public class TierTests
{
    private static readonly EngineSettings Settings = new();

    [Theory]
    [InlineData(100, true, BotTier.High)]
    [InlineData(300, true, BotTier.Medium)]
    [InlineData(100, false, BotTier.Medium)]
    [InlineData(300, false, BotTier.Low)]
    [InlineData(500, false, BotTier.Dormant)]
    [InlineData(BotSnapshot.NoPlayer, false, BotTier.Dormant)]
    public void DependsOnDistanceAndFighting(float distance, bool enemy, BotTier expected) =>
        Assert.Equal(expected, TierRules.Choose(BotTier.High, Make.Bot(distance: distance, enemy: enemy), Settings));

    [Fact]
    public void SlowsDownOnlyWhenClearlyPastTheLimit()
    {
        Assert.Equal(BotTier.Medium, TierRules.Choose(BotTier.Medium, Make.Bot(distance: 210), Settings));
        Assert.Equal(BotTier.Low, TierRules.Choose(BotTier.Medium, Make.Bot(distance: 216), Settings));
        Assert.Equal(BotTier.Low, TierRules.Choose(BotTier.Low, Make.Bot(distance: 210), Settings));
        Assert.Equal(BotTier.Medium, TierRules.Choose(BotTier.Low, Make.Bot(distance: 199), Settings));
    }
}

public class GoingHomeTests
{
    [Fact]
    public void Only_a_fight_and_the_way_home_go_on_with_an_enemy()
    {
        var engine = new DecisionEngine(new EngineSettings());
        BotSnapshot bot = Make.Bot(enemy: true);
        ActivityRequest home = new(ModuleId.Errand, Activity.Extraction, "leave");
        Assert.Null(engine.Evaluate(new BotMind(), bot, [Make.Quest]).Lease);
        Assert.Equal(ModuleId.Errand, engine.Evaluate(new BotMind(), bot, [home]).Lease?.Owner);
        Assert.Equal(ModuleId.Overwatch, engine.Evaluate(new BotMind(), bot, [home, Make.Fight]).Lease?.Owner);
    }
}

public class SchedulerTests
{
    [Fact]
    public void NeverExceedsTheFrameLimitAndReachesEveryBot()
    {
        var scheduler = new BotScheduler();
        for (int id = 0; id < 40; id++)
        {
            scheduler.Add(id, 0, 0.5f);
        }

        var seen = new HashSet<int>();
        var due = new int[4];
        for (int frame = 0; frame < 60; frame++)
        {
            int count = scheduler.Collect(frame / 60f, due);
            Assert.InRange(count, 0, 4);
            seen.UnionWith(due[..count]);
        }

        Assert.Equal(40, seen.Count);
    }

    [Fact]
    public void KeepsTheRequestedRate()
    {
        var scheduler = new BotScheduler();
        scheduler.Add(1, 0, 0.5f);
        var due = new int[4];
        int runs = 0;
        for (int frame = 0; frame < 600; frame++)
        {
            runs += scheduler.Collect(frame / 60f, due);
        }

        Assert.InRange(runs, 18, 21);
    }

    [Fact]
    public void ReportsBacklogAfterAStall()
    {
        var scheduler = new BotScheduler();
        for (int id = 0; id < 10; id++)
        {
            scheduler.Add(id, 0, 0.5f);
        }

        Assert.Equal(4, scheduler.Collect(10, new int[4]));
        Assert.Equal(6, scheduler.Backlog);
        scheduler.Collect(10, new int[20]);
        Assert.Equal(0, scheduler.Backlog);
        Assert.Equal(6, scheduler.MaxBacklog);
    }

    [Fact]
    public void FasterRateAppliesAtOnceAndRemovedBotsStop()
    {
        var scheduler = new BotScheduler();
        var due = new int[4];
        scheduler.Add(1, 0, 5);
        Assert.Equal(1, scheduler.Collect(0, due));
        scheduler.SetInterval(1, 0.1f, 1);
        Assert.Equal(1, scheduler.Collect(1.11f, due));
        scheduler.Remove(1);
        Assert.Equal(0, scheduler.Collect(100, due));
    }
}

public class DecisionEngineTests
{
    private readonly DecisionEngine _engine = new(new EngineSettings());
    private readonly BotMind _mind = new();

    private Evaluation Run(BotSnapshot bot, params ActivityRequest[] requests) => _engine.Evaluate(_mind, bot, requests);

    [Fact]
    public void WithoutRequestsTheNativeBrainKeepsTheBot()
    {
        Assert.Equal(LeaseChange.None, Run(Make.Bot()).Change);
        Assert.Null(_mind.Lease);
    }

    [Fact]
    public void LeaseLastsOnlyWhileItIsRequested()
    {
        Evaluation granted = Run(Make.Bot(), Make.Loot);
        Assert.Equal(LeaseChange.Grant, granted.Change);
        Assert.Equal("PatrolAssault", granted.Lease!.LayerBefore);
        Assert.Equal(LeaseChange.None, Run(Make.Bot(), Make.Loot).Change);
        Assert.Equal(LeaseChange.Release, Run(Make.Bot()).Change);
        Assert.Null(_mind.Lease);
    }

    [Fact]
    public void MoreUrgentActivityTakesOver()
    {
        Run(Make.Bot(), Make.Quest);
        Evaluation result = Run(Make.Bot(), Make.Quest, Make.Loot);
        Assert.Equal(LeaseChange.Transfer, result.Change);
        Assert.Equal(ModuleId.Magpie, result.Lease!.Owner);
        Assert.Equal(LeaseChange.None, Run(Make.Bot(), Make.Quest, Make.Loot).Change);
    }

    [Fact]
    public void EqualActivitiesDoNotSwapOwners()
    {
        var other = new ActivityRequest(ModuleId.Developer, Activity.Objective, "test");
        Run(Make.Bot(), other);
        Assert.Equal(LeaseChange.None, Run(Make.Bot(), Make.Quest, other).Change);
        Assert.Equal(LeaseChange.None, Run(Make.Bot(), other, Make.Quest).Change);
        Assert.Equal(ModuleId.Developer, _mind.Lease!.Owner);
    }

    [Fact]
    public void ProtectedBotsAreNeverTaken()
    {
        Assert.Equal(LeaseChange.None, Run(Make.Bot() with { Protected = true }, Make.Fight).Change);
        Assert.Null(_mind.Lease);
    }

    [Fact]
    public void ProtectedBotsAreTakenOnlyForADuelWithAnEnemy()
    {
        ActivityRequest duel = Make.Fight with { Duel = true };
        Assert.Equal(LeaseChange.None, Run(Make.Bot() with { Protected = true }, duel).Change);
        Assert.Equal(LeaseChange.Grant, Run(Make.Bot(enemy: true) with { Protected = true }, duel).Change);
        Assert.Equal(LeaseChange.Release, Run(Make.Bot() with { Protected = true }, duel).Change);
    }

    [Fact]
    public void AnEnemyEndsEverythingExceptCombat()
    {
        Run(Make.Bot(), Make.Loot);
        Assert.Equal(LeaseChange.Release, Run(Make.Bot(enemy: true), Make.Loot).Change);
        Assert.Equal(LeaseChange.Grant, Run(Make.Bot(enemy: true), Make.Loot, Make.Fight).Change);
        Assert.Equal(ModuleId.Overwatch, _mind.Lease!.Owner);
    }

    [Fact]
    public void OnlyAMoreUrgentNativeBehaviourTakesTheBotBack()
    {
        Run(Make.Bot(), Make.Loot);
        Assert.Equal(LeaseChange.None, Run(Make.Bot() with { NativeWish = "Other", NativeWishPriority = 2 }, Make.Loot).Change);
        Evaluation result = Run(Make.Bot() with { NativeWish = "AvoidDanger", NativeWishPriority = 80 }, Make.Loot);
        Assert.Equal(LeaseChange.Release, result.Change);
        Assert.Equal("native AvoidDanger", result.Reason);
    }
}

public class ModuleSetTests
{
    [Fact]
    public void EveryCombinationNeedsOnlyItsOwnPatches()
    {
        ModuleId[] all = Enum.GetValues<ModuleId>();
        for (int bits = 0; bits < 1 << all.Length; bits++)
        {
            var set = new ModuleSet(bits);
            ModuleSet rebuilt = all.Aggregate(new ModuleSet((1 << all.Length) - 1), (acc, id) => acc.With(id, set.Has(id)));
            Assert.Equal(set, rebuilt);

            bool controls = set.Has(ModuleId.Overwatch) || set.Has(ModuleId.Magpie) || set.Has(ModuleId.Errand) || set.Has(ModuleId.Developer);
            Assert.Equal(controls, set.ControlsBots);
            Assert.Equal(controls || set.Has(ModuleId.Trailhead), PatchTargets.BrainUpdate.NeededBy(set));
            Assert.Equal(set.Has(ModuleId.Trailhead) || set.Has(ModuleId.Blackbox), PatchTargets.FindPath.NeededBy(set));
            Assert.True(PatchTargets.BotActivate.NeededBy(set));
        }
    }

    [Fact]
    public void NamesTheEmptySet() => Assert.Equal("Core only", default(ModuleSet).ToString());
}

public class BotTypeTests
{
    [Theory]
    [InlineData("bossKilla", true)]
    [InlineData("followerBully", true)]
    [InlineData("sectantPriest", true)]
    [InlineData("marksman", true)]
    [InlineData("assault", false)]
    [InlineData("pmcBot", false)]
    [InlineData("exUsec", false)]
    public void ProtectsScriptedBots(string type, bool expected) => Assert.Equal(expected, BotTypes.IsProtected(type));
}
