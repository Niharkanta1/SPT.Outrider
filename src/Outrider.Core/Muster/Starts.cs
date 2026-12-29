namespace Outrider.Core;

/// <summary>Spreads PMC groups over the starts of players on the whole map.</summary>
public static class StartRules
{
    /// <summary>Metres that PMC groups keep from each other and from players, as far as the map has room.</summary>
    public const float Apart = 200;

    /// <summary>On a map without room for that, places this close to the best distance still count as good, so that raids differ.</summary>
    private const float NearlyBest = 0.85f;

    /// <summary>Beyond this it no longer matters how far away the others are.</summary>
    private const float FarEnough = 400;
    private const float FromScavs = 30;
    private const int Directions = 8;

    /// <summary>Around a start at the edge of the map the ground that bots can walk on may begin this far inside.</summary>
    private static readonly float[] Rings = [10, 20, 35, 50, 70, 90, 110];

    /// <summary>The start itself, then points around it, the nearest first.</summary>
    public static IEnumerable<Vec3> Around(Vec3 start)
    {
        yield return start;
        foreach (float ring in Rings)
        {
            for (int i = 0; i < Directions; i++)
            {
                float angle = i * MathF.PI * 2 / Directions;
                yield return new Vec3(start.X + (MathF.Cos(angle) * ring), start.Y, start.Z + (MathF.Sin(angle) * ring));
            }
        }
    }

    /// <param name="others">Players and PMCs that are not in this group.</param>
    /// <param name="dice">0 to 1, so that raids differ.</param>
    /// <returns>Numbers of the places, the best first. Places that are too close come last, the farthest of them first.</returns>
    public static int[] Rank(IReadOnlyList<Vec3> places, IReadOnlyList<Vec3> others, IReadOnlyList<Vec3> scavs, Func<float> dice)
    {
        float[] distances = places.Select(place => MusterPlaces.Nearest(place, others)).ToArray();
        float enough = Math.Min(Apart, distances.DefaultIfEmpty().Max() * NearlyBest);
        return Enumerable.Range(0, places.Count)
            .Select(i =>
            {
                float distance = distances[i];
                bool good = distance >= enough && MusterPlaces.Nearest(places[i], scavs) >= FromScavs;
                return (Place: i, Good: good, Score: good ? Math.Min(distance, FarEnough) * (0.6f + (0.8f * dice())) : distance);
            })
            .OrderByDescending(entry => entry.Good).ThenByDescending(entry => entry.Score).Select(entry => entry.Place).ToArray();
    }
}
