using Outrider.Core;
using Xunit;

namespace Outrider.Tests;

public class WoundTests
{
    [Theory]
    [InlineData(0.85f, 0.9f, false, true)]
    [InlineData(0.5f, 0.4f, false, true)]
    [InlineData(0.9f, 1, true, false)]
    [InlineData(0.45f, 1, false, false)]
    [InlineData(0.9f, 0.3f, false, false)]
    public void Only_light_wounds_wait(float health, float vital, bool heavy, bool waits) =>
        Assert.Equal(waits, WoundRules.CanWait(new WoundState(health, vital, heavy)));

    [Theory]
    [InlineData(2, 15, 999, 1000, false, true)] // Customs, 2026-12-30: 2 s after the last sight of an enemy the bot had none any more, and operated.
    [InlineData(30, 15, 999, 1000, false, true)]
    [InlineData(40, 15, 999, 1000, false, false)]
    [InlineData(5, 200, 999, 200, false, false)]
    [InlineData(300, 90, 999, 90, true, true)]
    [InlineData(300, 90, 5, 1000, false, true)] // Others shoot close by.
    [InlineData(300, 90, 999, 12, false, true)] // It is just behind the wall.
    public void Surgery_waits_until_the_fight_is_over(float sinceFight, float fightDistance, float sinceShots, float enemy, bool underFire, bool waits) =>
        Assert.Equal(waits, WoundRules.IsTooCloseForSurgery(sinceFight, fightDistance, sinceShots, enemy, underFire));

    [Fact]
    public void An_injector_is_for_serious_wounds_in_a_quiet_moment()
    {
        Assert.True(WoundRules.WantsInjector(0.9f, true, 3));
        Assert.True(WoundRules.WantsInjector(0.5f, false, 3));
        Assert.False(WoundRules.WantsInjector(0.8f, false, 3));
        Assert.False(WoundRules.WantsInjector(0.3f, true, 0.5f));
    }

    [Theory]
    [InlineData(true, 5, true)]
    [InlineData(true, 16, false)] // Nearly done.
    [InlineData(false, 5, false)]
    public void Surgery_is_broken_off_when_a_fight_comes(bool danger, float running, bool stops) =>
        Assert.Equal(stops, WoundRules.ShouldStopSurgery(danger, running));

    [Fact]
    public void A_treatment_is_stopped_early_or_not_at_all()
    {
        var light = new WoundState(0.85f, 1, false);
        Assert.True(WoundRules.ShouldStop(light, 1));
        Assert.False(WoundRules.ShouldStop(light, 5));
        Assert.False(WoundRules.ShouldStop(light with { HeavyBleeding = true }, 1));
    }
}
