namespace Outrider.Core;

/// <summary>How one bot did in a scene.</summary>
/// <param name="Good">Null when the scene could not be set up, which says nothing about the feature.</param>
public sealed record SceneOutcome(bool? Good, string Detail);

public enum WaveVerdict
{
    /// <summary>No scene could be set up.</summary>
    NotTested,
    Failed,

    /// <summary>It works, but not every time.</summary>
    Partly,
    Passed,
}

/// <summary>Results of one wave of the scripted test.</summary>
public sealed class WaveReport(string name, float start)
{
    private readonly List<(int Bot, SceneOutcome Outcome)> _outcomes = [];

    public string Name { get; } = name;

    public float Start { get; } = start;

    public float End { get; set; } = start;

    public int Ordered { get; set; }

    public int Arrived { get; set; }

    /// <summary>Seconds from the order until the last bot was there.</summary>
    public float SpawnSeconds { get; set; }

    public double LongestFrameMs { get; set; }

    public IReadOnlyList<(int Bot, SceneOutcome Outcome)> Outcomes => _outcomes;

    public int Tested => _outcomes.Count(entry => entry.Outcome.Good is not null);

    public int Good => _outcomes.Count(entry => entry.Outcome.Good == true);

    public WaveVerdict Verdict => Tested == 0 ? WaveVerdict.NotTested
        : Good == Tested ? WaveVerdict.Passed
        : Good == 0 ? WaveVerdict.Failed
        : WaveVerdict.Partly;

    /// <param name="bot">0 for the wave as a whole.</param>
    public void Add(int bot, SceneOutcome outcome) => _outcomes.Add((bot, outcome));
}

/// <summary>What the surroundings of a spot offer to the scenes of the scripted test. Counting stops at what is needed.</summary>
/// <param name="Open">Places in sight, for fights.</param>
/// <param name="Hidden">Places close by but out of sight.</param>
/// <param name="Quiet">Places far away and out of sight.</param>
/// <param name="Trips">Walks between two quiet places.</param>
/// <param name="Covers">Cover with an edge to peek around.</param>
public sealed record StageOffer(int Open, int Hidden, int Quiet, int Trips, int Covers)
{
    public static StageOffer Needed { get; } = new(3, 2, 3, 2, 4);

    public bool Complete => Score >= 5;

    /// <summary>One point for every kind that is fully there. Without an open place nothing can be tested well.</summary>
    public float Score => Open == 0 ? 0
        : Share(Open, Needed.Open) + Share(Hidden, Needed.Hidden) + Share(Quiet, Needed.Quiet) + Share(Trips, Needed.Trips) + Share(Covers, Needed.Covers);

    private static float Share(int found, int needed) => found >= needed ? 1 : (float)found / needed;
}

public static class SpawnChoice
{
    /// <summary>
    /// Picks spawn points for a group: near the wanted place but not in sight of it, all in one area so that the group stays together.
    /// </summary>
    /// <param name="areas">The points of every area.</param>
    /// <returns>The area and one of its points per bot; points repeat when there are too few. Null without any point.</returns>
    public static (int Area, int[] Points)? Pick(IReadOnlyList<IReadOnlyList<Vec3>> areas, Vec3 near, int count, float closest)
    {
        (int Area, int[] Points)? best = null;
        float lowest = float.MaxValue;
        for (int area = 0; area < areas.Count; area++)
        {
            IReadOnlyList<Vec3> points = areas[area];
            if (points.Count == 0)
            {
                continue;
            }

            int[] order = Enumerable.Range(0, points.Count).OrderBy(i => Cost(points[i])).Take(count).ToArray();

            // Too few points means bots inside each other, so a bigger area may be further away.
            float cost = order.Average(i => Cost(points[i])) + ((count - order.Length) * 25);
            if (cost < lowest)
            {
                lowest = cost;
                best = (area, Enumerable.Range(0, count).Select(i => order[i % order.Length]).ToArray());
            }
        }

        return best;

        float Cost(Vec3 point)
        {
            float distance = point.DistanceTo(near);
            return distance < closest ? 1000 + closest - distance : distance;
        }
    }
}
