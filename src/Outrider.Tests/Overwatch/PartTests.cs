using Outrider.Core;
using Xunit;

namespace Outrider.Tests;

public class PartTests
{
    private static PartHealth[] Body(params (int Part, float Health)[] hurt) =>
        Enumerable.Range(0, 7).Select(i => hurt.Where(h => h.Part == i).Select(h => new PartHealth(i, h.Health, h.Health == 0)).DefaultIfEmpty(new PartHealth(i, 1, false)).First()).ToArray();

    [Fact]
    public void A_part_just_after_surgery_gets_first_aid() =>
        Assert.Equal(4, PartRules.ForFirstAid(Body((4, 0.03f)), PartRules.Healed, _ => true));

    [Fact]
    public void Light_wounds_are_treated_when_calm_but_not_in_hiding()
    {
        Assert.Equal(5, PartRules.ForFirstAid(Body((5, 0.8f)), PartRules.Healed, _ => true));
        Assert.Null(PartRules.ForFirstAid(Body((5, 0.8f)), PartRules.WorthHiding, _ => true));
        Assert.Null(PartRules.ForFirstAid(Body(), PartRules.Healed, _ => true));
    }

    [Fact]
    public void A_badly_hurt_chest_goes_first_and_impossible_parts_are_skipped()
    {
        PartHealth[] body = Body((1, 0.4f), (3, 0.1f), (6, 0.3f), (2, 0));
        Assert.Equal(1, PartRules.ForFirstAid(body, PartRules.Healed, _ => true));
        Assert.Equal(3, PartRules.ForFirstAid(body, PartRules.Healed, part => part != 1));
        Assert.Null(PartRules.ForFirstAid(body, PartRules.Healed, _ => false));
    }

    [Fact]
    public void Surgery_never_tries_the_head()
    {
        Assert.Equal(4, PartRules.ForSurgery(Body((0, 0), (3, 0), (4, 0)), _ => true));
        Assert.Null(PartRules.ForSurgery(Body((0, 0)), _ => true));
    }

    [Fact]
    public void A_scratch_is_no_reason_to_stop()
    {
        Assert.False(PartRules.IsHurt(Body((3, 0.9f)), 0.99f));
        Assert.True(PartRules.IsHurt(Body((3, 0.7f)), 0.96f));
        Assert.True(PartRules.IsHurt(Body((5, 0)), 0.96f));
        Assert.False(PartRules.IsBadlyHurt(Body((3, 0.7f)), 0.9f));
        Assert.True(PartRules.IsBadlyHurt(Body((5, 0)), 0.9f));
        Assert.False(PartRules.IsBadlyHurt(Body((3, 0)), 0.9f));
    }

    [Theory]
    [InlineData("AdvAssaultTarget", true, true)]
    [InlineData("Utility peace", true, true)]
    [InlineData("AdvAssaultTarget", false, false)]
    [InlineData("AvoidDanger", true, false)]
    public void A_bot_that_treats_itself_is_not_called_away_by_a_noise(string wish, bool patient, bool keeps)
    {
        var mind = new BotMind();
        var engine = new DecisionEngine(new EngineSettings());
        ActivityRequest[] request = [new(ModuleId.Overwatch, Activity.Combat, "treat its wounds", patient)];
        BotSnapshot bot = Make.Bot();
        engine.Evaluate(mind, bot, request);
        Assert.NotNull(mind.Lease);
        engine.Evaluate(mind, bot with { NativeWish = wish, NativeWishPriority = 90 }, request);
        Assert.Equal(keeps, mind.Lease is not null);
    }
}
