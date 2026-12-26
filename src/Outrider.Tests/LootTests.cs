using Outrider.Core;
using Xunit;

namespace Outrider.Tests;

public class LootTests
{
    private static readonly LootSettings Settings = new();
    private static readonly KillView Good = new(30, 20, 25, 0.9f, true, 0);

    [Fact]
    public void ACalmBotGoesToItsKill() => Assert.True(LootRules.ShouldGo(Good, 12, Settings));

    [Fact]
    public void AnythingWrongKeepsItAway()
    {
        Assert.False(LootRules.ShouldGo(Good with { Calm = 5 }, 12, Settings));
        Assert.False(LootRules.ShouldGo(Good with { Age = 200 }, 12, Settings));
        Assert.False(LootRules.ShouldGo(Good with { Distance = 80 }, 12, Settings));
        Assert.False(LootRules.ShouldGo(Good with { Health = 0.2f }, 12, Settings));
        Assert.False(LootRules.ShouldGo(Good with { BodyFree = false }, 12, Settings));
        Assert.False(LootRules.ShouldGo(Good with { Tries = 3 }, 12, Settings));
    }

    [Fact]
    public void BoldBotsWaitLess()
    {
        var bold = new Personality(PersonalityProfile.Aggressive, 100, 50, 50, 50);
        var careful = new Personality(PersonalityProfile.Cautious, 0, 50, 50, 50);
        Assert.Equal(5, LootRules.Wait(bold, 0), 0.001f);
        Assert.Equal(25, LootRules.Wait(careful, 1), 0.001f);
    }

    [Fact]
    public void ABotThatAlreadyLootsIsLeftAlone()
    {
        Assert.True(LootRules.IsBusy("deadBody"));
        Assert.True(LootRules.IsBusy("goToLootPointNode"));
        Assert.False(LootRules.IsBusy("holdPosition"));
        Assert.False(LootRules.IsBusy(null));
    }
}
