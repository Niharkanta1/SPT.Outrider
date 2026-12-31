using Outrider.Core;
using Xunit;

namespace Outrider.Tests;

public class ExitTests
{
    private static readonly ExitSettings Settings = new();

    [Theory]
    [InlineData(2400, 0, 1500)]
    [InlineData(2400, 1, 1800)]
    [InlineData(1200, 0, 600)]
    [InlineData(1200, 1, 750)]
    public void Everybody_sets_off_ten_to_fifteen_minutes_before_the_end(float length, float dice, float expected) =>
        Assert.Equal(expected, ExitRules.LeaveAt(length, 0, dice, Settings)!.Value, 0.1f);

    [Theory]
    [InlineData(2400, 1790, false)]
    [InlineData(2400, 1800, true)]
    [InlineData(1200, 590, false)]
    [InlineData(1200, 610, true)]
    public void Ten_minutes_before_the_end_nothing_else_counts(float length, float now, bool expected) =>
        Assert.Equal(expected, ExitRules.IsLastCall(length, now, Settings));

    [Theory]
    [InlineData(10, 0, 0, false, 2)]
    [InlineData(10, 1, 0, false, 1)]
    [InlineData(10, 1, 1, false, 0)]
    [InlineData(400, 0, 0, false, 0)]
    [InlineData(10, 0, 0, true, 0)]
    public void Two_groups_go_to_an_airdrop(float since, int heading, int visits, bool gone, int expected) =>
        Assert.Equal(expected, AirdropRules.Wanted(since, heading, visits, gone));

    [Theory]
    [InlineData(false, false, true)]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    [InlineData(true, true, false)]
    public void Only_one_group_goes_to_a_switch(bool open, bool othersGo, bool expected) => Assert.Equal(expected, ExitRules.GoesToSwitch(open, othersGo));

    [Theory]
    [InlineData(1700, 1759, false)]
    [InlineData(1700, 1760, true)]
    public void An_exit_opens_when_nobody_reaches_its_switch(float first, float now, bool expected) => Assert.Equal(expected, ExitRules.OpensByItself(first, now));

    [Fact]
    public void Late_ones_stay_a_moment() => Assert.Equal(1960, ExitRules.LeaveAt(2400, 1900, 0, Settings));

    [Theory]
    [InlineData(1100, false, 1700)]
    [InlineData(1250, true, 1500)]
    [InlineData(1428, true, 1608)]
    [InlineData(1700, true, 1800)]
    [InlineData(1790, true, 1850)]
    public void Late_groups_loot_something_and_go(float arrived, bool late, float latest)
    {
        Assert.Equal(late, ExitRules.IsLate(2400, arrived, Settings));
        float time = ExitRules.LeaveAt(2400, arrived, 0.5f, Settings)!.Value;
        Assert.InRange(time, 1500, latest);
        Assert.True(!late || time == latest);
    }

    [Theory]
    [InlineData(false, false, 10, 60, 50, true)]
    [InlineData(true, false, 10, 60, 50, false)]
    [InlineData(false, true, 10, 60, 50, false)]
    [InlineData(false, false, 3, 60, 50, false)]
    [InlineData(false, false, 10, 2, 50, false)]
    [InlineData(false, false, 10, 60, 8, false)]
    public void Going_home_leaves_only_lost_enemies_behind(bool visible, bool underFire, float seen, float hit, float distance, bool expected) =>
        Assert.Equal(expected, ExitRules.BreaksOff(visible, underFire, seen, hit, distance));

    [Fact]
    public void Who_came_too_late_does_not_leave() => Assert.Null(ExitRules.LeaveAt(2400, 2350, 0, Settings));

    [Theory]
    [InlineData(1, 5)]
    [InlineData(8, 8)]
    [InlineData(420, 30)]
    public void The_wait_at_the_exit_has_limits(float exit, float expected) => Assert.Equal(expected, ExitRules.Wait(exit, Settings));

    /// <summary>Exits of Interchange, and the nearest places where bots stood in recordings.</summary>
    [Theory]
    [InlineData(-321.6f, 266.7f, -272, 215)]
    [InlineData(474.8f, -434, 423, -402)]
    public void Ground_far_from_an_exit_is_found(float exitX, float exitZ, float groundX, float groundZ)
    {
        var exit = new Vec3(exitX, 0, exitZ);
        Assert.Contains(ExitRules.FarAround(exit), point => point.DistanceTo(new Vec3(groundX, 0, groundZ)) <= 9);
        float[] distances = ExitRules.FarAround(exit).Select(point => MathF.Round(point.DistanceTo(exit))).ToArray();
        Assert.Equal(distances.Order(), distances);
        Assert.InRange(distances[0], 30, ExitRules.Farthest);
    }

    [Theory]
    [InlineData("ex_interchange_pmc_sniper", true)]
    [InlineData("ex_customs_pmc_flare", true)]
    [InlineData("ex_interchange_pmc_emercom", false)]
    public void Exits_with_a_flare_are_for_players(string name, bool expected) => Assert.Equal(expected, ExitRules.NeedsFlare(name));

    [Theory]
    [InlineData("WorldEvent", true, true, true)]
    [InlineData("WorldEvent", false, true, false)]
    [InlineData("WorldEvent", true, false, false)]
    [InlineData("WorldEvent,Empty", true, true, false)]
    [InlineData("Train", true, true, false)]
    [InlineData("", true, true, false)]
    public void Bots_open_exits_that_need_nothing_but_a_switch(string requirements, bool hasSwitch, bool alone, bool expected) =>
        Assert.Equal(expected, ExitRules.NeedsOnlySwitch(requirements.Split(',', StringSplitOptions.RemoveEmptyEntries), hasSwitch, alone));

    [Fact]
    public void An_open_exit_goes_before_a_switch()
    {
        Vec3[] exits = [new(10, 0, 0), new(900, 0, 0)];
        Assert.Equal(1, ExitRules.Choose(exits, i => i == 1, i => i == 0, default, () => 0.5f));
        Assert.Equal(0, ExitRules.Choose(exits, _ => false, i => i == 0, default, () => 0.5f));
        Assert.Equal(-1, ExitRules.Choose(exits, _ => false, _ => false, default, () => 0.5f));
    }

    [Fact]
    public void The_near_open_exit_wins()
    {
        Vec3[] exits = [new(10, 0, 0), new(100, 0, 0), new(900, 0, 0)];
        Assert.Equal(1, ExitRules.Choose(exits, i => i != 0, default, () => 0.5f));
        Assert.Equal(-1, ExitRules.Choose(exits, _ => false, default, () => 0.5f));
    }
}
