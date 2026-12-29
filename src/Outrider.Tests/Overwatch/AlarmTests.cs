using Outrider.Core;
using Xunit;

namespace Outrider.Tests;

public sealed class AlarmTests
{
    private static readonly Vec3 East = new(1, 0, 0);

    [Theory]
    [InlineData(36, 0, 300, true)] // Bear 3 on Woods: a guard shot at it from 36 m.
    [InlineData(36, 2.5f, 300, true)]
    [InlineData(36, 5, 300, false)]
    [InlineData(150, 4.5f, 300, true)]
    [InlineData(36, 0, 33, true)]
    [InlineData(36, 0, 20, false)]
    [InlineData(-10, 0, 300, false)]
    public void OnlyShotsThatPassCloseCount(float ahead, float aside, float reach, bool expected) =>
        Assert.Equal(expected, AlarmRules.IsAimedAt(default, East, reach, new Vec3(ahead, 0, aside)));

    [Fact]
    public void AShotOverTheHeadsDoesNotCount() =>
        Assert.False(AlarmRules.IsAimedAt(default, East, 300, new Vec3(36, -6, 0)));

    [Fact]
    public void AGuessDoesNotReplaceWhatTheBotJustSaw()
    {
        var memory = new ContactMemory();
        Assert.True(memory.Suspect(14, false, new Vec3(30, 0, 0), 100));
        Assert.True(memory.IsOpen);
        Assert.False(memory.Suspect(13, false, new Vec3(90, 0, 0), 102));
        Assert.Equal(14, memory.Enemy);
        Assert.True(memory.Suspect(13, false, new Vec3(90, 0, 0), 105));
        Assert.Equal((13, 105f), (memory.Enemy, memory.Since));
    }

    [Fact]
    public void AnAggressiveBotGoesAfterTheShooterAndACarefulOneWatches()
    {
        var memory = new ContactMemory();
        memory.Suspect(14, false, new Vec3(36, 0, 0), 100);
        ContactPlan Plan(PersonalityChoice choice) =>
            ContactRules.Choose(memory, Personality.Draw(choice, "pmcBEAR", _ => 0.5f), 110, default, 1, 0, 500);
        Assert.Equal(ContactPlan.Search, Plan(PersonalityChoice.Aggressive));
        Assert.Equal(ContactPlan.Watch, Plan(PersonalityChoice.Defensive));
    }
}
