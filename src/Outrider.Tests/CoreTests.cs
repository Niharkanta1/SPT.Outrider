using Outrider.Core;
using Xunit;

namespace Outrider.Tests;

public class RaidRoleTests
{
    [Theory]
    [InlineData(false, null, null, null, RaidRole.Solo)]
    [InlineData(true, true, false, false, RaidRole.Client)]
    [InlineData(true, false, true, false, RaidRole.Host)]
    [InlineData(true, false, true, true, RaidRole.Headless)]
    [InlineData(true, false, false, false, RaidRole.Solo)]
    [InlineData(true, null, true, false, RaidRole.Unknown)]
    public void Resolves(bool fika, bool? client, bool? server, bool? headless, RaidRole expected) =>
        Assert.Equal(expected, RaidRoleRules.Resolve(fika, client, server, headless));

    [Fact]
    public void ClientAndUnknownStayIdle()
    {
        Assert.False(RaidRole.Client.RunsAi());
        Assert.False(RaidRole.Unknown.RunsAi());
        Assert.True(RaidRole.Headless.RunsAi());
    }
}

public class SampleStatsTests
{
    [Fact]
    public void EmptyIsZero()
    {
        var stats = new SampleStats(4);
        Assert.Equal(0, stats.Average);
        Assert.Equal(0, stats.Percentile(0.95));
    }

    [Fact]
    public void PercentileUsesOnlyTheRecentWindow()
    {
        var stats = new SampleStats(4);
        foreach (double value in new double[] { 100, 1, 2, 3, 4 })
        {
            stats.Add(value);
        }

        Assert.Equal(5, stats.Count);
        Assert.Equal(100, stats.Max);
        Assert.Equal(22, stats.Average);
        Assert.Equal(4, stats.Percentile(1));
        Assert.Equal(2, stats.Percentile(0.5));
    }
}

public class PatchAuditTests
{
    private static readonly MethodFacts Good = new(true, true, 0, false, 0, 0, null);

    [Fact]
    public void AcceptsPlainMethod() => Assert.Equal(AuditVerdict.Ok, PatchAudit.Judge(Good).Verdict);

    [Fact]
    public void RejectsMissingChangedAndShared()
    {
        Assert.Equal(AuditVerdict.Rejected, PatchAudit.Judge(Good with { Found = false }).Verdict);
        Assert.Equal(AuditVerdict.Rejected, PatchAudit.Judge(Good with { SignatureMatches = false }).Verdict);
        Assert.Equal(AuditVerdict.Rejected, PatchAudit.Judge(Good with { SharedBodyCount = 10736 }).Verdict);
    }

    [Fact]
    public void SeparatesPartialFromFullInlining()
    {
        Assert.Equal(AuditVerdict.Rejected, PatchAudit.Judge(Good with { Inlined = true }).Verdict);
        Assert.Equal(AuditVerdict.Warning, PatchAudit.Judge(Good with { Inlined = true, InlinedCallers = 1, DirectCalls = 19 }).Verdict);
        Assert.Equal(AuditVerdict.Rejected, PatchAudit.Judge(Good with { Inlined = true, DirectCalls = 5, ForwardsTo = "X.Y()" }).Verdict);
    }

    [Fact]
    public void TargetIdsAreUnique() =>
        Assert.Equal(PatchTargets.All.Count, PatchTargets.All.Select(t => t.Id).Distinct().Count());
}

public class TakeoverSessionTests
{
    private static readonly Vec3 Goal = new(10, 0, 0);

    private static TakeoverSession New() => new(1, default, Goal, 0, TakeoverSettings.Default);

    private static TakeoverObservation At(float time, float x, long updates = 0, string? decision = null, bool alive = true, bool enemy = false) =>
        new(time, new Vec3(x, 0, 0), alive, enemy, updates, decision);

    [Fact]
    public void ArrivesThenReleasesCleanly()
    {
        TakeoverSession session = New();
        session.Tick(At(1, 5));
        Assert.True(session.HoldsBot);
        session.Tick(At(2, 9));
        Assert.Equal(MoveResult.Arrived, session.Move);
        Assert.False(session.HoldsBot);
        session.Tick(At(3, 9, 5, "patrol"));
        session.Tick(At(48, 14, 500, "patrol"));
        Assert.Equal(ReleaseResult.Clean, session.Release);
    }

    [Fact]
    public void ReleaseFailsWhenNativeBrainStaysSilent()
    {
        TakeoverSession session = New();
        session.Tick(At(1, 9));
        session.Tick(At(47, 14));
        Assert.Equal(ReleaseResult.Failed, session.Release);
    }

    [Fact]
    public void MotionlessBotNeedsReview()
    {
        TakeoverSession session = New();
        session.Tick(At(1, 9));
        session.Tick(At(47, 9, 500, "holdPosition"));
        Assert.Equal(ReleaseResult.Review, session.Release);
    }

    [Fact]
    public void StallsWithoutProgress()
    {
        TakeoverSession session = New();
        session.Tick(At(3, 1));
        session.Tick(At(8, 1.1f));
        Assert.True(session.HoldsBot);
        session.Tick(At(9, 1.1f));
        Assert.Equal(MoveResult.Stalled, session.Move);
    }

    [Fact]
    public void TimesOutEvenWithProgress()
    {
        TakeoverSession session = New();
        for (int i = 1; i <= 40; i++)
        {
            session.Tick(At(i, -i));
        }

        Assert.Equal(MoveResult.TimedOut, session.Move);
    }

    [Fact]
    public void EnemyInterruptsAndDeathEnds()
    {
        TakeoverSession interrupted = New();
        interrupted.Tick(At(1, 1, enemy: true));
        Assert.Equal(MoveResult.Interrupted, interrupted.Move);
        Assert.False(interrupted.HoldsBot);

        TakeoverSession dead = New();
        dead.Tick(At(1, 1, alive: false) with { Dead = true });
        dead.BotLost(LostReason.Removed, 5);
        Assert.Equal(LostReason.Died, dead.Lost);
        Assert.Equal(1, dead.LostTime);
        Assert.Equal(ReleaseResult.BotLost, dead.Release);
        Assert.Equal(TakeoverPhase.Finished, dead.Phase);
    }
}

public class NativeWishLogTests
{
    [Fact]
    public void CountsASwitchOncePerTakeover()
    {
        var log = new NativeWishLog();
        log.Add(0, "Patrol", "Patrol", 10);
        log.Add(0, "Patrol", "Grenade", 90);
        log.Add(0, "Patrol", "Grenade", 90);
        log.Add(1, "Patrol", "Grenade", 90);
        log.Add(1, "Patrol", null, 0);

        NativeWishLog.Entry first = log.Entries.First();
        Assert.Equal("Grenade", first.Name);
        Assert.Equal(3, first.Samples);
        Assert.Equal(2, first.Changes);
        Assert.Equal(5, log.Samples);
        Assert.Equal(2, log.Entries.Sum(entry => entry.Changes));
    }
}
