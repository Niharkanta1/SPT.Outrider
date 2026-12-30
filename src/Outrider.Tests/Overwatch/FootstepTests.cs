using Outrider.Core;
using Outrider.Core.Recording;
using Xunit;

namespace Outrider.Tests;

public sealed class FootstepTests
{
    private const float Ears = 1.6f;

    [Theory]
    [InlineData(0.05f, 2, false)] // stands still
    [InlineData(0.45f, 9, true)] // creeps, as in the raid of 2026-12-28
    [InlineData(0.45f, 14, false)]
    [InlineData(3, 25, true)]
    [InlineData(3, 35, false)]
    [InlineData(5.5f, 40, true)]
    [InlineData(30, 5, false)] // put somewhere else
    public void FasterStepsAreHeardFarther(float speed, float distance, bool expected) =>
        Assert.Equal(expected, FootstepRules.Hears(default, new(distance, 0, 0), speed, Ears, false));

    [Fact]
    public void WallsFloorsAndPoorEarsHelpTheSneaker()
    {
        Assert.True(FootstepRules.Hears(default, new(20, 0, 0), 3, Ears, false));
        Assert.False(FootstepRules.Hears(default, new(20, 0, 0), 3, Ears, true));
        Assert.False(FootstepRules.Hears(default, new(20, 4, 0), 3, Ears, false));
        Assert.False(FootstepRules.Hears(default, new(20, 0, 0), 3, Ears / 2, false));
        Assert.True(FootstepRules.Reach(9) * 1.5f <= FootstepRules.Farthest);
    }

    private static KnowledgeRecord Lost(float since, string sight = "NotVisible") => new(100, 1, 7, true, sight, true, since, since, new(80, 0, 0), default, "holdPosition");

    [Theory]
    [InlineData(7, 1, 36, 20)] // Ran at a scav that held its position on news 36 s old, raid of 2026-12-30.
    [InlineData(7, 30, 36, 20)] // Still the best news it has.
    [InlineData(7, 5, 2, 80)] // Somebody saw the enemy later.
    [InlineData(9, 5, 36, 20)] // Somebody else walks there.
    [InlineData(9, 30, 36, 80)]
    public void NewerStepsReplaceOldNews(int who, float heardAgo, float seenAgo, float expected) =>
        Assert.Equal(expected, PursuitRules.Merge(Lost(seenAgo), new(who, new(20, 0, 0), 100 - heardAgo), 100).Believed.X);

    [Theory]
    [InlineData(1, 20, true)] // At once, without the patience of a search.
    [InlineData(20, 20, false)]
    [InlineData(1, 2, false)]
    [InlineData(1, 90, false)]
    public void BotsGoAfterFreshStepsWithinReach(float heardAgo, float distance, bool expected)
    {
        HeardSteps heard = new(7, new(distance, 0, 0), 100 - heardAgo);
        Assert.Equal(expected, PursuitRules.ShouldFollow(PursuitRules.Merge(Lost(36), heard, 100), heard, default, 100, new()));
    }

    [Fact]
    public void WhoSeesItsEnemyFollowsNoSteps()
    {
        HeardSteps heard = new(7, new(20, 0, 0), 99);
        Assert.Equal(80, PursuitRules.Merge(Lost(36, "Visible"), heard, 100).Believed.X);
        Assert.False(PursuitRules.ShouldFollow(Lost(36), null, default, 100, new()));
    }

    [Fact]
    public void ScavsSearchSoonerAndInGreaterNumbers()
    {
        SearchSettings own = new();
        SearchSettings scav = SearchRules.For(BotGroup.Scav, own);
        Assert.True(scav.Patience < own.Patience && scav.SearchersPerTarget > own.SearchersPerTarget);
        Assert.Same(own, SearchRules.For(BotGroup.Pmc, own));
    }
}
