using Outrider.Core;
using Xunit;

namespace Outrider.Tests;

public class SensesTests
{
    private static readonly SenseSettings Usual = new();

    [Fact]
    public void GuardsHearAsWellAsElitesShould()
    {
        Assert.Equal(2, 0.85f * SenseRules.Hearing(BotGroup.Other, true, false, 0.85f, Usual), 3);
        Assert.Equal(1, SenseRules.Hearing(BotGroup.Other, true, false, 4.8f, Usual)); // A boss keeps what the game gave him.
    }

    [Fact]
    public void AHeadsetHelpsPmcsOnly()
    {
        float without = SenseRules.Hearing(BotGroup.Pmc, false, false, 0.85f, Usual);
        Assert.True(without > 1);
        Assert.True(SenseRules.Hearing(BotGroup.Pmc, false, true, 0.85f, Usual) > without * 1.3f);
        Assert.Equal(SenseRules.Hearing(BotGroup.Scav, false, false, 0.8f, Usual), SenseRules.Hearing(BotGroup.Scav, false, true, 0.8f, Usual));
    }

    [Fact]
    public void HearingHasACeilingAndNeverGetsWorse()
    {
        foreach (float own in new[] { 0f, 0.5f, 0.85f, 1.85f, 2.4f, 2.9f, 10.9f })
        {
            float factor = SenseRules.Hearing(BotGroup.Pmc, false, true, own, Usual);
            Assert.True(factor >= 1);
            Assert.True(own * factor <= Math.Max(own, 2.501f));
        }
    }

    [Fact]
    public void StrongerScopesSeeFartherUpToALimit()
    {
        float Sight(float zoom) => SenseRules.Sight(BotGroup.Pmc, false, zoom, Usual);
        Assert.Equal(1, Sight(0));
        Assert.Equal(1, Sight(1));
        Assert.Equal(1.5f, Sight(4), 3);
        Assert.True(Sight(8) > Sight(4));
        Assert.Equal(Sight(40), Sight(25));
        Assert.Equal(1, SenseRules.Sight(BotGroup.Scav, false, 4, Usual));
    }

    [Fact]
    public void ZeroPercentLeavesTheGameAlone()
    {
        var off = new SenseSettings(0, 0);
        Assert.Equal(1, SenseRules.Hearing(BotGroup.Pmc, false, true, 0.85f, off));
        Assert.Equal(1, SenseRules.Sight(BotGroup.Pmc, false, 8, off));
    }
}
