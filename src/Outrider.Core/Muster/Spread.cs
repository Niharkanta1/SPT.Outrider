namespace Outrider.Core;

/// <param name="Side">Bots of one side in one area share a group in the game, even when they came separately.</param>
public readonly record struct Starter(int Bot, long Side, Vec3 Position);

/// <summary>Keeps the PMC groups of the start apart. The game puts them as close as 24 m to each other.</summary>
public static class SpreadRules
{
    private const float Together = 10;
    private const float NormalDistance = 80;
    private const float Apart = 130;

    /// <summary>Bots that appeared on one spot belong together.</summary>
    public static List<List<Starter>> Units(IReadOnlyList<Starter> bots)
    {
        var units = new List<List<Starter>>();
        foreach (Starter bot in bots)
        {
            if (units.Find(unit => unit[0].Side == bot.Side && unit.Exists(other => other.Position.DistanceTo(bot.Position) <= Together)) is { } own)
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

    /// <param name="distance">Metres that bots keep from players on this map.</param>
    /// <returns>Units that need another place. The larger one of a close pair stays.</returns>
    public static List<List<Starter>> TooClose(IReadOnlyList<Starter> bots, IReadOnlyList<Vec3> players, float distance)
    {
        float apart = Apart * Math.Min(1, distance / NormalDistance);
        var kept = new List<Vec3>();
        var move = new List<List<Starter>>();
        foreach (List<Starter> unit in Units(bots).OrderByDescending(unit => unit.Count))
        {
            Vec3 place = unit[0].Position;
            if (MusterPlaces.Nearest(place, kept) < apart || MusterPlaces.Nearest(place, players) < distance)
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
