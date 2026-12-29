namespace Outrider.Core;

/// <summary>A part of the PMCs and how far their level lies from the player's.</summary>
public sealed record LevelBand(double Percent, int From, int To)
{
    public static readonly IReadOnlyList<LevelBand> Defaults = [new(80, 0, 10), new(10, -5, -1), new(5, -10, -6), new(5, 11, 20)];
}

/// <summary>PMCs wear and shoot what traders sell at their level. Everything here follows from the level of one PMC.</summary>
public static class StockRules
{
    /// <summary>Barter goods and rewards of tasks reach most players much later than the shelf they lie on.</summary>
    public const int HardToGet = 10;

    /// <summary>From here on PMCs may also have what no trader sells.</summary>
    public const int Veteran = 40;

    public const double Spread = 30;
    public const int LuckyLevels = 5;
    private const int OwnBuildsFrom = 20;
    private const int EverybodyProtectedAt = 30;

    /// <summary>The level from which a PMC may carry an offer.</summary>
    /// <param name="trader">Level that the trader asks for.</param>
    public static int LevelOf(int trader, bool barter, bool task, bool silenced, int silencersFrom)
    {
        int level = Math.Max(1, trader) + (barter || task ? HardToGet : 0);
        return silenced ? Math.Max(level, silencersFrom) : level;
    }

    /// <summary>The best class that a PMC wears.</summary>
    public static int HighestClass(int level) => level switch { < 15 => 3, < 25 => 4, < 35 => 5, _ => 6 };

    /// <summary>The poorest class that a PMC still wears when it wears armour at all.</summary>
    public static int LowestClass(int level) => level switch { < 25 => 2, < 40 => 3, _ => 4 };

    /// <summary>Guns from lower shelves are nothing for this PMC any more.</summary>
    public static int LowestShelf(int level) => Math.Max(1, (level - OwnBuildsFrom) / 2);

    public static double ArmourPercent(int level) => Rise(level, 50, 100);

    public static double HelmetPercent(int level) => Rise(level, 40, 100);

    /// <summary>Quality to aim at among the things that the level allows, 0 to 100.</summary>
    public static double Target(int level) => 35 + (Math.Clamp(level, 1, 60) * 0.65);

    /// <summary>PMCs with a gun that somebody has worked on instead of one off the shelf.</summary>
    public static double OwnBuildPercent(int level) => level < OwnBuildsFrom ? 0 : Math.Min(80, 20 + ((level - OwnBuildsFrom) * 2.5));

    private static double Rise(int level, double from, double to) => from + ((to - from) * Math.Clamp((level - 1) / (EverybodyProtectedAt - 1.0), 0, 1));
}
