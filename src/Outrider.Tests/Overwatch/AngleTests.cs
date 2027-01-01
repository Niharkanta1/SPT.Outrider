using Outrider.Core;
using Outrider.Core.Recording;
using Xunit;

namespace Outrider.Tests;

public sealed class AngleTests
{
    private static KnowledgeRecord Known(float since, float distance, string sight = "NotVisible", float height = 0) =>
        new(0, 1, 2, true, sight, true, since, since, new(distance, height, 0), default, "goToEnemy");

    [Theory]
    [InlineData(12, 9, "goToEnemy", true)] // Knight, 9 m from the player, raid of 2026-12-30.
    [InlineData(12, 12, "runToEnemyZigZag", true)] // Big Pipe in the same fight.
    [InlineData(2, 10, "holdPosition", true)]
    [InlineData(2, 10, "runToCover", false)]
    [InlineData(2, 10, "heal", false)]
    [InlineData(2, 50, "goToEnemy", false)]
    [InlineData(40, 10, "goToEnemy", false)]
    [InlineData(2, 1, "goToEnemy", false)]
    [InlineData(2, 10, null, false)]
    public void WorksACornerOnlyCloseToFreshNews(float since, float distance, string? decision, bool expected) =>
        Assert.Equal(expected, AngleRules.Suits(Known(since, distance), default, decision));

    [Fact]
    public void NotWhenItSeesTheEnemyOrTheEnemyIsOnAnotherFloor()
    {
        Assert.False(AngleRules.Suits(Known(2, 10, "Visible"), default, "goToEnemy"));
        Assert.False(AngleRules.Suits(Known(2, 10, height: 4), default, "goToEnemy"));
    }

    [Theory]
    [InlineData(BotGroup.Other, SkillLevel.Deadly, true)]
    [InlineData(BotGroup.Pmc, SkillLevel.Hard, true)]
    [InlineData(BotGroup.Pmc, SkillLevel.Normal, false)]
    [InlineData(BotGroup.Scav, SkillLevel.Hard, false)]
    [InlineData(BotGroup.Other, null, false)] // Bosses with the game's own values.
    public void OnlyTrainedBotsDoIt(BotGroup group, SkillLevel? level, bool expected)
    {
        Assert.Equal(expected, AngleRules.Masters(group, level));
        Assert.Equal(expected, HeadRules.Chance(group, level, 50) > 0);
    }

    [Fact]
    public void ShootsAheadOnlyWhenTheViewIsAboutToOpenOnFreshNews()
    {
        Assert.True(AngleRules.FiresAhead(true, 3, null, 0));
        Assert.True(AngleRules.FiresAhead(true, 9, null, 0));
        Assert.False(AngleRules.FiresAhead(false, 3, null, 0));
        Assert.False(AngleRules.FiresAhead(true, 16, null, 0));
        Assert.False(AngleRules.FiresAhead(true, 3, null, 3));

        // Holding an angle: only when it hears the enemy right behind the corner.
        Assert.True(AngleRules.FiresAhead(true, 0.5f, 2, 0));
        Assert.False(AngleRules.FiresAhead(true, 0.5f, 9, 0));
        Assert.False(AngleRules.FiresAhead(true, 6, 2, 0));
    }

    [Fact]
    public void ListensAndWaitsMoreOftenThanItWalksIntoTheGun()
    {
        Assert.True(AngleRules.Holds(true, 60, 0.5f));
        Assert.False(AngleRules.Holds(false, 60, 0.5f));
        Assert.False(AngleRules.Holds(false, 100, 0.25f));
    }

    [Fact]
    public void PredictsAFewStepsAhead()
    {
        Assert.Equal(new Vec3(11, 0, 0), AngleRules.Predict(new(10, 0, 0), new(2, 0, 0)));
        Assert.Equal(12, AngleRules.Predict(new(10, 0, 0), new(8, 0, 0)).X, 3);
        Assert.Equal(new Vec3(10, 0, 0), AngleRules.Predict(new(10, 0, 0), default));
    }

    [Theory]
    [InlineData("bossKnight", true)]
    [InlineData("followerBigPipe", true)]
    [InlineData("followerBully", true)]
    [InlineData("bossTagilla", false)]
    [InlineData("bossZryachiy", false)]
    [InlineData("followerZryachiy", false)]
    [InlineData("sectantWarrior", false)]
    [InlineData("marksman", false)]
    [InlineData("infectedAssault", false)]
    public void SomeScriptedCharactersKeepTheirOwnWayOfFighting(string type, bool expected) => Assert.Equal(expected, BotTypes.MayDuel(type));

    [Theory]
    [InlineData(9, true)]
    [InlineData(80, false)]
    public void ARunTowardsAVisibleEnemyStopsForShotsWhenItIsClose(float distance, bool expected)
    {
        Assert.Equal(expected, SnapRules.ShouldShoot(new ShotChance(0.5f, 10, false, 0.5f, "runToEnemy", distance), 0.1f));
        Assert.Equal(expected, SnapRules.ShouldShoot(new ShotChance(0.5f, 10, true, 0.5f, "runToStationary", distance), 0.1f));
    }
}
