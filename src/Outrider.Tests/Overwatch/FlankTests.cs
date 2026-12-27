using Outrider.Core;
using Xunit;

namespace Outrider.Tests;

public class FlankTests
{
    private static readonly FlankSettings Settings = new();
    private static readonly Vec3 Enemy = new(0, 5, 0);
    private static readonly Vec3 Helper = new(0, 0, 40);

    [Theory]
    [InlineData(30, 30)]
    [InlineData(-30, 30)]
    public void Places_lie_beside_the_enemy_on_the_bots_own_side(float x, float z)
    {
        Vec3[] places = FlankRules.Places(new Vec3(x, 0, z), Helper, Enemy, 0).ToArray();
        Assert.NotEmpty(places);
        Assert.All(places, place =>
        {
            Assert.Equal(MathF.Sign(x), MathF.Sign(place.X));
            Assert.InRange(MathF.Sqrt((place.X * place.X) + (place.Z * place.Z)), 14.9f, 25.1f);
            float angle = MathF.Atan2(MathF.Abs(place.X), place.Z) * 180 / MathF.PI;
            Assert.InRange(angle, 59, 111);
        });
    }

    [Fact]
    public void The_dice_choose_the_side_for_a_bot_in_line()
    {
        Vec3 behind = new(0, 0, 60);
        Assert.NotEqual(MathF.Sign(FlankRules.Places(behind, Helper, Enemy, 0).First().X), MathF.Sign(FlankRules.Places(behind, Helper, Enemy, 0.9f).First().X));
    }

    [Fact]
    public void Nobody_flanks_an_enemy_that_the_helper_stands_on() => Assert.Empty(FlankRules.Places(default, Enemy, Enemy, 0));

    [Theory]
    [InlineData(40, 1, 95, true)]
    [InlineData(10, 1, 95, false)]
    [InlineData(90, 1, 95, false)]
    [InlineData(40, 0.3f, 95, false)]
    [InlineData(40, 1, 10, false)]
    public void Only_healthy_members_of_a_clever_group_flank(float distance, float health, float tactics, bool expected) =>
        Assert.Equal(expected, FlankRules.Suits(distance, health, tactics, Settings));

    [Fact]
    public void The_way_is_short_and_keeps_away_from_the_enemy()
    {
        Assert.True(FlankRules.IsGoodWay([new(30, 0, 30), new(25, 0, 0)], Enemy, Settings));
        Assert.False(FlankRules.IsGoodWay([new(30, 0, 0), new(-30, 0, 5)], Enemy, Settings));
        Assert.False(FlankRules.IsGoodWay([new(30, 0, 60), new(200, 0, 60), new(30, 0, 60)], Enemy, Settings));
        Assert.False(FlankRules.IsGoodWay([], Enemy, Settings));
    }
}
