namespace Outrider.Core;

/// <summary>How bots of one group shoot at one range of distances.</summary>
public sealed class AimTally
{
    public int Bursts { get; private set; }

    public double AimTime { get; private set; }

    public double Spread { get; private set; }

    public double AverageAimTime => Bursts == 0 ? 0 : AimTime / Bursts;

    public double AverageSpread => Bursts == 0 ? 0 : Spread / Bursts;

    public void Add(float aimTime, float spread)
    {
        Bursts++;
        AimTime += aimTime;
        Spread += spread;
    }
}

/// <summary>Aiming by bot group and distance, and the time from first sight to first shot.</summary>
public sealed class FightStats
{
    private static readonly int[] Limits = [25, 50, 100];

    public SortedDictionary<(BotGroup Group, int Band), AimTally> Aim { get; } = [];

    public SortedDictionary<BotGroup, SampleStats> FirstShot { get; } = [];

    public double ShortestFirstShot { get; private set; } = double.MaxValue;

    public static string BandName(int band) => band switch
    {
        0 => $"up to {Limits[0]}",
        _ when band == Limits.Length => $"over {Limits[^1]}",
        _ => $"{Limits[band - 1]} to {Limits[band]}",
    };

    public void AddBurst(BotGroup group, float distance, float aimTime, float spread)
    {
        int band = Array.FindIndex(Limits, limit => distance <= limit);
        var key = (group, band < 0 ? Limits.Length : band);
        if (!Aim.TryGetValue(key, out AimTally? tally))
        {
            Aim.Add(key, tally = new AimTally());
        }

        tally.Add(aimTime, spread);
    }

    public void AddFirstShot(BotGroup group, float seconds)
    {
        if (!FirstShot.TryGetValue(group, out SampleStats? stats))
        {
            FirstShot.Add(group, stats = new SampleStats(256));
        }

        stats.Add(seconds);
        ShortestFirstShot = Math.Min(ShortestFirstShot, seconds);
    }
}
