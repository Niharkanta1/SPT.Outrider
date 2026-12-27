using Outrider.Core;
using Xunit;

namespace Outrider.Tests;

public class PathGuardTests
{
    private readonly PathGuard _guard = new();

    private static Vec3 At(float x) => new(x, 0, 0);

    /// <returns>True when the game had to search.</returns>
    private bool Try(int bot, float from, float to, float time, bool reachable = false, float milliseconds = 1.5f)
    {
        if (_guard.Ask(bot, At(from), At(to), time) != PathAnswer.Search)
        {
            return false;
        }

        _guard.Report(bot, At(from), At(to), time, reachable, milliseconds);
        return true;
    }

    [Fact]
    public void OneBotCannotFreezeAFrame()
    {
        int searches = Enumerable.Range(0, 313).Count(i => Try(1, 0, 100 + (i * 2), 10));
        Assert.InRange(searches * 1.5f, 1, PathGuard.BotBurst + 1.5f);
    }

    [Fact]
    public void QuickFailuresAreNeitherLimitedNorRemembered()
    {
        for (int i = 0; i < 500; i++)
        {
            Assert.True(Try(1, 0, 100, 10, milliseconds: 0.01f));
        }

        Assert.Equal(0, _guard.Remembered);
    }

    [Fact]
    public void ABotThatKeepsFailingLosesLittleTimeOverall()
    {
        int searches = 0;
        for (int frame = 0; frame < 1200; frame++)
        {
            _guard.NextFrame();
            searches += Enumerable.Range(0, 20).Count(i => Try(1, 0, 100 + (((frame * 20) + i) * 2), frame / 120f));
        }

        // Ten seconds of constant failure.
        Assert.InRange(searches * 1.5f, 1, PathGuard.BotBurst + (10 * PathGuard.BotRefill) + 1.5f);
    }

    /// <summary>The pattern of Interchange with Trailhead off: about 12 searches, 4 of them failed, up to 8.2 ms lost, two bots at once.</summary>
    [Fact]
    public void ASquadFindsItsLongWayInOneFrame()
    {
        for (int round = 0; round < 10; round++)
        {
            _guard.NextFrame();
            float time = 10 + (round * 3);
            for (int bot = 1; bot <= 3; bot++)
            {
                for (int i = 0; i < 12; i++)
                {
                    bool fails = i % 3 == 0;
                    float target = (bot * 1000) + (round * 100) + (i * 2);
                    Assert.True(Try(bot, bot * 10, target, time, !fails, fails ? 2.05f : 0.2f));
                }
            }
        }
    }

    [Fact]
    public void ManyBotsShareTheFrameButEachGetsATry()
    {
        int searches = 0;
        var tried = new HashSet<int>();
        for (int bot = 1; bot <= 25; bot++)
        {
            for (int i = 0; i < 20; i++)
            {
                if (Try(bot, bot * 10, 1000 + (i * 2), 10))
                {
                    searches++;
                    tried.Add(bot);
                }
            }
        }

        Assert.Equal(25, tried.Count);
        Assert.InRange(searches, 25, 25 + (int)(PathGuard.FrameLimit / 1.5f) + 1);
    }

    [Fact]
    public void ALimitedBotIsAllowedToTryAgainSoon()
    {
        for (int i = 0; i < 20; i++)
        {
            Try(1, 0, 100 + (i * 2), 10);
        }

        Assert.Equal(PathAnswer.BotLimit, _guard.Ask(1, At(0), At(500), 10.1f));
        Assert.Equal(PathAnswer.Search, _guard.Ask(1, At(0), At(500), 10.6f));
        Assert.Equal(PathAnswer.Search, _guard.Ask(2, At(0), At(500), 10.1f));
    }

    [Fact]
    public void SuccessIsNeverLimited()
    {
        for (int i = 0; i < 500; i++)
        {
            Assert.True(Try(1, 0, i, 10, reachable: true));
        }
    }

    [Fact]
    public void RemembersAFailureLongerEachTimeButNotForever()
    {
        Assert.True(Try(1, 0, 100, 0));
        Assert.Equal(PathAnswer.Remembered, _guard.Ask(2, At(0.5f), At(100.5f), 9));
        Assert.True(Try(1, 0, 100, 10.1f));
        Assert.False(Try(1, 0, 100, 29));
        Assert.True(Try(1, 0, 100, 31));
        Assert.True(Try(1, 0, 100, 62));
        Assert.True(Try(1, 0, 100, 93));
    }

    [Fact]
    public void AnotherStartOrTargetIsAnotherSearch()
    {
        Try(1, 0, 100, 0);
        Assert.Equal(PathAnswer.Search, _guard.Ask(1, At(20), At(100), 1));
        Assert.Equal(PathAnswer.Search, _guard.Ask(1, At(0), At(103), 1));
    }

    [Fact]
    public void SearchesOutsideABrainAreLeftAlone()
    {
        for (int i = 0; i < 100; i++)
        {
            Assert.True(Try(0, 0, 100, 0));
        }
    }

    [Fact]
    public void MemoryStaysSmall()
    {
        for (int i = 0; i < 20000; i++)
        {
            _guard.NextFrame();
            _guard.Report(1 + (i % 30), At(i), At(-i), i * 0.02f, false, 1.5f);
        }

        Assert.InRange(_guard.Remembered, 1, 1024);
    }
}
