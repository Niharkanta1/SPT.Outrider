using Outrider.Core;
using Xunit;

namespace Outrider.Tests;

public sealed class ScriptTests
{
    [Fact]
    public void ScenesThatCouldNotBeSetUpDoNotCount()
    {
        var wave = new WaveReport("Peek", 10);
        Assert.Equal(WaveVerdict.NotTested, wave.Verdict);
        wave.Add(1, new SceneOutcome(null, "no cover"));
        Assert.Equal(WaveVerdict.NotTested, wave.Verdict);
        wave.Add(2, new SceneOutcome(true, "peeked"));
        Assert.Equal(WaveVerdict.Passed, wave.Verdict);
        wave.Add(3, new SceneOutcome(false, "did not peek"));
        Assert.Equal(WaveVerdict.Partly, wave.Verdict);
        Assert.Equal((2, 1), (wave.Tested, wave.Good));
    }

    [Fact]
    public void AWaveWithoutSuccessFailed()
    {
        var wave = new WaveReport("Retreat", 0);
        wave.Add(1, new SceneOutcome(false, "died"));
        Assert.Equal(WaveVerdict.Failed, wave.Verdict);
    }

    [Fact]
    public void GroupsSpawnTogetherNearThePlaceButNotOnTopOfIt()
    {
        Vec3[] atThePlace = [At(5), At(10), At(15)];
        Vec3[] near = [At(60), At(70), At(80)];
        Vec3[] far = [At(400), At(410), At(420)];
        (int area, int[] points) = SpawnChoice.Pick([atThePlace, far, [], near], default, 2, 40)!.Value;
        Assert.Equal(3, area);
        Assert.Equal([0, 1], points);
    }

    [Fact]
    public void EveryBotGetsAPointEvenWhenThereAreTooFew()
    {
        Assert.Equal([0, 1, 0, 1, 0], SpawnChoice.Pick([[At(50), At(60)]], default, 5, 40)!.Value.Points);
        Assert.Null(SpawnChoice.Pick([[]], default, 2, 40));
    }

    [Fact]
    public void ASpotIsCompleteOnlyWithEverythingTheScenesNeed()
    {
        Assert.True(StageOffer.Needed.Complete);
        Assert.False((StageOffer.Needed with { Covers = 1 }).Complete);
        Assert.True((StageOffer.Needed with { Covers = 1 }).Score > (StageOffer.Needed with { Covers = 0 }).Score);
        Assert.Equal(0, (StageOffer.Needed with { Open = 0 }).Score);
    }

    [Fact]
    public void TheGridFindsExactlyThePointsWithinTheDistance()
    {
        var random = new Random(5);
        Vec3[] points = Enumerable.Range(0, 2000).Select(_ => new Vec3(random.Next(-200, 200), random.Next(-10, 10), random.Next(-200, 200))).ToArray();
        var grid = new PointGrid(points);
        var found = new List<int>();
        foreach (Vec3 centre in new[] { default, new Vec3(-195, 3, 77), new Vec3(500, 0, 0) })
        {
            grid.Near(centre, 33, found);
            Assert.Equal(Enumerable.Range(0, points.Length).Where(i => points[i].DistanceTo(centre) <= 33), found.Order());
        }
    }

    private static Vec3 At(float x) => new(x, 0, 0);
}
