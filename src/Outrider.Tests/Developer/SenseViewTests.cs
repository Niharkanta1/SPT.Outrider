using Outrider.Core;
using Xunit;

namespace Outrider.Tests;

public class SenseViewTests
{
    private static readonly SenseState Senses = new(120, 1.8f, 0.7f, 0, Awareness.None, 0);

    [Fact]
    public void Range_follows_loudness_and_gunshots_count_less()
    {
        Assert.Equal(36, SenseView.HearingRange(Senses, 20, false), 0.01f);
        Assert.Equal(25.2f, SenseView.HearingRange(Senses, 20, true), 0.01f);
    }

    [Fact]
    public void Text_names_only_sounds_that_were_made()
    {
        var card = new SenseCard(7, "assault", 34.4f, Senses, null, null, null, "game: patrol", 1);
        string calm = SenseView.Describe(card);
        Assert.Contains("does not know you", calm);
        Assert.DoesNotContain("step", calm);
        string alert = SenseView.Describe(card with { StepPower = 20, ShotPower = 100, HeardAgo = 2, Senses = Senses with { You = Awareness.Sees } });
        Assert.Contains("SEES YOU, heard you 2 s ago", alert);
        Assert.Contains("your step 36 m, your shot 126 m", alert);
    }
}
