using Outrider.Core;
using Xunit;

namespace Outrider.Tests;

public class HelpTests
{
    [Fact]
    public void A_guess_comes_close_but_is_never_exact()
    {
        var believed = new Vec3(0, 0, 0);
        var real = new Vec3(10, 0, 0);
        float before = 10;
        foreach (SkillLevel level in new[] { SkillLevel.Easy, SkillLevel.Normal, SkillLevel.Hard, SkillLevel.VeryHard, SkillLevel.Deadly })
        {
            float off = GuessRules.Place(believed, real, 5, level).DistanceTo(real);
            Assert.InRange(off, 0.5f, before - 0.5f);
            before = off;
        }
    }

    [Theory]
    [InlineData(25, 10)] // Too long ago.
    [InlineData(5, 40)] // Moved too far.
    public void Nobody_guesses_what_nobody_can_know(float since, float moved) =>
        Assert.Equal(default, GuessRules.Place(default, new Vec3(moved, 0, 0), since, SkillLevel.Deadly));

    [Theory]
    [InlineData(120, 15, 3, true)]
    [InlineData(20, 15, 3, false)]
    [InlineData(120, 80, 3, false)]
    [InlineData(120, 15, 90, false)]
    public void Bots_turn_to_a_known_enemy_close_by(float off, float distance, float since, bool turns) =>
        Assert.Equal(turns, GuessRules.MustTurn(off, distance, since));

    [Fact]
    public void Only_a_whole_treatment_is_made_good()
    {
        Assert.True(CreditRules.IsSpent(false, 6));
        Assert.False(CreditRules.IsSpent(false, 3));
        Assert.True(CreditRules.IsSpent(true, 24));
        Assert.False(CreditRules.IsSpent(true, 10));
    }

    [Theory]
    [InlineData(40, 400, 40)]
    [InlineData(100, 400, 60)]
    [InlineData(40, 21, 20)] // The kit pays, and something stays in it.
    [InlineData(40, 0, 0)]
    public void The_kit_pays_for_what_the_bot_gets(float missing, float kit, float given) => Assert.Equal(given, CreditRules.Health(missing, kit));

    [Theory]
    [InlineData(1, 1, true, -1)] // Walks north and looks at the enemy to the right: the edge that it comes round is on the left of its gun.
    [InlineData(-1, 1, true, 1)]
    [InlineData(1, 1, false, 0)]
    [InlineData(0.05f, 1, true, 0)]
    public void Bots_lean_to_the_side_where_the_view_opens(float x, float z, bool blocked, int side) =>
        Assert.Equal(side, AngleRules.Lean(new Vec3(0, 0, 0.1f), new Vec3(x * 10, 0, z * 10), blocked));

    [Theory]
    [InlineData(true, false, -1)]
    [InlineData(false, true, 1)]
    [InlineData(true, true, 1)] // Both or none show the place: by the walk.
    [InlineData(false, false, 1)]
    public void What_a_lean_would_show_decides_first(bool left, bool right, int side) =>
        Assert.Equal(side, AngleRules.Lean(new Vec3(0, 0, 0.1f), new Vec3(-10, 0, 10), true, left, right));

    [Fact]
    public void A_gun_that_is_up_already_shoots_sooner()
    {
        Assert.Equal(0.1f, FirstShotRules.Delay(0.2f, true), 3);
        Assert.Equal(0.2f, FirstShotRules.Delay(0.2f, false), 3);
        Assert.True(FirstShotRules.AimedWithin(3) > 5);
        Assert.True(FirstShotRules.AimedWithin(30) < 1.5f);
        Assert.True(FirstShotRules.Miss(SkillLevel.Deadly, 20) < FirstShotRules.Miss(SkillLevel.Hard, 20));
        Assert.True(FirstShotRules.Miss(SkillLevel.Hard, 20) < FirstShotRules.Miss(SkillLevel.Easy, 20));
    }
}

public class SixthSenseTests
{
    [Theory]
    [InlineData(20, 52, null)] // The last look is fresh enough.
    [InlineData(45, 52, 42f)]
    [InlineData(51, 52, 42f)]
    [InlineData(35, 40, 30f)]
    [InlineData(100, 952, null)]
    [InlineData(5, 8, null)]
    public void The_clock_of_the_game_never_runs_out(float age, float forgets, float? set) => Assert.Equal(set, SixthSense.Age(age, forgets));

    [Theory]
    [InlineData(60, 40, true)]
    [InlineData(200, 40, false)] // Longer than this bot remembers.
    [InlineData(60, 130, false)] // Got away.
    public void An_enemy_is_kept_while_it_is_near(float since, float distance, bool keeps) => Assert.Equal(keeps, SixthSense.Keeps(since, distance, 180));

    [Fact]
    public void The_feeling_is_close_but_never_exact()
    {
        var real = new Vec3(50, 3, -20);
        float before = 0;
        foreach (SkillLevel level in new[] { SkillLevel.Deadly, SkillLevel.VeryHard, SkillLevel.Hard, SkillLevel.Normal, SkillLevel.Easy })
        {
            float error = SixthSense.Error(level, 60);
            Assert.True(error > before);
            before = error;
            for (float dice = 0; dice <= 1; dice += 0.1f)
            {
                Assert.InRange(SixthSense.Place(real, error, dice, dice).DistanceTo(real), (error / 3) - 0.01f, error + 0.01f);
            }
        }

        Assert.Equal(2, SixthSense.Error(SkillLevel.Deadly, 5));
    }

    [Theory]
    [InlineData(5, 5, 30, 0.5f, false, false, true)]
    [InlineData(5, 5, 30, 0.9f, false, true, true)]
    [InlineData(5, 5, 30, 0.9f, false, false, false)] // Nothing worth it.
    [InlineData(1, 5, 30, 0.5f, false, false, false)] // Just seen.
    [InlineData(5, 1, 30, 0.5f, false, false, false)] // Just hit.
    [InlineData(5, 5, 6, 0.5f, false, false, false)] // Right beside it.
    public void Hurt_bots_use_a_lull(float seen, float hit, float distance, float health, bool bleeds, bool destroyed, bool heals) =>
        Assert.Equal(heals, LullRules.Suits(seen, hit, distance, health, bleeds, destroyed, 10));
}

public class GrenadeTests
{
    private static readonly GrenadeChance Behind = new(20, 3, true, 1, false, 75);

    [Fact]
    public void An_enemy_behind_cover_gets_a_grenade()
    {
        Assert.Equal(GrenadeUse.Flush, GrenadeRules.Choose(Behind, 0.2f));
        Assert.Equal(GrenadeUse.None, GrenadeRules.Choose(Behind, 0.9f));
        Assert.Equal(GrenadeUse.None, GrenadeRules.Choose(Behind with { Aggression = 0 }, 0.2f));
    }

    [Fact]
    public void A_weak_bot_uses_it_to_get_away()
    {
        Assert.Equal(GrenadeUse.Escape, GrenadeRules.Choose(Behind with { Health = 0.3f }, 0.2f));
        Assert.Equal(GrenadeUse.Escape, GrenadeRules.Choose(Behind with { Weak = true, Distance = 10 }, 0.2f));
    }

    [Fact]
    public void Not_in_the_open_too_close_too_far_or_at_a_stale_place()
    {
        Assert.Equal(GrenadeUse.None, GrenadeRules.Choose(Behind with { Hidden = false }, 0));
        Assert.Equal(GrenadeUse.None, GrenadeRules.Choose(Behind with { Distance = 6, Health = 0.2f }, 0));
        Assert.Equal(GrenadeUse.None, GrenadeRules.Choose(Behind with { Distance = 60 }, 0));
        Assert.Equal(GrenadeUse.None, GrenadeRules.Choose(Behind with { SinceNews = 30 }, 0));
    }

    [Theory]
    [InlineData(10, 9)]
    [InlineData(20, 12)]
    [InlineData(9, 9)]
    public void A_grenade_to_get_away_lands_in_between_but_never_at_the_own_feet(float enemy, float lands) =>
        Assert.Equal(lands, default(Vec3).DistanceTo(GrenadeRules.Target(GrenadeUse.Escape, default, new Vec3(enemy, 0, 0))), 0.01f);

    [Fact]
    public void One_against_cover_lands_on_the_enemy() =>
        Assert.Equal(new Vec3(20, 0, 0), GrenadeRules.Target(GrenadeUse.Flush, default, new Vec3(20, 0, 0)));
}
