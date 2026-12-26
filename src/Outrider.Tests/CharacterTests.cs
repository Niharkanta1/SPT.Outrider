using Outrider.Core;
using Outrider.Core.Recording;
using Xunit;

namespace Outrider.Tests;

public class CharacterTests
{
    private static SkillFactors Factors(DifficultyPreset preset, string type = "pmcBEAR", float luck = 0.5f) =>
        DifficultyRules.Factors(DifficultyRules.For(preset, Skill.Vanilla, type, false, luck)!.Value);

    [Fact]
    public void FiftyChangesNothing() => Assert.Equal(SkillFactors.None, DifficultyRules.Factors(Skill.Vanilla));

    [Fact]
    public void TheEndsHalveAndDouble()
    {
        Assert.Equal(new SkillFactors(2, 0.5f, 0.5f, 2, 2), DifficultyRules.Factors(new Skill(100, 100, 100, 100, 100)));
        Assert.Equal(new SkillFactors(0.5f, 2, 2, 0.5f, 0.5f), DifficultyRules.Factors(new Skill(0, 0, 0, 0, 0)));
    }

    [Fact]
    public void HarderPresetsAreHarderInEveryWay()
    {
        SkillFactors easy = Factors(DifficultyPreset.Easy), normal = Factors(DifficultyPreset.Normal), hard = Factors(DifficultyPreset.Hard);
        foreach ((SkillFactors worse, SkillFactors better) in new[] { (easy, normal), (normal, hard) })
        {
            Assert.True(better.SightGain > worse.SightGain && better.AimTime < worse.AimTime && better.Spread < worse.Spread
                && better.SightRange > worse.SightRange && better.HearingRange > worse.HearingRange);
        }
    }

    [Fact]
    public void ScavsAreSloppierThanPmcs() =>
        Assert.True(Factors(DifficultyPreset.Normal, "assault").Spread > Factors(DifficultyPreset.Normal, "pmcUSEC").Spread);

    [Fact]
    public void VanillaAndBossesAreLeftAlone()
    {
        Assert.Null(DifficultyRules.For(DifficultyPreset.Vanilla, Skill.Vanilla, "assault", true, 0));
        Assert.Null(DifficultyRules.For(DifficultyPreset.Hard, Skill.Vanilla, "bossBully", false, 0));
        Assert.NotNull(DifficultyRules.For(DifficultyPreset.Hard, Skill.Vanilla, "bossBully", true, 0));
    }

    [Fact]
    public void CustomUsesTheSlidersAndStaysInRange()
    {
        Skill skill = DifficultyRules.For(DifficultyPreset.Custom, new Skill(100, 0, 70, 50, 50), "pmcBEAR", false, 1)!.Value;
        Assert.Equal(100, skill.Reaction);
        Assert.Equal(13, skill.AimSpeed, 3);
        Assert.Equal(83, skill.Accuracy, 3);
    }

    [Fact]
    public void DiceAreFairAndRepeatable()
    {
        float[] rolls = Enumerable.Range(1, 2000).Select(bot => Dice.Roll(7, bot, 0)).ToArray();
        Assert.All(rolls, roll => Assert.InRange(roll, 0, 0.9999999f));
        Assert.InRange(rolls.Average(), 0.47f, 0.53f);
        Assert.Equal(Dice.Roll(7, 3, 2), Dice.Roll(7, 3, 2));
        Assert.NotEqual(Dice.Roll(7, 3, 2), Dice.Roll(8, 3, 2));
    }

    [Fact]
    public void MixedDrawsEveryProfileInItsShare()
    {
        PersonalityProfile[] drawn = Enumerable.Range(1, 4000).Select(bot => Personality.Draw(PersonalityChoice.Mixed, "pmcBEAR", die => Dice.Roll(1, bot, die)).Profile).ToArray();
        Assert.Equal(6, drawn.Distinct().Count());
        Assert.InRange(drawn.Count(profile => profile == PersonalityProfile.Tactical) / 4000f, 0.26f, 0.34f);
    }

    [Theory]
    [InlineData(PersonalityChoice.Aggressive, PersonalityProfile.Aggressive)]
    [InlineData(PersonalityChoice.Unpredictable, PersonalityProfile.Unpredictable)]
    public void AChosenProfileGoesToEveryBot(PersonalityChoice choice, PersonalityProfile expected) =>
        Assert.Equal(expected, Personality.Draw(choice, "assault", _ => 0.5f).Profile);

    [Fact]
    public void ProfilesBehaveDifferentlyInTheSameSituation()
    {
        Personality bold = Personality.Draw(PersonalityChoice.Aggressive, "assault", _ => 0.5f);
        Personality careful = Personality.Draw(PersonalityChoice.Cautious, "assault", _ => 0.5f);
        var hurt = new Danger(0, 1, true, 0.4f, true, false, true, 40, "shootFromCover");
        Assert.Equal(ShelterKind.None, ShelterRules.Choose(hurt with { Courage = bold.Courage / 100 }, bold.Shelter));
        Assert.Equal(ShelterKind.Retreat, ShelterRules.Choose(hurt with { Courage = careful.Courage / 100 }, careful.Shelter));

        var lost = new KnowledgeRecord(0, 1, 2, true, "NotVisible", true, 6, 6, new Vec3(30, 0, 0), default, null);
        Assert.True(SearchRules.ShouldStart(lost, default, bold.Search));
        Assert.False(SearchRules.ShouldStart(lost, default, careful.Search));
        Assert.True(bold.Search.LongestSearch > careful.Search.LongestSearch && bold.Search.MostPlaces > careful.Search.MostPlaces);
    }

    [Fact]
    public void ComposureLimitsPanic()
    {
        var calm = new Personality(PersonalityProfile.Tactical, 50, 50, 100, 50);
        var nervous = calm with { Composure = 0 };
        Assert.Equal((1f, 1f), (calm.PanicSpread, calm.PanicTime));
        Assert.Equal((1.5f, 5f), (nervous.PanicSpread, nervous.PanicTime));
    }

    [Fact]
    public void ATreatmentHelpsOnlyWhenSomethingGotBetter()
    {
        var none = new TreatmentRecord(0, 1, true, "first aid", "-", "Chest", 5, 0.4f, 0.4f, 0.2f, 0.2f, true, true, 100, 100, false);
        Assert.False(none.Helped);
        Assert.True((none with { HealthAfter = 0.5f }).Helped);
        Assert.True((none with { BleedingAfter = false }).Helped);
        Assert.True((none with { ResourceAfter = 70 }).Helped);
    }

    [Theory]
    [InlineData(true, true, true, HealStep.FirstAid)]
    [InlineData(true, false, true, HealStep.Wait)] // Surgery must not start while the bot still bleeds.
    [InlineData(false, false, true, HealStep.Surgery)]
    [InlineData(false, true, false, HealStep.Done)]
    public void FirstAidComesBeforeSurgery(bool wounds, bool ready, bool surgery, HealStep expected) =>
        Assert.Equal(expected, HealRules.Next(wounds, ready, surgery));

    [Fact]
    public void BurstsAreCountedByDistance()
    {
        var stats = new FightStats();
        stats.AddBurst(BotGroup.Pmc, 10, 0.2f, 1);
        stats.AddBurst(BotGroup.Pmc, 20, 0.4f, 3);
        stats.AddBurst(BotGroup.Pmc, 150, 1, 5);
        Assert.Equal(2, stats.Aim[(BotGroup.Pmc, 0)].Bursts);
        Assert.Equal(2, stats.Aim[(BotGroup.Pmc, 0)].AverageSpread, 3);
        Assert.Equal("over 100", FightStats.BandName(3));
    }
}
