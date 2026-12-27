namespace Outrider.Core;

/// <summary>Fixed-size sample window. Adding a sample never allocates.</summary>
public sealed class SampleStats
{
    private readonly double[] _window;
    private double _sum;

    public SampleStats(int capacity = 4096)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);
        _window = new double[capacity];
    }

    public long Count { get; private set; }

    public double Max { get; private set; }

    public double Average => Count == 0 ? 0 : _sum / Count;

    public void Add(double value)
    {
        _window[(int)(Count % _window.Length)] = value;
        Count++;
        _sum += value;
        Max = Count == 1 ? value : Math.Max(Max, value);
    }

    /// <summary>Percentile over the most recent samples. Allocates, so call it only when reporting.</summary>
    public double Percentile(double fraction)
    {
        int length = (int)Math.Min(Count, _window.Length);
        if (length == 0)
        {
            return 0;
        }

        double[] sorted = _window[..length];
        Array.Sort(sorted);
        int index = (int)Math.Ceiling(Math.Clamp(fraction, 0, 1) * length) - 1;
        return sorted[Math.Max(index, 0)];
    }

    public void Clear()
    {
        Count = 0;
        Max = 0;
        _sum = 0;
    }
}
