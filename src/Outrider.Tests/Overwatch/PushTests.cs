using Outrider.Core;
using Xunit;

namespace Outrider.Tests;

public class PushTests
{
    private static readonly PushSettings Settings = new();
    private static readonly EnemyTrouble Fine = new(false, false, 1, 1);

    [Fact]
    public void OnlyAWeakEnemyIsAChance()
    {
        Assert.Equal(Advantage.None, PushRules.Find(Fine, Settings));
        Assert.Equal(Advantage.Reloading, PushRules.Find(Fine with { Reloading = true }, Settings));
        Assert.Equal(Advantage.Healing, PushRules.Find(Fine with { Healing = true }, Settings));
        Assert.Equal(Advantage.Hurt, PushRules.Find(Fine with { Health = 0.3f }, Settings));
        Assert.Equal(Advantage.None, PushRules.Find(Fine with { Attackers = 2 }, Settings));
        Assert.Equal(Advantage.Outnumbered, PushRules.Find(Fine with { Attackers = 3 }, Settings));
    }

    [Theory]
    [InlineData(30, 1, 2, true)]
    [InlineData(5, 1, 2, false)]
    [InlineData(90, 1, 2, false)]
    [InlineData(30, 0.4f, 2, false)]
    [InlineData(30, 1, 20, false)]
    [InlineData(30, 1, -1, false)] // Never seen by the bot itself.
    public void TheBotMustBeHealthyAndKnowWhere(float distance, float health, float seen, bool suits) =>
        Assert.Equal(suits, PushRules.Suits(distance, health, seen, Settings));

    [Fact]
    public void BoldBotsTakeMoreChances()
    {
        var bold = new Personality(PersonalityProfile.Aggressive, 90, 80, 50, 50);
        var careful = new Personality(PersonalityProfile.Cautious, 20, 30, 50, 50);
        Assert.True(PushRules.Dares(bold, 0.6f));
        Assert.False(PushRules.Dares(careful, 0.6f));
        Assert.True(PushRules.Dares(careful, 0.1f));
    }

    [Fact]
    public void AHopLeadsCloserButNotIntoTheEnemy()
    {
        Vec3 enemy = new(40, 0, 0);
        float? Score(float x, float z = 0) => PushRules.Score(default, enemy, new Vec3(x, 0, z), Settings);
        Assert.NotNull(Score(12));
        Assert.Null(Score(-10));
        Assert.Null(Score(0, 10));
        Assert.Null(Score(25));
        Assert.True(Score(14) < Score(8));
        Assert.Null(PushRules.Score(new(26, 0, 0), enemy, new Vec3(37, 0, 0), Settings));
    }

    [Theory]
    [InlineData(false, true, false, true, false)]
    [InlineData(false, false, true, false, true)]
    [InlineData(true, true, true, false, false)]
    [InlineData(false, false, false, false, false)]
    public void APeekMustOpenANewView(bool now, bool aside, bool over, bool side, bool low) =>
        Assert.Equal((side, low), PeekRules.Useful((true, true), now, aside, over));
}
