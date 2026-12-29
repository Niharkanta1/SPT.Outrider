namespace Outrider.Core;

public enum LoadoutPreset
{
    Fair,
    Hardcore,
    Relaxed,

    /// <summary>The server's own choice, untouched.</summary>
    Server,
}

/// <param name="Spread">How far the quality of gear usually lies from the target, in points of 100.</param>
/// <param name="LuckyFind">Bots that get one kind of gear from up to two tiers higher, in percent.</param>
/// <param name="StockLevels">Levels by which the traders' stock for PMCs is better or worse than their own level.</param>
/// <param name="PoorDay">PMCs that come about one tier lower, in percent.</param>
public sealed record LoadoutSettings(double Spread = 12, double LuckyFind = 5, double PoorDay = 10, int StockLevels = 0)
{
    public static LoadoutSettings? For(LoadoutPreset preset) => preset switch
    {
        LoadoutPreset.Fair => new(),
        LoadoutPreset.Hardcore => new(10, LuckyFind: 10, StockLevels: 5),
        LoadoutPreset.Relaxed => new(12, LuckyFind: 3, StockLevels: -5),
        _ => null,
    };
}

/// <summary>Which quality of gear fits a level, and how likely each item becomes. Quality runs from 0 to 100 within one kind of item.</summary>
public static class LoadoutRules
{
    public const double LuckyBonus = 30;
    public const double PoorMalus = 16;
    private const int LeastChoices = 3;

    /// <summary>An item counts as a real choice when it keeps at least this part of its weight.</summary>
    private const double StillLikely = 0.1;
    private const double LowestScavTarget = 8;
    private const double HighestScavTarget = 25;
    private const int ScavsBestAt = 40;

    /// <summary>Middle of each tier: level and target. Between them the target moves smoothly.</summary>
    private static readonly (double Level, double Target)[] Tiers = [(1, 8), (5, 15), (14.5, 32), (24.5, 48), (35.5, 63), (48, 77), (60, 88)];

    public static double PmcTarget(int level)
    {
        for (int i = 1; i < Tiers.Length; i++)
        {
            if (level <= Tiers[i].Level)
            {
                double share = Math.Clamp((level - Tiers[i - 1].Level) / (Tiers[i].Level - Tiers[i - 1].Level), 0, 1);
                return Tiers[i - 1].Target + ((Tiers[i].Target - Tiers[i - 1].Target) * share);
            }
        }

        return Tiers[^1].Target;
    }

    public static double ScavTarget(int playerLevel) =>
        LowestScavTarget + ((HighestScavTarget - LowestScavTarget) * Math.Clamp((playerLevel - 1) / (double)(ScavsBestAt - 1), 0, 1));

    /// <summary>No PMC is ever outside these ranges, whatever the preset or the map says.</summary>
    /// <param name="highest">The highest level of the game.</param>
    /// <param name="band">0 to 1, chooses the range.</param>
    /// <param name="dice">0 to 1, chooses the level in it.</param>
    public static int PmcLevel(int player, int highest, IReadOnlyList<LevelBand> bands, double band, double dice)
    {
        double left = band * bands.Sum(range => Math.Max(0, range.Percent));
        LevelBand chosen = bands[^1];
        foreach (LevelBand range in bands)
        {
            left -= Math.Max(0, range.Percent);
            if (left < 0)
            {
                chosen = range;
                break;
            }
        }

        int from = Math.Clamp(player + Math.Min(chosen.From, chosen.To), 1, highest);
        int to = Math.Clamp(player + Math.Max(chosen.From, chosen.To), from, highest);
        return Math.Min(from + (int)(dice * (to - from + 1)), to);
    }

    /// <summary>Turns ratings of any scale into quality: the worst item gets 0, the best one 100, equal ones the same.</summary>
    public static double[] Quality(IReadOnlyList<double> ratings)
    {
        double[] sorted = ratings.Order().ToArray();
        return ratings.Select(rating =>
        {
            int first = Array.BinarySearch(sorted, rating);
            int last = first;
            while (first > 0 && sorted[first - 1] == rating)
            {
                first--;
            }

            while (last < sorted.Length - 1 && sorted[last + 1] == rating)
            {
                last++;
            }

            return sorted.Length < 2 || sorted[0] == sorted[^1] ? 50 : (first + last) * 50.0 / (sorted.Length - 1);
        }).ToArray();
    }

    /// <summary>Makes items near the target likely and others rare. Some choice always stays.</summary>
    /// <param name="items">Normal weight and quality of each item.</param>
    /// <returns>New weights in the same order, the highest 1000. An item without a weight stays without one.</returns>
    public static double[] Weigh(IReadOnlyList<(double Weight, double Quality)> items, double target, double spread)
    {
        int possible = items.Count(item => item.Weight > 0);
        double[] weights;
        while (true)
        {
            weights = items.Select(item => Closeness(item.Quality - target, spread)).ToArray();
            int choices = items.Where((item, i) => item.Weight > 0 && weights[i] >= StillLikely).Count();
            if (choices >= Math.Min(LeastChoices, possible) || spread > 200)
            {
                break;
            }

            spread *= 1.3;
        }

        // The normal weights span a factor of thousands and would drown the target, so only their order of size counts.
        for (int i = 0; i < weights.Length; i++)
        {
            weights[i] *= items[i].Weight > 0 ? Math.Sqrt(items[i].Weight) : 0;
        }

        double highest = weights.DefaultIfEmpty(0).Max();
        return highest <= 0 ? items.Select(item => item.Weight).ToArray() : weights.Select(weight => weight / highest * 1000).ToArray();
    }

    private static double Closeness(double distance, double spread) => Math.Exp(-(distance * distance) / (2 * spread * spread));
}

/// <summary>Ratings of single items from their own data. Only the order within one kind matters.</summary>
public static class GearRatings
{
    /// <summary>Penetration decides against armour; damage counts for little unless there are many pellets.</summary>
    public static double Ammo(double penetration, double damage, double pellets) =>
        penetration + (Math.Min(damage * Math.Max(1, pellets), 220) / 20);

    /// <summary>What it fires counts most: a slow rifle that goes through plates is no beginner's weapon.</summary>
    /// <param name="bestAmmo">Rating of the best ammunition that fits.</param>
    /// <param name="fireRate">Rounds per minute; 0 when it cannot fire automatically.</param>
    public static double Weapon(double bestAmmo, double fireRate, double recoil, double ergonomics) =>
        (bestAmmo * 2.5) + (Math.Min(fireRate, 1000) / 40) + (ergonomics / 20) - (Math.Min(recoil, 600) / 60);

    /// <param name="armourClass">Highest class of plates or shell.</param>
    /// <param name="protectedParts">Places with protection.</param>
    public static double Armour(double armourClass, double protectedParts, double cells) => (armourClass * 100) + (protectedParts * 5) + (cells / 10);
}

/// <summary>What a bot needs to last a fight.</summary>
public static class SupplyRules
{
    /// <summary>Raises every lower number to the least one. How often it gets more stays the same.</summary>
    /// <param name="weights">Weight of each number of magazines.</param>
    public static Dictionary<double, double> AtLeast(IReadOnlyDictionary<double, double> weights, int least)
    {
        var raised = new Dictionary<double, double>();
        foreach ((double count, double weight) in weights)
        {
            double number = Math.Max(count, least);
            raised[number] = raised.GetValueOrDefault(number) + weight;
        }

        return raised.Values.Sum() > 0 ? raised : new Dictionary<double, double> { [least] = 1 };
    }

    /// <summary>A PMC carries one gun, and only sometimes a pistol besides.</summary>
    /// <param name="chances">Percent per slot, changed in place. The bot's own copy.</param>
    /// <param name="percent">PMCs with a second gun; below 0 the server's own numbers stay.</param>
    public static void LimitGuns(IDictionary<string, double> chances, double percent)
    {
        if (percent < 0)
        {
            return;
        }

        chances["FirstPrimaryWeapon"] = 100;
        chances["SecondPrimaryWeapon"] = 0;
        chances["Holster"] = Math.Min(percent, 100);
    }

    public const int LeastLoose = 20;
    private const int MostLoose = 30;

    /// <summary>Loose rounds of a bot next to its magazines: 20 to 30 for its first gun, or one stack where a stack holds less.</summary>
    /// <returns>The share of a full stack, which is how the server counts.</returns>
    public static double LooseShare(int stack, double dice) =>
        stack <= 0 ? 1 : Math.Min(1, (LeastLoose + (int)(dice * (MostLoose - LeastLoose + 1))) / (double)stack);
}
