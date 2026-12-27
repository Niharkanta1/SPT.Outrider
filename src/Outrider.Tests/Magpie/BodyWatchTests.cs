using Outrider.Core;
using Xunit;

namespace Outrider.Tests;

public class BodyWatchTests
{
    [Fact]
    public void An_ordinary_search_is_left_alone() => Assert.False(Stay(new BodyWatch(), body: 1, from: 0, seconds: 55));

    [Fact]
    public void A_search_that_does_not_end_is_enough_at_some_time() => Assert.True(Stay(new BodyWatch(), body: 1, from: 0, seconds: 80));

    [Fact]
    public void Visits_to_the_same_body_add_up_without_the_time_between_them()
    {
        var watch = new BodyWatch();
        Assert.False(Stay(watch, body: 1, from: 0, seconds: 50));
        Assert.False(Stay(watch, body: 1, from: 200, seconds: 20));
        Assert.True(Stay(watch, body: 1, from: 400, seconds: 10));
    }

    [Fact]
    public void Another_body_starts_anew()
    {
        var watch = new BodyWatch();
        Assert.False(Stay(watch, body: 1, from: 0, seconds: 60));
        Assert.False(Stay(watch, body: 2, from: 61, seconds: 60));
    }

    private static bool Stay(BodyWatch watch, long body, float from, int seconds)
    {
        bool enough = false;
        for (int i = 0; i <= seconds; i++)
        {
            enough = watch.IsEnough(7, body, from + i);
        }

        return enough;
    }
}
