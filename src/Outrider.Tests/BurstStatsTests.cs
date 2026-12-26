using Outrider.Core;
using Xunit;

namespace Outrider.Tests;

public class BurstStatsTests
{
    [Fact]
    public void TellsRecoveredFromCutShort()
    {
        var stats = new BurstStats();
        stats.Searched(1, false, 2);
        stats.Searched(1, true, 5);
        stats.Searched(2, false, 9);
        stats.Skipped(2);
        stats.Searched(3, true, 1);
        stats.Skipped(4);
        stats.EndFrame();
        stats.Searched(1, true, 1);
        stats.EndFrame();
        Assert.Equal(3, stats.Total);
        Assert.Equal(1, stats.Recovered);
        Assert.Equal(1, stats.CutShort);
        Assert.Equal(2, stats.MostLostBeforeSuccess);
    }
}
