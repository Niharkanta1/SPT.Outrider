using Outrider.Core;
using Outrider.Core.Recording;
using Xunit;

namespace Outrider.Tests;

public class CharacterTests
{
    private static SkillFactors Factors(DifficultyPreset preset, string type = "pmcBEAR", float luck = 0.5f) =>
        DifficultyRules.Factors(DifficultyRules.For(preset, Level(preset, type), Skill.Usual, type, luck)!.Value);

    private static SkillLevel? Level(DifficultyPreset preset, string type, float roll = 0.5f, bool deadly = true) =>
        DifficultyRules.LevelFor(preset, new LevelShares(), type, deadly, roll);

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
        SkillFactors easy = Factors(DifficultyPreset.Easy), normal = Factors(DifficultyPreset.Normal), hard = Factors(DifficultyPreset.Hard), veryHard = Factors(DifficultyPreset.VeryHard);
        foreach ((SkillFactors worse, SkillFactors better) in new[] { (easy, normal), (normal, hard), (hard, veryHard) })
        {
            Assert.True(better.SightGain > worse.SightGain && better.AimTime < worse.AimTime && better.Spread < worse.Spread
                && better.SightRange > worse.SightRange && better.HearingRange > worse.HearingRange);
        }
    }

    [Fact]
    public void ScavsAreSloppierThanPmcs() =>
        Assert.True(Factors(DifficultyPreset.Normal, "assault").Spread > Factors(DifficultyPreset.Normal, "pmcUSEC").Spread);

    [Fact]
    public void VanillaAndScriptedCharactersAreLeftAlone()
    {
        Assert.Null(Level(DifficultyPreset.Vanilla, "assault"));
        Assert.Null(Level(DifficultyPreset.Vanilla, "bossBully"));
        Assert.Null(DifficultyRules.For(DifficultyPreset.Vanilla, null, Skill.Vanilla, "assault", 0));
        Assert.Null(Level(DifficultyPreset.Mixed, "bossBully", deadly: false));
        Assert.Null(Level(DifficultyPreset.Mixed, "infectedAssault"));
        Assert.Null(Level(DifficultyPreset.Mixed, "shooterBTR"));
    }

    [Theory]
    [InlineData("bossKnight")]
    [InlineData("followerBully")]
    [InlineData("exUsec")]
    [InlineData("pmcBot")]
    [InlineData("sectantWarrior")]
    public void BossesAndElitesAreDeadlyWithEverySetting(string type)
    {
        Assert.All([DifficultyPreset.Mixed, DifficultyPreset.Easy, DifficultyPreset.Custom], preset => Assert.Equal(SkillLevel.Deadly, Level(preset, type, 0)));
    }

    [Fact]
    public void MixedKeepsTheShares()
    {
        Assert.Equal((0.10f, 0.30f, 0.60f, 0), Shares("assault"));
        Assert.Equal((0.10f, 0.10f, 0.60f, 0.20f), Shares("pmcUSEC"));

        static (float, float, float, float) Shares(string type)
        {
            SkillLevel[] all = Enumerable.Range(0, 1000).Select(i => Level(DifficultyPreset.Mixed, type, (i + 0.5f) / 1000)!.Value).ToArray();
            return (Share(SkillLevel.Easy), Share(SkillLevel.Normal), Share(SkillLevel.Hard), Share(SkillLevel.VeryHard));

            float Share(SkillLevel level) => all.Count(drawn => drawn == level) / 1000f;
        }
    }

    [Fact]
    public void ReactionsGetFasterFromScavToPmcToBoss()
    {
        float scav = DifficultyRules.Of(SkillLevel.Normal, BotGroup.Scav, Skill.Usual).ReactionTime;
        float pmc = DifficultyRules.Of(SkillLevel.Hard, BotGroup.Pmc, Skill.Usual).ReactionTime;
        float boss = DifficultyRules.Of(SkillLevel.Deadly, BotGroup.Other, Skill.Usual).ReactionTime;
        Assert.InRange(scav, 0.2f, 0.4f);
        Assert.True(pmc < scav && boss < pmc);
        Assert.All(Enum.GetValues<SkillLevel>(), level => Assert.True(DifficultyRules.Factors(DifficultyRules.Of(level, BotGroup.Scav, Skill.Usual)).AimTime < 1));
    }

    [Fact]
    public void TheSlidersAreANormalPmcAndMoveEverybody()
    {
        Assert.Equal(Skill.Usual, DifficultyRules.Of(SkillLevel.Normal, BotGroup.Pmc, Skill.Usual));
        Skill lower = Skill.Usual with { Sight = 50 };
        foreach (SkillLevel level in Enum.GetValues<SkillLevel>())
        {
            Assert.Equal(25, DifficultyRules.Of(level, BotGroup.Scav, Skill.Usual).Sight - DifficultyRules.Of(level, BotGroup.Scav, lower).Sight, 3);
        }

        Skill none = DifficultyRules.Of(SkillLevel.Easy, BotGroup.Scav, new Skill(0, 0, 0, 0, 0));
        Assert.Equal(new Skill(0, 0, 0, 0, 0), none);
    }

    [Fact]
    public void CustomUsesTheSlidersAndStaysInRange()
    {
        Skill skill = DifficultyRules.For(DifficultyPreset.Custom, null, new Skill(100, 0, 70, 50, 50), "pmcBEAR", 1)!.Value;
        Assert.Equal(104, skill.Reaction, 3);
        Assert.Equal(4, skill.AimSpeed, 3);
        Assert.Equal(74, skill.Accuracy, 3);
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
