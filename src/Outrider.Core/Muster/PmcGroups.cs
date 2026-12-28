using System.Globalization;

namespace Outrider.Core;

/// <summary>How many PMCs come together, at the start and later.</summary>
public static class PmcGroups
{
    /// <summary>Shares of groups of one, two, three and four.</summary>
    public static readonly float[] Shares = [0.25f, 0.35f, 0.25f, 0.15f];

    private const int Entries = 20;

    public static float Average { get; } = Shares.Select((share, i) => share * (i + 1)).Sum();

    /// <summary>The number of followers in the form of the map files, where the game picks one entry by chance.</summary>
    public static string Followers { get; } = string.Join(",", Shares.SelectMany((share, i) => Enumerable.Repeat(i, (int)MathF.Round(share * Entries))));

    /// <summary>Factory has no room for squads, and special maps have their own rules.</summary>
    public static bool Fit(string map) =>
        MapPlan.For(map, new MusterSettings()) is not null && !map.StartsWith("factory", StringComparison.OrdinalIgnoreCase);

    /// <summary>The factor for the chance of every group of a map, so that as many PMCs come as before.</summary>
    /// <param name="groups">Chance in percent and followers of each group, as the map file has them.</param>
    public static double Scale(IEnumerable<(double Chance, string? Followers)> groups)
    {
        double before = 0;
        double after = 0;
        foreach ((double chance, string? followers) in groups)
        {
            before += chance * (1 + Mean(followers));
            after += chance * Average;
        }

        return after == 0 ? 1 : Math.Min(1, before / after);
    }

    private static double Mean(string? followers) =>
        (followers ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(entry => double.TryParse(entry, CultureInfo.InvariantCulture, out double count) ? count : 0).DefaultIfEmpty(0).Average();
}
