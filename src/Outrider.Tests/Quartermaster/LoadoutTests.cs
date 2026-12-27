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
    [InlineData(30, 0.5, 0, 15)]
    [InlineData(30, 0.5, 0.9999, 40)]
    [InlineData(30, 0.01, 0, 1)]
    [InlineData(30, 0.01, 0.9999, 79)]
    [InlineData(3, 0.5, 0, 1)]
    [InlineData(79, 0.5, 0.9999, 79)]
    public void Levels_lie_around_the_player_with_exceptions(int player, double kind, double level, int expected) =>
        Assert.Equal(expected, LoadoutRules.PmcLevel(player, 1, 79, Fair, (kind, level)));

    [Fact]
    public void The_limits_of_a_map_win() => Assert.Equal(20, LoadoutRules.PmcLevel(60, 1, 20, Fair, (0.5, 0.5)));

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
