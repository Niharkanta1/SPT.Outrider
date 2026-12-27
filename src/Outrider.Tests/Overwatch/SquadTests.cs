using Outrider.Core;
using Xunit;

namespace Outrider.Tests;

public class SquadTests
{
    [Fact]
    public void Members_move_halfway_to_the_style_and_their_search_changes_too()
    {
        var own = new Personality(PersonalityProfile.Cautious, 10, 20, 30, 40);
        Personality shaped = Squad.Of(SquadStyle.Raiders).Shape(own);
        Assert.Equal((50, 50, 45, 62.5f), (shaped.Aggression, shaped.Courage, shaped.Composure, shaped.Persistence));
        Assert.True(shaped.Search.Patience < own.Search.Patience);
        Assert.Equal(PersonalityProfile.Cautious, shaped.Profile);
    }

    [Theory]
    [InlineData(BotGroup.Scav, 60, SquadStyle.Operators, 0)]
    [InlineData(BotGroup.Pmc, 5, SquadStyle.Rookies, 40)]
    [InlineData(BotGroup.Pmc, 25, SquadStyle.Operators, 20)]
    [InlineData(BotGroup.Pmc, 50, SquadStyle.Operators, 40)]
    [InlineData(BotGroup.Pmc, 50, SquadStyle.Rookies, 0)]
    public void Shares_follow_kind_and_level(BotGroup kind, int level, SquadStyle style, int percent) =>
        Assert.Equal(percent, Enumerable.Range(0, 100).Count(i => Squad.Draw(SquadChoice.Mixed, kind, level, (i + 0.5f) / 100)!.Style == style));

    [Fact]
    public void A_fixed_choice_counts_for_all_and_off_for_none()
    {
        Assert.Equal(SquadStyle.Ghosts, Squad.Draw(SquadChoice.Ghosts, BotGroup.Scav, 1, 0.9f)!.Style);
        Assert.Null(Squad.Draw(SquadChoice.Off, BotGroup.Pmc, 1, 0.5f));
        Assert.Null(Squad.Draw(SquadChoice.Mixed, BotGroup.Raider, 1, 0.5f));
    }

    [Fact]
    public void Losses_cost_courage_least_in_calm_groups()
    {
        Assert.True(Squad.Of(SquadStyle.Operators).CourageAfterLosses > Squad.Of(SquadStyle.Rookies).CourageAfterLosses);
        Assert.InRange(Squad.Of(SquadStyle.Operators).CourageAfterLosses, 0.5f, 1);
        Assert.True(Squad.IsBroken(4, 2));
        Assert.False(Squad.IsBroken(4, 3));
        Assert.False(Squad.IsBroken(2, 1));
    }
}
