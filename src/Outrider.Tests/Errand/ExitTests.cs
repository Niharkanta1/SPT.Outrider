using Outrider.Core;
using Xunit;

namespace Outrider.Tests;

public class ExitTests
{
    private static readonly ExitSettings Settings = new();

    [Theory]
    [InlineData(0, 720)]
    [InlineData(1, 1920)]
    public void Groups_of_the_start_leave_between_a_third_and_eight_minutes_before_the_end(float dice, float expected) =>
        Assert.Equal(expected, ExitRules.LeaveAt(2400, 0, dice, Settings)!.Value, 0.1f);

    [Fact]
    public void More_leave_late_than_early() => Assert.True(ExitRules.LeaveAt(2400, 0, 0.5f, Settings) > (720 + 1920) / 2);

    [Fact]
    public void Late_ones_stay_a_while() => Assert.Equal(1620, ExitRules.LeaveAt(2400, 900, 0, Settings));

    [Fact]
    public void Who_came_too_late_does_not_leave() => Assert.Null(ExitRules.LeaveAt(2400, 1500, 0, Settings));

    [Theory]
    [InlineData(1, 5)]
    [InlineData(8, 8)]
    [InlineData(420, 30)]
    public void The_wait_at_the_exit_has_limits(float exit, float expected) => Assert.Equal(expected, ExitRules.Wait(exit, Settings));

    [Fact]
    public void The_near_open_exit_wins()
    {
        Vec3[] exits = [new(10, 0, 0), new(100, 0, 0), new(900, 0, 0)];
        Assert.Equal(1, ExitRules.Choose(exits, i => i != 0, default, () => 0.5f));
        Assert.Equal(-1, ExitRules.Choose(exits, _ => false, default, () => 0.5f));
    }
}
