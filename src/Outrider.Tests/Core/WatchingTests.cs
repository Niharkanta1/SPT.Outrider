using Outrider.Core;
using Xunit;

namespace Outrider.Tests;

public sealed class WatchingTests
{
    [Theory]
    [InlineData(1, false, true)]
    [InlineData(0, true, false)] // The player died; raid of 2026-12-30.
    [InlineData(1, true, false)] // The host died, a friend plays on.
    [InlineData(0, false, false)] // A headless after everybody left.
    public void NoBodyIsSwitchedOffWhileSomebodyMayWatchThroughIt(int players, bool watching, bool expected) =>
        Assert.Equal(expected, SleepRules.MaySleep(players, watching));
}
