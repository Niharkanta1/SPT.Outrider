namespace Outrider.Core;

/// <summary>
/// Follows the path searches each bot does within one frame. When a direct search fails, the game tries
/// other ways at once, so a failed search does not mean that the bot got no path. Shows whether
/// <see cref="PathGuard"/> cuts such attempts short.
/// </summary>
public sealed class BurstStats
{
    private readonly Dictionary<int, Burst> _frame = [];

    /// <summary>Bursts with at least one failed or skipped search.</summary>
    public int Total { get; private set; }

    /// <summary>Bursts whose last search succeeded after an earlier one failed.</summary>
    public int Recovered { get; private set; }

    /// <summary>Bursts in which a search was skipped after a real one, and none succeeded later.</summary>
    public int CutShort { get; private set; }

    /// <summary>The longest time lost on failures in a burst that still succeeded.</summary>
    public double MostLostBeforeSuccess { get; private set; }

    public void Searched(int bot, bool found, double milliseconds)
    {
        Burst burst = _frame.GetValueOrDefault(bot);
        _frame[bot] = burst with { Real = burst.Real + 1, Failed = burst.Failed + (found ? 0 : 1), Lost = burst.Lost + (found ? 0 : milliseconds), LastFound = found };
    }

    public void Skipped(int bot)
    {
        Burst burst = _frame.GetValueOrDefault(bot);
        _frame[bot] = burst with { Skipped = burst.Skipped + 1, LastFound = false };
    }

    public void EndFrame()
    {
        if (_frame.Count == 0)
        {
            return;
        }

        foreach (Burst burst in _frame.Values)
        {
            if (burst.Failed + burst.Skipped == 0)
            {
                continue;
            }

            Total++;
            if (burst.LastFound)
            {
                Recovered++;
                MostLostBeforeSuccess = Math.Max(MostLostBeforeSuccess, burst.Lost);
            }
            else if (burst is { Skipped: > 0, Real: > 0 })
            {
                CutShort++;
            }
        }

        _frame.Clear();
    }

    private readonly record struct Burst(int Real, int Failed, int Skipped, double Lost, bool LastFound);
}
