using Outrider.Core;

namespace Outrider.Plugin;

/// <summary>Adds up the time spent in each frame. The first minute is left out because loading distorts it.</summary>
internal sealed class FrameMeter
{
    private const float WarmUp = 60;

    /// <summary>About 18 minutes at 120 frames per second.</summary>
    private const int Window = 1 << 17;
    private double _outrider;
    private double _brains;
    private double _sumFrame;
    private double _sumOutrider;
    private double _sumBrains;
    private int _frames;

    public SampleStats Frame { get; } = new(Window);

    /// <summary>Includes the brain hook's own code, but not the cost of entering it from the game.</summary>
    public SampleStats Outrider { get; } = new(Window);

    /// <summary>All native bot brains together, including Outrider's hook.</summary>
    public SampleStats Brains { get; } = new(Window);

    public SampleStats Bots { get; } = new(Window);

    public SampleStats AllocatedBytes { get; } = new(Window);

    /// <summary>The frame in progress so far.</summary>
    public double OutriderNow => _outrider;

    public double BrainsNow => _brains;

    public void AddOutrider(double milliseconds) => _outrider += milliseconds;

    public void AddBrains(double milliseconds) => _brains += milliseconds;

    public void EndFrame(float raidTime, double frameMs, int bots, long bytes)
    {
        if (raidTime >= WarmUp)
        {
            Frame.Add(frameMs);
            Outrider.Add(_outrider);
            Brains.Add(_brains);
            Bots.Add(bots);
            AllocatedBytes.Add(bytes);
        }

        _sumFrame += frameMs;
        _sumOutrider += _outrider;
        _sumBrains += _brains;
        _frames++;
        _outrider = _brains = 0;
    }

    /// <summary>Averages since the last call.</summary>
    public (double Frame, double Outrider, double Brains) TakeAverages()
    {
        int frames = Math.Max(_frames, 1);
        (double, double, double) result = (_sumFrame / frames, _sumOutrider / frames, _sumBrains / frames);
        _sumFrame = _sumOutrider = _sumBrains = _frames = 0;
        return result;
    }
}
