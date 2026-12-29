using Outrider.Core;
using Xunit;

namespace Outrider.Tests;

public class LoadoutTests
{
    private static readonly LoadoutSettings Fair = LoadoutSettings.For(LoadoutPreset.Fair)!;

    [Fact]
    public void The_target_rises_with_every_level()
    {
        double[] targets = Enumerable.Range(1, 79).Select(LoadoutRules.PmcTarget).ToArray();
        Assert.Equal(8, targets[0]);
        Assert.Equal(88, targets[^1]);
        Assert.All(targets.Zip(targets.Skip(1)), pair => Assert.InRange(pair.Second - pair.First, 0, 2));
    }

    [Theory]
    [InlineData(1, 8)]
    [InlineData(40, 25)]
    [InlineData(79, 25)]
    public void Scavs_stay_cheap(int level, double target) => Assert.Equal(target, LoadoutRules.ScavTarget(level), 0.01);

    [Theory]
    [InlineData(4, 0, 0, 4)]
    [InlineData(4, 0.79, 0.9999, 14)]
    [InlineData(4, 0.85, 0, 1)]
    [InlineData(4, 0.92, 1, 1)]
    [InlineData(4, 1, 1, 24)]
    [InlineData(30, 0.85, 0, 25)]
    [InlineData(30, 0.92, 0, 20)]
    [InlineData(30, 0.96, 0, 41)]
    [InlineData(79, 1, 1, 79)]
    public void Levels_follow_the_ranges_around_the_player(int player, double band, double dice, int expected) =>
        Assert.Equal(expected, LoadoutRules.PmcLevel(player, 79, LevelBand.Defaults, band, dice));

    [Fact]
    public void Four_of_five_pmcs_are_at_or_up_to_ten_levels_above_the_player()
    {
        var random = new Random(3);
        int[] levels = Enumerable.Range(0, 20000).Select(_ => LoadoutRules.PmcLevel(30, 79, LevelBand.Defaults, random.NextDouble(), random.NextDouble())).ToArray();
        Assert.InRange(levels.Count(level => level is >= 30 and <= 40) / 20000.0, 0.78, 0.82);
        Assert.InRange(levels.Count(level => level < 30) / 20000.0, 0.13, 0.17);
        Assert.InRange(levels.Count(level => level > 40) / 20000.0, 0.04, 0.06);
        Assert.Equal((20, 50), (levels.Min(), levels.Max()));
    }

    [Theory]
    [InlineData(0, false, false, false, 1)]
    [InlineData(8, false, false, false, 8)]
    [InlineData(1, true, false, false, 11)]
    [InlineData(8, false, true, false, 18)]
    [InlineData(1, false, false, true, 20)]
    [InlineData(36, false, false, true, 36)]
    public void Offers_that_are_hard_to_get_come_later(int trader, bool barter, bool task, bool silenced, int expected) =>
        Assert.Equal(expected, StockRules.LevelOf(trader, barter, task, silenced, 20));

    [Fact]
    public void Beginners_wear_little_and_veterans_everything()
    {
        Assert.Equal([3, 3, 4, 5, 6], new[] { 1, 14, 15, 25, 35 }.Select(StockRules.HighestClass));
        Assert.All(Enumerable.Range(1, 79), level => Assert.True(StockRules.LowestClass(level) <= StockRules.HighestClass(level) && StockRules.LowestShelf(level) < Math.Max(2, level)));
        Assert.Equal(50, StockRules.ArmourPercent(1));
        Assert.Equal(100, StockRules.ArmourPercent(30));
        Assert.Equal(0, StockRules.OwnBuildPercent(19));
        Assert.Equal(80, StockRules.OwnBuildPercent(79));
        Assert.InRange(StockRules.Target(79), 70, 80);
    }

    [Fact]
    public void Quality_is_the_rank_and_equal_items_share_it()
    {
        Assert.Equal([0, 50, 50, 100], LoadoutRules.Quality([1, 7, 7, 9000]));
        Assert.Equal([50, 50], LoadoutRules.Quality([3, 3]));
        Assert.Equal([50], LoadoutRules.Quality([3]));
        Assert.Empty(LoadoutRules.Quality([]));
    }

    [Theory]
    [InlineData(15)]
    [InlineData(48)]
    [InlineData(77)]
    public void The_average_quality_lies_near_the_target(double target)
    {
        var random = new Random(5);
        (double Weight, double Quality)[] items = Enumerable.Range(0, 60).Select(i => (Math.Pow(10, random.NextDouble() * 3), i * 100 / 59.0)).ToArray();
        double[] weights = LoadoutRules.Weigh(items, target, 12);
        double average = items.Select((item, i) => item.Quality * weights[i]).Sum() / weights.Sum();
        Assert.InRange(average, target - 6, target + 6);
    }

    [Fact]
    public void Some_choice_always_stays()
    {
        double[] weights = LoadoutRules.Weigh([(1, 0), (1, 2), (1, 4), (0, 90)], 90, 12);
        Assert.Equal(3, weights.Count(weight => weight >= 100));
        Assert.Equal(0, weights[3]);
        Assert.Equal([0, 0], LoadoutRules.Weigh([(0, 10), (0, 20)], 50, 12));
        Assert.Empty(LoadoutRules.Weigh([], 50, 12));
    }

    [Fact]
    public void Better_items_get_higher_ratings()
    {
        Assert.True(GearRatings.Ammo(53, 45, 1) > GearRatings.Ammo(20, 60, 1));
        Assert.True(GearRatings.Weapon(50, 800, 100, 50) > GearRatings.Weapon(20, 0, 300, 70));
        Assert.True(GearRatings.Weapon(45, 0, 200, 40) > GearRatings.Weapon(28, 900, 60, 70));
        Assert.True(GearRatings.Armour(5, 3, 0) > GearRatings.Armour(4, 10, 20));
    }

    [Fact]
    public void The_server_preset_changes_nothing() => Assert.Null(LoadoutSettings.For(LoadoutPreset.Server));
}
