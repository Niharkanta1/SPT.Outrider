namespace Outrider.Core;

/// <summary>Who is on a map when the raid begins.</summary>
/// <param name="Pmcs">Fewest and most PMCs, not counting players.</param>
/// <param name="StartScavs">Ordinary scavs in the first moment, snipers not counted. More come during the raid.</param>
/// <param name="Bosses">Chance of each boss in percent, by the game's name. Bosses that are not listed do not come.</param>
public sealed record MapStart(int[] Pmcs, int StartScavs, Dictionary<string, double> Bosses)
{
    public int FewestPmcs => Math.Max(0, Pmcs is { Length: > 0 } ? Pmcs.Min() : 0);

    public int MostPmcs => Math.Max(0, Pmcs is { Length: > 0 } ? Pmcs.Max() : 0);
}

/// <summary>The start of a raid by map, chosen by the user. The config file of the server part can replace it.</summary>
public static class MapStarts
{
    private const string Cultists = "sectantPriest";
    private const string Goons = "bossKnight";
    private const string Partisan = "bossPartisan";
    private const string Tagilla = "bossTagilla";
    private const string Kolontay = "bossKolontay";

    /// <summary>The map files have no place for them, so they take that of the Goons.</summary>
    public const string Bloodhounds = "arenaFighterEvent";

    /// <summary>Shares of single PMCs and pairs where squads do not fit.</summary>
    private static readonly float[] Small = [0.6f, 0.4f];

    public static IReadOnlyDictionary<string, MapStart> Defaults { get; } = new Dictionary<string, MapStart>
    {
        ["bigmap"] = new([8, 10], 5, new() { ["bossBully"] = 30, [Goons] = 30, [Partisan] = 30, [Cultists] = 15, [Bloodhounds] = 5 }),
        ["factory4_day"] = new([5, 7], 3, new() { [Tagilla] = 30 }),
        ["factory4_night"] = new([5, 7], 3, new() { [Tagilla] = 30, [Cultists] = 20 }),
        ["interchange"] = new([9, 13], 5, new() { ["bossKilla"] = 30 }),
        ["laboratory"] = new([7, 9], 0, []),
        ["lighthouse"] = new([7, 10], 5, new() { ["bossZryachiy"] = 100, [Goons] = 30, [Partisan] = 30 }),
        ["rezervbase"] = new([8, 10], 5, new() { ["bossGluhar"] = 30 }),
        ["sandbox"] = new([8, 11], 5, []),
        ["sandbox_high"] = new([8, 11], 5, new() { [Cultists] = 44, [Kolontay] = 30 }),
        ["shoreline"] = new([9, 13], 5, new() { ["bossSanitar"] = 30, [Goons] = 30, [Partisan] = 30, [Cultists] = 15 }),
        ["tarkovstreets"] = new([7, 10], 5, new() { ["bossBoar"] = 30, ["bossBoarSniper"] = 100, [Kolontay] = 30 }),
        ["woods"] = new([9, 13], 5, new() { ["bossKojaniy"] = 30, [Goons] = 30, [Partisan] = 30, [Cultists] = 15, [Bloodhounds] = 5 }),
    };

    public static MapStart? Find(IReadOnlyDictionary<string, MapStart> maps, string map) =>
        maps.FirstOrDefault(entry => entry.Key.Equals(map, StringComparison.OrdinalIgnoreCase)).Value;

    /// <summary>Bosses, cultists and Bloodhounds. The same list of the map files also holds PMCs, raiders and Rogues.</summary>
    public static bool IsBoss(string? name) => name is not null
        && (name.StartsWith("boss", StringComparison.OrdinalIgnoreCase) || name is Cultists or Bloodhounds);

    /// <summary>Groups that together are exactly as many PMCs as drawn.</summary>
    public static List<int> Groups(MapStart start, bool squads, Func<double> dice)
    {
        int left = Math.Min(start.MostPmcs, start.FewestPmcs + (int)(dice() * (start.MostPmcs - start.FewestPmcs + 1)));
        float[] shares = squads ? PmcGroups.Shares : Small;
        var groups = new List<int>();
        while (left > 0)
        {
            double roll = dice() * shares.Sum();
            int size = 1;
            while (size < shares.Length && roll >= shares[size - 1])
            {
                roll -= shares[size - 1];
                size++;
            }

            groups.Add(Math.Min(size, left));
            left -= groups[^1];
        }

        return groups;
    }

    /// <summary>Spreads the scavs of the start over the waves of the map, every wave once before any gets a second one.</summary>
    public static int[] Share(int scavs, int waves, Func<double> dice)
    {
        var counts = new int[waves];
        for (int i = 0; waves > 0 && i < scavs; i++)
        {
            int least = counts.Min();
            int[] open = Enumerable.Range(0, waves).Where(wave => counts[wave] == least).ToArray();
            counts[open[Math.Min(open.Length - 1, (int)(dice() * open.Length))]]++;
        }

        return counts;
    }
}
