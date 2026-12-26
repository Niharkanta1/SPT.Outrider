using Outrider.Core;
using Xunit;

namespace Outrider.Tests;

public class JourneyTests
{
    private static readonly Vec3 Goal = new(30, 0, 0);

    private static Journey New() => new(default, Goal, 0, new JourneySettings());

    private static Vec3 X(float x) => new(x, 0, 0);

    /// <summary>Runs until the end. The bot walks 0.7 m/s unless it is blocked.</summary>
    private static List<JourneyOrder> Run(Journey journey, Func<float, bool> blocked, Func<bool>? found = null, bool atDoor = false)
    {
        var orders = new List<JourneyOrder>();
        float x = 0;
        for (int i = 0; i < 20_000 && !journey.Finished; i++)
        {
            float time = i * 0.1f;
            JourneyOrder order = journey.Tick(time, X(x), atDoor);
            if (order is JourneyOrder.Search)
            {
                journey.Searched(time, found?.Invoke() ?? true);
            }

            if (order is JourneyOrder.Search or JourneyOrder.StepAside)
            {
                orders.Add(order);
            }

            x += blocked(time) ? 0 : 0.07f;
        }

        return orders;
    }

    [Fact]
    public void WalksToTheGoalWithOneSearch()
    {
        Journey journey = New();
        Assert.Equal([JourneyOrder.Search], Run(journey, _ => false));
        Assert.Equal(JourneyResult.Arrived, journey.Result);
        Assert.Equal(0, journey.Recoveries);
    }

    [Fact]
    public void SearchesAgainThenStepsAsideThenGivesUp()
    {
        Journey journey = New();
        Assert.Equal(
            [
                JourneyOrder.Search, JourneyOrder.Search, JourneyOrder.StepAside, JourneyOrder.Search,
                JourneyOrder.StepAside, JourneyOrder.Search,
            ],
            Run(journey, _ => true));
        Assert.Equal(JourneyResult.Stuck, journey.Result);
        Assert.Equal(3, journey.Recoveries);
    }

    [Fact]
    public void ShortBlockageIsRecovered()
    {
        Journey journey = New();
        Run(journey, time => time is > 5 and < 10);
        Assert.Equal(JourneyResult.Arrived, journey.Result);
        Assert.Equal(1, journey.Recoveries);
    }

    [Fact]
    public void WaitsLongerAtADoor()
    {
        Journey journey = New();
        Run(journey, time => time is > 5 and < 11, atDoor: true);
        Assert.Equal(JourneyResult.Arrived, journey.Result);
        Assert.Equal(0, journey.Recoveries);
    }

    [Fact]
    public void GivesUpWithoutAPathAfterThreeSearches()
    {
        Journey journey = New();
        Assert.Equal(3, Run(journey, _ => true, () => false).Count);
        Assert.Equal(JourneyResult.NoPath, journey.Result);
    }

    [Fact]
    public void RecoveriesAreLimitedEvenWithSomeProgress()
    {
        var journey = new Journey(default, new Vec3(1000, 0, 0), 0, new JourneySettings());
        Run(journey, time => time % 20 > 10);
        Assert.Equal(JourneyResult.Stuck, journey.Result);
        Assert.Equal(8, journey.Recoveries);
    }

    [Fact]
    public void WaitingForTheQueueIsNotStanding()
    {
        Journey journey = New();
        Assert.Equal(JourneyOrder.Search, journey.Tick(0, default, false));
        Assert.Equal(JourneyOrder.Continue, journey.Tick(20, default, false));
        journey.Searched(20, true);
        Assert.Equal(JourneyOrder.Continue, journey.Tick(22, default, false));
    }

    [Fact]
    public void LongWayIsWalkedInParts()
    {
        var journey = new Journey(default, new Vec3(100, 0, 0), 0, new JourneySettings());
        float x = 0;
        int searches = 0;
        for (int i = 0; i < 20_000 && !journey.Finished; i++, x += 0.07f)
        {
            if (journey.Tick(i * 0.1f, X(x), false) == JourneyOrder.Search)
            {
                searches++;
                journey.Searched(i * 0.1f, true, x + 40 < 100 ? X(x + 40) : null);
            }
        }

        Assert.Equal(JourneyResult.Arrived, journey.Result);
        Assert.Equal(3, searches);
        Assert.Equal(2, journey.Stages);
        Assert.Equal(0, journey.Recoveries);
    }

    [Fact]
    public void EndlessPartsCountAsNoPath()
    {
        var journey = new Journey(default, new Vec3(1000, 0, 0), 0, new JourneySettings());
        for (int i = 0; i < 100 && !journey.Finished; i++)
        {
            if (journey.Tick(i, default, false) == JourneyOrder.Search)
            {
                journey.Searched(i, true, new Vec3(1, 0, 0));
            }
        }

        Assert.Equal(JourneyResult.NoPath, journey.Result);
    }

    [Fact]
    public void AlwaysEnds()
    {
        Journey journey = New();
        Assert.Equal(JourneyOrder.Search, journey.Tick(0, default, false));
        Assert.Equal(JourneyOrder.Finished, journey.Tick(500, default, false));
        Assert.Equal(JourneyResult.TimedOut, journey.Result);
    }
}
