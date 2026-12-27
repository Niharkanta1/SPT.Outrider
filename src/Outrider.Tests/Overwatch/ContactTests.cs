using Outrider.Core;
using Outrider.Core.Recording;
using Xunit;

namespace Outrider.Tests;

public sealed class ContactTests
{
    private static readonly Personality Bold = Personality.Draw(PersonalityChoice.Aggressive, "assault", _ => 0.5f);
    private static readonly Personality Careful = Personality.Draw(PersonalityChoice.Defensive, "assault", _ => 0.5f);

    private static KnowledgeRecord Known(float time, float place, string sight = "NotVisible", int enemy = 7) =>
        new(time, 1, enemy, true, sight, true, 5, 5, new Vec3(place, 0, 0), new Vec3(500, 0, 0), null);

    private static ContactMemory Remembering(float time, float place)
    {
        var memory = new ContactMemory();
        memory.Learn(Known(time, place));
        return memory;
    }

    private static ContactPlan Plan(ContactMemory memory, Personality who, float now, float health = 1, float fromHome = 0) =>
        ContactRules.Choose(memory, who, now, default, health, fromHome, 60);

    [Fact]
    public void OnlyNewsKeepTheMemoryFresh()
    {
        ContactMemory memory = Remembering(10, 30);
        memory.Learn(Known(40, 30));
        Assert.Equal(10, memory.Since);
        memory.Learn(Known(50, 35));
        Assert.Equal((50f, 35f), (memory.Since, memory.Place.X));
        memory.Learn(Known(60, 35, "Visible"));
        Assert.Equal(60, memory.Since);
    }

    [Fact]
    public void ItLastsLongerThanTheGamesOwnButNotForever()
    {
        ContactMemory memory = Remembering(0, 30);
        Assert.NotEqual(ContactPlan.None, Plan(memory, Bold, 80));
        Assert.NotEqual(ContactPlan.None, Plan(memory, Careful, 80));
        Assert.Equal(ContactPlan.None, Plan(memory, Bold, 300));
    }

    [Fact]
    public void BoldBotsGoAndCarefulOrHurtOnesWatch()
    {
        ContactMemory memory = Remembering(0, 30);
        Assert.Equal(ContactPlan.Search, Plan(memory, Bold, 60));
        Assert.Equal(ContactPlan.Watch, Plan(memory, Careful, 60));
        Assert.Equal(ContactPlan.Watch, Plan(memory, Bold, 60, health: 0.3f));
        Assert.Equal(ContactPlan.Watch, Plan(memory, Bold, 60, fromHome: 200)); // A scav keeps near its post.
    }

    [Fact]
    public void ASettledMemoryOpensAgainOnlyWithNews()
    {
        ContactMemory memory = Remembering(0, 30);
        memory.Settle();
        Assert.Equal(ContactPlan.None, Plan(memory, Bold, 10));
        memory.Learn(Known(12, 30));
        Assert.False(memory.IsOpen);
        memory.Learn(Known(14, 30, enemy: 8));
        Assert.True(memory.IsOpen);
        Assert.Equal(8, memory.Enemy);
    }

    [Theory]
    [InlineData("holdPosition", 0.5f, 10, false, true)]
    [InlineData("holdPosition", 0.1f, 10, false, false)] // Has not reacted yet.
    [InlineData("holdPosition", 0.5f, 0.3f, false, false)] // Is shooting already.
    [InlineData("shootFromCover", 0.5f, 10, false, false)] // The game aims.
    [InlineData("attackMoving", 0.5f, 10, false, false)]
    [InlineData("heal", 0.5f, 10, false, false)]
    [InlineData("runToCover", 0.5f, 10, false, true)]
    [InlineData("runToCover", 0.5f, 10, true, false)] // Under fire, cover comes first.
    [InlineData(null, 0.5f, 10, false, false)] // A module holds the bot.
    public void ShootsAtOnceOnlyWhenTheGameWouldNot(string? decision, float clearFor, float sinceShot, bool underFire, bool expected) =>
        Assert.Equal(expected, SnapRules.ShouldShoot(new ShotChance(clearFor, sinceShot, underFire, 0.5f, decision), 0.3f));
}
