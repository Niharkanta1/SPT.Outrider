using Outrider.Core;
using Outrider.Core.Recording;
using Xunit;

namespace Outrider.Tests;

public class KnowledgeStatsTests
{
    private static KnowledgeRecord Sample(float time, float real, float believed, string sight = "NotVisible", float sinceGroup = 5, bool seen = true) =>
        new(time, 1, 2, true, sight, seen, sinceGroup, sinceGroup, new Vec3(believed, 0, 0), new Vec3(real, 0, 0), "search");

    private static KnowledgeStats Of(params KnowledgeRecord[] samples)
    {
        var stats = new KnowledgeStats();
        foreach (KnowledgeRecord sample in samples)
        {
            stats.Add(sample);
        }

        return stats;
    }

    [Fact]
    public void ABotThatRemembersTheLastPlaceIsFair()
    {
        KnowledgeStats stats = Of(Sample(1, 0, 0, "Visible", 0), Sample(4, 1, 0), Sample(5, 10, 0), Sample(6, 20, 0));
        Assert.Equal((1, 3, 2, 0), (stats.Seeing, stats.NobodySees, stats.MovedUnseen, stats.KnownAnyway));
        Assert.Equal(15, stats.AverageError, 1);
    }

    [Fact]
    public void ABotThatFollowsAHiddenTargetIsCaught() =>
        Assert.Equal(2, Of(Sample(4, 0, 0), Sample(5, 10, 10), Sample(6, 20, 19)).KnownAnyway);

    [Fact]
    public void ATargetThatStaysPutProvesNothing() =>
        Assert.Equal(0, Of(Sample(4, 0, 0), Sample(5, 2, 1), Sample(6, 3, 3)).MovedUnseen);

    [Fact]
    public void AReportFromTheGroupStartsOver()
    {
        KnowledgeStats stats = Of(Sample(4, 0, 0), Sample(5, 10, 10, sinceGroup: 0.5f), Sample(8, 12, 10, seen: false));
        Assert.Equal((1, 0, 1), (stats.GroupSees, stats.MovedUnseen, stats.NeverSeenItself));
    }

    [Fact]
    public void AnotherFightLaterStartsOver() => Assert.Equal(0, Of(Sample(4, 0, 0), Sample(100, 50, 50)).MovedUnseen);
}
