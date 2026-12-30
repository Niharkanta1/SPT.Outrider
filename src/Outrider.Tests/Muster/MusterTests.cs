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

        // The last PMC group comes whole, so there may be a few more than the least.
        Assert.InRange(pmcs, 6, 9);
        Assert.Equal(25, pmcs + scavs);
    }

    [Fact]
    public void LaterPmcGroupsHaveTheChosenSizes()
    {
        var random = new Random(5);
        var counts = new int[5];
        for (int raid = 0; raid < 2000; raid++)
        {
            // One PMC is missing and the map is full: distant scavs make room, one per look.
            var planner = new MusterPlanner(Customs, Length, random.NextSingle);
            int scavs = 21;
            for (float time = 100; time < 300; time += 5)
            {
                var view = new MusterView(time, 4, scavs, 4 + scavs, false);
                scavs -= planner.Surplus(view) > 0 ? 1 : 0;
                if (planner.Next(view with { Scavs = scavs, All = 4 + scavs }) is { } order)
                {
                    Assert.Equal(BotGroup.Pmc, order.Kind);
                    Assert.True(4 + scavs + order.Size <= Customs.MostBots);
                    counts[order.Size]++;
                    break;
                }
            }
        }

        Assert.Equal(2000, counts.Sum());
        for (int size = 1; size <= 4; size++)
        {
            Assert.InRange(counts[size] / 2000f, PmcGroups.Shares[size - 1] - 0.04f, PmcGroups.Shares[size - 1] + 0.04f);
        }
    }

    [Fact]
    public void AGroupWithoutRoomComesSmallerAfterAWhile()
    {
        var planner = new MusterPlanner(Customs, Length, () => 0.99f);
        int first = 0;
        for (int time = 100; time < 400 && first == 0; time += 5)
        {
            if (planner.Next(new MusterView(time, 4, 19, 23, false)) is { } order)
            {
                Assert.Equal((BotGroup.Pmc, 2), (order.Kind, order.Size));
                first = time;
            }
        }

        Assert.InRange(first, 215, 225);
    }

    [Fact]
    public void GroupsOfTheStartGrowButPmcsDoNot()
    {
        Assert.Equal("0,0,0,0,0,0,0,1,1,1,1,1,1,1,2,2,2,2,3,3", PmcGroups.Followers);
        Assert.Equal(2.05f, PmcGroups.Average, 3);
        (double, string?)[] map = [(100, "1"), (80, "0"), (60, "1,2,0"), (50, null)];
        double before = 100 * 2 + 80 + (60 * 2) + 50;
        Assert.Equal(before, 290 * PmcGroups.Average * PmcGroups.Scale(map), 3);
        Assert.Equal(1, PmcGroups.Scale([(50, "2,3")]));
        Assert.Equal(1, PmcGroups.Scale([]));
        Assert.True(PmcGroups.Fit("bigmap"));
        Assert.False(PmcGroups.Fit("factory4_day"));
        Assert.False(PmcGroups.Fit("laboratory"));
    }

    [Fact]
    public void AKillIsNotReplacedAtOnce()
    {
        var planner = new MusterPlanner(Customs, Length, () => 0);
        Assert.Null(planner.Next(new MusterView(1000, 6, 20, 26, false)));
        Assert.Null(planner.Next(new MusterView(1005, 6, 19, 24, false)));
        Assert.Null(planner.Next(new MusterView(1015, 6, 19, 24, false)));
        Assert.Equal(new MusterOrder(BotGroup.Scav, 1, "too few scavs"), planner.Next(new MusterView(1020, 6, 19, 24, false)));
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

    [Theory]
    [InlineData("Interchange", 5, 6)]
    [InlineData("Sandbox", 5, 6)]
    [InlineData("Sandbox_high", 5, 6)]
    [InlineData("factory4_day", 2, 2)]
    public void OnePmcMoreThanTheLeastLivesExceptOnTheSmallestMap(string map, int least, int kept)
    {
        MapPlan plan = MapPlan.For(map, new MusterSettings())!;
        Assert.Equal((least, kept), (plan.LeastPmcs, plan.KeptPmcs));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void AtLeastFivePmcsLiveNearlyAllTheTime(int seed)
    {
        // As on Interchange: a PMC lives about 11 minutes, and a group needs 5 s to arrive.
        var random = new Random(seed);
        int enough = 0;
        int looks = 0;
        for (int raid = 0; raid < 40; raid++)
        {
            var planner = new MusterPlanner(Customs, Length, random.NextSingle);
            (int pmcs, int scavs, int coming) = (4, 18, 0);
            for (float time = 0; time < Length - 900; time += 5)
            {
                (pmcs, coming) = (pmcs + coming, 0);
                pmcs -= Enumerable.Range(0, pmcs).Count(_ => random.NextSingle() < 5 / 680f);
                scavs -= random.Next(8) == 0 ? 1 : 0;
                var view = new MusterView(time, pmcs, scavs, pmcs + scavs, false);
                scavs -= Math.Min(scavs, Math.Min(5, planner.Surplus(view)));
                if (planner.Next(view with { Scavs = scavs, All = pmcs + scavs }) is { } order)
                {
                    (coming, scavs) = order.Kind == BotGroup.Pmc ? (order.Size, scavs) : (0, scavs + order.Size);
                }

                looks += time > 300 ? 1 : 0;
                enough += time > 300 && pmcs >= Customs.LeastPmcs ? 1 : 0;
            }
        }

        Assert.InRange(enough / (float)looks, 0.9f, 1);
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
        Assert.Equal(0, planner.Surplus(new MusterView(500, 6, 15, 25, false)));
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
    public void GroupsOfTheStartBelongWherePlayersStart()
    {
        // The first stands at such a start, the second in the middle of the map, the third at a start but next to a player.
        Starter[] bots = [new(1, 1, new(5, 0, 0)), new(2, 2, new(400, 0, 0)), new(3, 2, new(800, 0, 0))];
        Vec3[] starts = [default, new(800, 0, 0)];
        Assert.Equal([2, 3], SpreadRules.Misplaced(bots, starts, [new(820, 0, 0)], 80).SelectMany(unit => unit).Select(bot => bot.Bot).Order());
        Assert.Equal([3], SpreadRules.Misplaced(bots, [], [new(820, 0, 0)], 80).SelectMany(unit => unit).Select(bot => bot.Bot));
    }

    [Fact]
    public void PointsCloseToEachOtherFormOneArea()
    {
        List<List<int>> areas = MusterPlaces.Cluster([default, new(300, 0, 0), new(20, 0, 0), new(310, 0, 5)], 40);
        Assert.Equal(["0 2", "1 3"], areas.Select(area => string.Join(' ', area)));
    }

    [Theory]
    [InlineData(true, 5, true)]
    [InlineData(false, 200, true)]
    [InlineData(false, 12, false)]
    public void GroundThatIsCutOffIsNoPlaceToStart(bool complete, float reached, bool expected) =>
        Assert.Equal(expected, MusterPlaces.LeadsOut(complete, reached));

    [Fact]
    public void FollowersBelongToTheirLeaderWhereverTheyAppear()
    {
        Starter[] bots = [new(16, 1, new(50, 0, 0), 10), new(9, 1, default), new(10, 1, new(25, 0, 0)), new(15, 1, default, 9), new(17, 2, new(300, 0, 0), 13), new(13, 3, new(300, 0, 0))];
        Assert.Equal(["9 15", "10 16", "13 17"], SpreadRules.Units(bots).Select(unit => string.Join(' ', unit.Select(bot => bot.Bot))));
        Assert.Equal([10, 16], SpreadRules.TooClose(bots, [], 80).SelectMany(unit => unit).Select(bot => bot.Bot));
    }

    [Theory]
    [InlineData("Sandbox", 16)]
    [InlineData("Sandbox_high", 16)]
    [InlineData("factory4_day", 10)]
    [InlineData("bigmap", 25)]
    public void SmallMapsHoldFewerBots(string map, int most) => Assert.Equal(most, MapPlan.For(map, new MusterSettings())!.MostBots);

    [Fact]
    public void ScavsOfTheStartComeRightAfterThePmcs()
    {
        var planner = new MusterPlanner(Customs, Length, new Random(3).NextSingle);
        Assert.Null(planner.Next(new MusterView(14, 11, 0, 11, false)));
        int scavs = 0;
        int groups = 0;
        for (float time = 16; time < 50; time += 2)
        {
            if (planner.Next(new MusterView(time, 11, scavs, 11 + scavs, false, true)) is { } order)
            {
                Assert.Equal(BotGroup.Scav, order.Kind);
                Assert.InRange(order.Size, 1, 2);
                scavs += order.Size;
                groups++;
            }
        }

        Assert.Equal(14, scavs);
        Assert.InRange(groups, 7, 14);
        Assert.False(planner.Opening);

        // From here on a loss is a loss: a pause before the next group.
        Assert.Null(planner.Next(new MusterView(52, 11, 12, 23, false, true)));
    }

    [Fact]
    public void HotPlacesAttractAndTheEdgeIsKnown()
    {
        Assert.Equal(1, MusterPlaces.Heat(new(30, 0, 0), [default]));
        Assert.Equal(0.5f, MusterPlaces.Heat(new(100, 0, 0), [default]), 3);
        Assert.Equal(0, MusterPlaces.Heat(new(200, 0, 0), [default]));
        Assert.Equal(0, MusterPlaces.Heat(default, []));
        Assert.Equal(3 * MusterPlaces.Score(new(250, 0, 0), 80, [default], [], [], () => 0.5f)!.Value,
            MusterPlaces.Score(new(250, 0, 0), 80, [default], [], [], () => 0.5f, heat: 1)!.Value, 3);
        Vec3[] map = Enumerable.Range(0, 49).Select(i => new Vec3(i % 7 * 100, 0, i / 7 * 100)).ToArray();
        Assert.Equal(24, map.Count(point => MusterPlaces.IsAtEdge(point, map)));
        Assert.False(MusterPlaces.IsAtEdge(new(300, 0, 300), map));
        Assert.True(MusterPlaces.IsAtEdge(new(10, 0, 300), map));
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
    [InlineData("sandbox", 5, 13)]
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
        Assert.Equal(new HostilityPlan(95, 95), HostilityPlan.For(HostilityChoice.Balanced, 0, 0));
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

    [Theory]
    [InlineData(1, 1, 85)]
    [InlineData(1, 2, 95)]
    [InlineData(3, 3, 95)]
    [InlineData(4, 1, 100)]
    [InlineData(3, 4, 100)]
    [InlineData(6, 1, 100)]
    public void The_larger_squad_decides_whether_one_side_fights_itself(int one, int other, int percent)
    {
        float roll = 0;
        var dice = new SquadDice(() => roll);
        for (int i = 0; i < 1000; i++)
        {
            roll = i / 999f;
            dice.See(1 + (2 * i), one);
            dice.See(2 + (2 * i), other);
            bool enemies = dice.AreEnemies(1 + (2 * i), 2 + (2 * i));
            Assert.Equal(enemies, dice.AreEnemies(2 + (2 * i), 1 + (2 * i)));
        }

        Assert.Equal(1000, dice.Pairs.Decided);
        Assert.InRange(dice.Pairs.Enemies, (percent * 10) - 1, percent * 10);
    }

    [Fact]
    public void A_squad_that_grows_can_become_an_enemy_but_never_a_friend_again()
    {
        var dice = new SquadDice(() => 0.97f);
        dice.See(1, 1);
        dice.See(2, 1);
        Assert.False(dice.AreEnemies(1, 2));
        dice.See(2, 3);
        Assert.False(dice.AreEnemies(1, 2));
        dice.See(2, 4);
        Assert.True(dice.AreEnemies(1, 2));
        dice.See(2, 1);
        Assert.True(dice.AreEnemies(2, 1));
        Assert.False(dice.AreEnemies(1, 1));
        Assert.Equal((1, 1), dice.Pairs);
    }

    [Fact]
    public void Player_scavs_come_after_a_quarter_of_the_raid_alone_or_in_pairs()
    {
        var planner = new MusterPlanner(Customs, Length, new Random(4).NextSingle, 100);
        var orders = new List<(float Time, MusterOrder Order)>();
        for (float time = 0; time < Length; time += 5)
        {
            if (planner.Next(new MusterView(time, 6, 10, 16, false)) is { } order)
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
