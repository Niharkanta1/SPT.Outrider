namespace Outrider.Core;

/// <param name="Side">Bots of one side in one area share a group in the game, even when they came separately.</param>
/// <param name="Leader">The bot it follows, or 0. The game may set followers down 50 m away from their leader.</param>
public readonly record struct Starter(int Bot, long Side, Vec3 Position, int Leader = 0);

/// <summary>Keeps the PMC groups of the start apart. The game puts them as close as 24 m to each other.</summary>
public static class SpreadRules
{
    private const float Together = 10;
    private const float NormalDistance = 80;
    private const float AtStart = 15;

    /// <summary>Leaders and their followers belong together, and so do bots that appeared on one spot. Leaders come first.</summary>
    public static List<List<Starter>> Units(IReadOnlyList<Starter> bots)
    {
        var units = new List<List<Starter>>();
        foreach (Starter bot in bots.OrderBy(bot => bot.Leader != 0))
        {
            if (bot.Leader != 0 && units.Find(unit => unit.Exists(other => other.Bot == bot.Leader)) is { } squad)
            {
                squad.Add(bot);
            }
            else if (units.Find(unit => unit[0].Side == bot.Side && unit.Exists(other => other.Position.DistanceTo(bot.Position) <= Together)) is { } own)
            {
                own.Add(bot);
            }
            else
            {
                units.Add([bot]);
            }
        }

        return units;
    }

    /// <summary>
    /// The game puts its PMCs at the starts of player scavs, some in the middle of the map. Players start elsewhere, mostly at the edge.
    /// </summary>
    /// <param name="starts">Where players may start as PMCs; none when the map does not tell.</param>
    /// <returns>Units that need another place, because they are not at such a start or are too close to somebody.</returns>
    public static List<List<Starter>> Misplaced(IReadOnlyList<Starter> bots, IReadOnlyList<Vec3> starts, IReadOnlyList<Vec3> players, float distance)
    {
        List<List<Starter>> move = TooClose(bots, players, distance);
        if (starts.Count > 0)
        {
            var known = move.Select(unit => unit[0].Bot).ToHashSet();
            move.AddRange(Units(bots).Where(unit => !known.Contains(unit[0].Bot) && MusterPlaces.Nearest(unit[0].Position, starts) > AtStart));
        }

        return move;
    }

    /// <param name="distance">Metres that bots keep from players on this map.</param>
    /// <returns>Units that need another place. The larger one of a close pair stays.</returns>
    public static List<List<Starter>> TooClose(IReadOnlyList<Starter> bots, IReadOnlyList<Vec3> players, float distance)
    {
        float apart = StartRules.Apart * Math.Min(1, distance / NormalDistance);
        var kept = new List<Vec3>();
        var move = new List<List<Starter>>();
        foreach (List<Starter> unit in Units(bots).OrderByDescending(unit => unit.Count))
        {
            Vec3 place = unit[0].Position;
            if (MusterPlaces.Nearest(place, kept) < apart || MusterPlaces.Nearest(place, players) < Math.Max(apart, distance))
            {
                move.Add(unit);
            }
            else
            {
                kept.Add(place);
            }
        }

        return move;
    }
}
