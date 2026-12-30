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
    [InlineData(5, 15, false, true)]
    [InlineData(25, 15, false, false)]
    [InlineData(5, 90, false, false)]
    [InlineData(300, 90, true, true)]
    public void Surgery_waits_until_the_fight_is_over(float sinceSeen, float distance, bool underFire, bool waits) =>
        Assert.Equal(waits, WoundRules.IsTooCloseForSurgery(sinceSeen, distance, underFire));

    [Fact]
    public void A_treatment_is_stopped_early_or_not_at_all()
    {
        var light = new WoundState(0.85f, 1, false);
        Assert.True(WoundRules.ShouldStop(light, 1));
        Assert.False(WoundRules.ShouldStop(light, 5));
        Assert.False(WoundRules.ShouldStop(light with { HeavyBleeding = true }, 1));
    }
}
