using Outrider.Core;
using Xunit;

namespace Outrider.Tests;

public sealed class FightPlanTests
{
    [Fact]
    public void The_default_has_three_fights()
    {
        (IReadOnlyList<StagedFight> fights, IReadOnlyList<string> unknown) = FightPlan.Read(FightPlan.Default);
        Assert.Equal(3, fights.Count);
        Assert.Empty(unknown);
        Assert.Equal(new FightTeam(2, "USEC", SkillLevel.VeryHard, SquadStyle.Operators), fights[1].Usec);
        Assert.Equal(new FightTeam(2, "BEAR", SkillLevel.Easy, SquadStyle.Rookies), fights[1].Bear);
    }

    [Fact]
    public void Parts_with_mistakes_are_named_and_left_out()
    {
        (IReadOnlyList<StagedFight> fights, IReadOnlyList<string> unknown) = FightPlan.Read("hard raiders VS easy ghosts; hard raiders vs easy ghosts; Hard vs Easy Rookies; 2 Raiders vs Easy Rookies;");
        Assert.Equal(1, Assert.Single(fights).Bear.Fight);
        Assert.Equal(["hard raiders VS easy ghosts", "Hard vs Easy Rookies", "2 Raiders vs Easy Rookies"], unknown);
    }

    [Theory]
    [InlineData(4, 4, 2, 0, "USEC")]
    [InlineData(4, 4, 0, 1, "BEAR")]
    [InlineData(4, 4, 0, 0, "nobody")]
    [InlineData(4, 4, 1, 3, "not decided")]
    [InlineData(4, 0, 4, 0, "no fight")]
    public void Who_is_left_has_won(int usec, int bear, int usecLeft, int bearLeft, string winner)
    {
        StagedFight fight = FightPlan.Read(FightPlan.Default).Fights[0];
        Assert.Equal(winner, new FightResult(fight) { UsecCame = usec, BearCame = bear, UsecLeft = usecLeft, BearLeft = bearLeft }.Winner);
    }
}
