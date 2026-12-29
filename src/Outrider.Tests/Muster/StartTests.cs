using Outrider.Core;
using Xunit;

namespace Outrider.Tests;

public class StartTests
{
    [Fact]
    public void Groups_spread_over_the_whole_map_when_there_is_room()
    {
        // A ring of starts around a map of 800 m, like the ones players have.
        Vec3[] starts = Ring(24, 400);
        var random = new Random(3);
        var corners = new HashSet<int>();
        for (int raid = 0; raid < 200; raid++)
        {
            var taken = new List<Vec3> { starts[random.Next(starts.Length)] };
            for (int group = 0; group < 5; group++)
            {
                int pick = StartRules.Rank(starts, taken, [], random.NextSingle)[0];
                Assert.True(MusterPlaces.Nearest(starts[pick], taken) >= StartRules.Apart);
                taken.Add(starts[pick]);
                corners.Add(pick);
            }
        }

        Assert.Equal(starts.Length, corners.Count);
    }

    [Fact]
    public void On_a_small_map_the_groups_take_the_most_distant_places()
    {
        Vec3[] starts = [default, new(30, 0, 0), new(90, 0, 0), new(100, 0, 0)];
        for (int i = 0; i <= 10; i++)
        {
            Assert.Contains(StartRules.Rank(starts, [default], [], () => i / 10f)[0], new[] { 2, 3 });
        }

        Assert.Equal([3, 2, 1, 0], StartRules.Rank(starts, [default], [], () => 0.5f));
        Assert.Empty(StartRules.Rank([], [default], [], () => 0.5f));
    }

    [Fact]
    public void A_scav_next_to_a_start_only_matters_while_there_is_another_one()
    {
        Vec3[] starts = [new(300, 0, 0), new(500, 0, 0)];
        Assert.Equal([0, 1], StartRules.Rank(starts, [default], [new(505, 0, 0)], () => 0.5f));
        Assert.Equal(2, StartRules.Rank(starts, [default], [new(505, 0, 0), new(300, 0, 5)], () => 0.5f).Length);
    }

    [Fact]
    public void Ground_is_looked_for_at_the_start_first_and_then_farther_away()
    {
        var start = new Vec3(100, 5, 100);
        float[] distances = StartRules.Around(start).Select(point => point.DistanceTo(start)).ToArray();
        Assert.Equal(0, distances[0]);
        Assert.Equal(distances.Select(value => MathF.Round(value)).Order(), distances.Select(value => MathF.Round(value)));
        Assert.InRange(distances[^1], 100, 120);
    }

    private static Vec3[] Ring(int count, float radius) =>
        Enumerable.Range(0, count).Select(i => new Vec3(MathF.Cos(i * MathF.Tau / count) * radius, 0, MathF.Sin(i * MathF.Tau / count) * radius)).ToArray();
}
