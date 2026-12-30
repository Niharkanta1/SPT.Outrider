using Outrider.Core;
using Xunit;

namespace Outrider.Tests;

public sealed class PaceTests
{
    /// <param name="drain">Stamina that a second of running takes; walking gives back 0.03.</param>
    private static (float Share, float Lowest) Travel(int share, float drain, bool keepsUp = false)
    {
        var pace = new Pace(new PaceSettings(share), new Random(3).NextSingle);
        (float stamina, float lowest, int runs) = (1, 1, 0);
        const int ticks = 12000;
        for (int i = 0; i < ticks; i++)
        {
            bool running = pace.Tick(i * 0.1f, stamina, 200, keepsUp);
            runs += running ? 1 : 0;
            stamina = Math.Clamp(stamina + (running ? -drain : 0.03f) * 0.1f, 0, 1);
            lowest = Math.Min(lowest, stamina);
        }

        return (runs / (float)ticks, lowest);
    }

    [Theory]
    [InlineData(50)]
    [InlineData(40)]
    [InlineData(20)]
    public void WithEnoughStaminaItRunsForItsShare(int share) => Assert.InRange(Travel(share, 0.01f).Share, (share - 3) / 100f, (share + 3) / 100f);

    [Fact]
    public void AHeavyBotRunsLessAndKeepsAReserve()
    {
        (float share, float lowest) = Travel(50, 0.1f);
        Assert.InRange(share, 0.1f, 0.4f);
        Assert.True(lowest > 0.25f);
    }

    [Fact]
    public void WhoKeepsUpWithItsLeaderRunsAsLongAsItCan()
    {
        Assert.True(Travel(50, 0.01f, keepsUp: true).Share > 0.65f);
        Assert.True(Travel(50, 0.1f, keepsUp: true).Lowest > 0.25f);
    }

    [Fact]
    public void ItWalksTheLastMetresAndNeverRunsWhenSwitchedOff()
    {
        var pace = new Pace(new PaceSettings(), () => 0.5f);
        Assert.True(pace.Tick(0, 1, 100, false));
        Assert.False(pace.Tick(0.1f, 1, 8, false));
        Assert.Equal(0, Travel(0, 0.01f).Share);
    }

    [Fact]
    public void AFightInBetweenDoesNotCountAsARun()
    {
        var pace = new Pace(new PaceSettings(), () => 0);
        Assert.True(pace.Tick(0, 1, 100, false));
        bool[] after = Enumerable.Range(0, 90).Select(i => pace.Tick(300 + (i * 0.1f), 1, 100, false)).ToArray();

        // Five seconds of running, then a walk of the same length, not one of five minutes or none.
        Assert.InRange(after.TakeWhile(running => running).Count(), 48, 52);
        Assert.All(after.Skip(53), Assert.False);
        Assert.True(pace.Tick(301 + 9.9f, 1, 100, false));
    }
}
