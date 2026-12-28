using Outrider.Core;
using Xunit;

namespace Outrider.Tests;

public sealed class MusterTests
{
    private const float Length = 2400;
    private static readonly MapPlan Customs = MapPlan.For("bigmap", new MusterSettings())!;

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void NumbersStayUpWhileBotsDie(int seed)
    {
        var random = new Random(seed);
        var planner = new MusterPlanner(Customs, Length, random.NextSingle);
        int pmcs = 9;
        int scavs = 6;
        const int bosses = 5;
        int enough = 0;
        int looks = 0;
        for (float time = 0; time < Length; time += 5)
        {
            if (planner.Next(new MusterView(time, pmcs, scavs, pmcs + scavs + bosses, false)) is { } order)
            {
                pmcs += order.Kind == BotGroup.Pmc ? order.Size : 0;
                scavs += order.Kind == BotGroup.Scav ? order.Size : 0;
                Assert.True(pmcs + scavs + bosses <= Customs.MostBots);
                Assert.InRange(time, 60, order.Kind == BotGroup.Pmc ? Length - 900 : Length - 300);
            }

            // Somebody dies about every 40 s.
            if (random.Next(8) == 0)
            {
                (pmcs, scavs) = random.Next(4) == 0 ? (Math.Max(0, pmcs - 1), scavs) : (pmcs, Math.Max(0, scavs - 1));
            }

            if (time is > 400 and < Length - 900)
            {
                looks++;
                enough += pmcs >= Customs.LeastPmcs - 1 && pmcs + scavs + bosses >= Customs.MostBots - 5 ? 1 : 0;
            }
        }

        Assert.InRange(enough / (float)looks, 0.85f, 1);
    }

    [Fact]
    public void AnEmptyMapFillsWithinMinutesAndNotFurther()
    {
        var planner = new MusterPlanner(Customs, Length, new Random(4).NextSingle);
        int pmcs = 0;
        int scavs = 0;
        for (float time = 0; time < 480; time += 5)
        {
            if (planner.Next(new MusterView(time, pmcs, scavs, pmcs + scavs, false)) is { } order)
            {
                Assert.InRange(order.Size, 1, 4);
                (pmcs, scavs) = order.Kind == BotGroup.Pmc ? (pmcs + order.Size, scavs) : (pmcs, scavs + order.Size);
            }
        }

        Assert.Equal((5, 20), (pmcs, scavs));
    }

    [Fact]
    public void AKillIsNotReplacedAtOnce()
    {
        var planner = new MusterPlanner(Customs, Length, () => 0);
        Assert.Null(planner.Next(new MusterView(1000, 5, 20, 25, false)));
        Assert.Null(planner.Next(new MusterView(1005, 5, 19, 24, false)));
        Assert.Null(planner.Next(new MusterView(1015, 5, 19, 24, false)));
        Assert.Equal(new MusterOrder(BotGroup.Scav, 1, "too few scavs"), planner.Next(new MusterView(1020, 5, 19, 24, false)));
    }

    [Fact]
    public void NobodyComesWhileTheGameIsSlowOrTheMapIsFull()
    {
        var planner = new MusterPlanner(Customs, Length, new Random(4).NextSingle);
        for (float time = 0; time < Length; time += 5)
        {
            Assert.Null(planner.Next(new MusterView(time, 0, 0, 0, true)));
            Assert.Null(planner.Next(new MusterView(time, 2, 2, Customs.MostBots, false)));
        }
    }

    [Fact]
    public void ScavsKeepTheRoomOfMissingPmcsFree()
    {
        var planner = new MusterPlanner(Customs, Length, () => 0);
        for (float time = 60; time < 1400; time += 5)
        {
            // 3 PMCs, 5 others and 15 scavs: the two free places belong to PMCs.
            Assert.NotEqual(BotGroup.Scav, planner.Next(new MusterView(time, 3, 15, 23, false))?.Kind);
        }
    }

    [Fact]
    public void ScavsLeaveAboveTheLimitAndForAMissingPmc()
    {
        var planner = new MusterPlanner(Customs, Length, () => 0);
        Assert.Equal(6, planner.Surplus(new MusterView(20, 9, 18, 31, false)));
        Assert.Equal(0, planner.Surplus(new MusterView(20, 0, 20, 25, false)));
        Assert.Equal(0, planner.Surplus(new MusterView(500, 5, 16, 25, false)));
        Assert.Equal(1, planner.Surplus(new MusterView(500, 3, 18, 25, false)));
        Assert.Equal(0, planner.Surplus(new MusterView(1600, 3, 18, 25, false)));
    }

    [Fact]
    public void GroupsOfTheStartKeepApart()
    {
        Starter[] bots = [new(1, 1, default), new(2, 1, new(1, 0, 0)), new(3, 2, new(24, 0, 0)), new(4, 1, new(60, 0, 0)), new(5, 2, new(400, 0, 0)), new(6, 2, new(700, 0, 0))];
        Assert.Equal([3, 4, 6], SpreadRules.TooClose(bots, [new(720, 0, 0)], 80).SelectMany(unit => unit).Select(bot => bot.Bot).Order());
        Assert.Equal(5, SpreadRules.Units(bots).Count);
    }

    [Fact]
    public void AreasTakeTurns() =>
        Assert.True(MusterPlaces.Score(new(250, 0, 0), 80, [default], [], [], () => 0.5f) > MusterPlaces.Score(new(250, 0, 0), 80, [default], [], [], () => 0.5f, uses: 1));

    [Theory]
    [InlineData(false, 260, 500, true)]
    [InlineData(false, 230, 500, false)]
    [InlineData(true, 230, 500, true)]
    [InlineData(true, 190, 500, false)]
    [InlineData(false, 400, 120, false)]
    [InlineData(true, 400, 90, false)]
    public void OnlyScavsThatNobodyCanMeetSleep(bool asleep, float player, float traveller, bool expected) =>
        Assert.Equal(expected, SleepRules.ShouldSleep(asleep, player, traveller));

    [Theory]
    [InlineData(300, 0, true)]
    [InlineData(300, 50, true)]
    [InlineData(300, 120, false)]
    [InlineData(-300, 0, false)]
    [InlineData(800, 0, false)]
    public void AScavInTheScopeIsAwake(float ahead, float aside, bool expected) =>
        Assert.Equal(expected, SleepRules.IsAimedAt(new(10, 2, 10), new(0, 0, 0.5f), new(10 + aside, 2, 10 + ahead)));

    [Fact]
    public void ZeroMeansNobody()
    {
        var planner = new MusterPlanner(MapPlan.For("bigmap", new MusterSettings(0, 0))!, Length, new Random(4).NextSingle);
        for (float time = 0; time < Length; time += 5)
        {
            Assert.Null(planner.Next(new MusterView(time, 0, 0, 0, false)));
        }
    }

    [Theory]
    [InlineData("factory4_day", 2, 8)]
    [InlineData("sandbox", 3, 10)]
    [InlineData("rezervbase", 5, 18)]
    [InlineData("Woods", 5, 20)]
    [InlineData("TarkovStreets", 6, 22)]
    public void NumbersFollowTheSizeOfTheMap(string map, int pmcs, int scavs)
    {
        MapPlan plan = MapPlan.For(map, new MusterSettings())!;
        Assert.Equal((pmcs, scavs), (plan.LeastPmcs, plan.LeastScavs));
        Assert.InRange(plan.MostBots, 10, 25);
    }

    [Fact]
    public void SpecialMapsAreLeftAlone()
    {
        Assert.Null(MapPlan.For("laboratory", new MusterSettings()));
        Assert.Null(MapPlan.For("unknown", new MusterSettings()));
    }

    [Fact]
    public void PlacesNearPlayersOrOtherBotsAreOut()
    {
        Vec3[] players = [default, new(500, 0, 0)];
        Assert.Null(Score(new(50, 0, 0), players));
        Assert.Null(Score(new(450, 0, 0), players));
        Assert.Null(Score(new(250, 0, 0), []));
        Assert.Null(Score(new(250, 0, 0), players, pmcs: [new(250, 0, 90)]));
        Assert.Null(Score(new(250, 0, 0), players, others: [new(250, 0, 20)]));
        Assert.True(Score(new(250, 0, 0), players) > Score(new(250, 0, 0), players, others: [new(250, 0, 40)]));
    }

    [Fact]
    public void AsSptChangesNothing()
    {
        Assert.Null(HostilityPlan.For(HostilityChoice.AsSpt, 5, 5));
        Assert.Equal(new HostilityPlan(5, 7), HostilityPlan.For(HostilityChoice.Custom, 5, 7));
        Assert.True(HostilityPlan.For(HostilityChoice.Balanced, 0, 0)!.PmcsAttackScavs < 100);
    }

    private static float? Score(Vec3 point, Vec3[] players, Vec3[]? pmcs = null, Vec3[]? others = null) =>
        MusterPlaces.Score(point, 80, players, pmcs ?? [], others ?? [], () => 0.5f);

    [Fact]
    public void EveryPairOfGroupsIsDecidedOnce()
    {
        var random = new Random(1);
        var dice = new HostilityDice(new HostilityPlan(60, 40), random.NextSingle);
        bool first = dice.Attacks(true, 1, 2);
        Assert.All(Enumerable.Range(0, 20), _ => Assert.Equal(first, dice.Attacks(true, 1, 2)));
        Assert.Equal(1, dice.Pmcs.Decided);
        for (int i = 0; i < 1000; i++)
        {
            dice.Attacks(true, 100 + i, 2);
            dice.Attacks(false, 2, 100 + i);
        }

        Assert.InRange(dice.Pmcs.Enemies, 550, 650);
        Assert.InRange(dice.Scavs.Enemies, 350, 450);
    }

    [Fact]
    public void ChancesOfNoneAndAllAreExact()
    {
        var never = new HostilityDice(new HostilityPlan(0, 100), () => 0);
        Assert.False(never.Attacks(true, 1, 2));
        Assert.True(new HostilityDice(new HostilityPlan(100, 0), () => 0.9999f).Attacks(true, 1, 2));
    }

    [Fact]
    public void Player_scavs_come_after_a_quarter_of_the_raid_alone_or_in_pairs()
    {
        var planner = new MusterPlanner(Customs, Length, new Random(4).NextSingle, 100);
        var orders = new List<(float Time, MusterOrder Order)>();
        for (float time = 0; time < Length; time += 5)
        {
            if (planner.Next(new MusterView(time, 5, 10, 15, false)) is { } order)
            {
                orders.Add((time, order));
            }
        }

        // In the last 15 minutes they would turn round at once.
        Assert.All(orders, entry => Assert.Equal(entry.Time >= Length / 4 && entry.Time < Length - 900, entry.Order.PlayerScavs));
        Assert.All(orders.Where(entry => entry.Order.PlayerScavs), entry => Assert.InRange(entry.Order.Size, 1, 2));
        Assert.Contains(orders, entry => entry.Order.PlayerScavs);
    }
}
