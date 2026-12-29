using Outrider.Core;
using Xunit;

namespace Outrider.Tests;

public class BotKindsTests
{
    [Theory]
    [InlineData(BotKind.Usec, "pmcUSEC")]
    [InlineData(BotKind.Bear, "pmcBEAR")]
    [InlineData(BotKind.Boss, "bossKilla bossTagilla bossKnight followerBigPipe followerBirdEye bossPartisan bossZryachiy bossWedge")]
    [InlineData(BotKind.Guard, "followerBully followerGluharSnipe followerZryachiy followerBoarClose1 bossBoarSniper")]
    [InlineData(BotKind.Cultist, "sectantPriest sectantWarrior sectactPriestEvent sectantOni")]
    [InlineData(BotKind.Raider, "pmcBot exUsec exUsecFree blackDivision pmcBotBlackDiv vsRFSniper")]
    [InlineData(BotKind.Scav, "assault assaultGroup marksman cursedAssault")]
    [InlineData(BotKind.Special, "shooterBTR arenaFighterEvent infectedAssault gifter sentry civilian somethingNew")]
    public void Every_type_has_its_group(BotKind kind, string types) => Assert.All(types.Split(' '), type => Assert.Equal(kind, BotKinds.Of(type)));
}
