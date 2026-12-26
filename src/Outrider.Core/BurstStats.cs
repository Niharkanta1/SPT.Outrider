namespace Outrider.Core;

/// <summary>
/// Follows the path searches each bot does within one frame. When a direct search fails, the game tries
/// other ways at once, so a failed search does not mean that the bot got no path. Shows whether
/// <see cref="PathGuard"/> cuts such attempts short. Bot 0 stands for searches outside bot brains, which are ignored.
/// </summary>
public sealed class BurstStats(Action<string>? note = null)
{
    /// <summary>Bursts that lost this many milliseconds or skipped this many searches are described one by one.</summary>
    private const double NotableLoss = 5;
    private const int NotableSkips = 20;
    private const int MaxNotes = 300;
    private int _notes;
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
        if (bot == 0)
        {
            return;
        }

        Burst burst = _frame.GetValueOrDefault(bot);
        _frame[bot] = burst with { Real = burst.Real + 1, Failed = burst.Failed + (found ? 0 : 1), Lost = burst.Lost + (found ? 0 : milliseconds), LastFound = found };
    }

    public void Skipped(int bot)
    {
        if (bot == 0)
        {
            return;
        }

        Burst burst = _frame.GetValueOrDefault(bot);
        _frame[bot] = burst with { Skipped = burst.Skipped + 1, LastFound = false };
    }

    public void EndFrame()
    {
        if (_frame.Count == 0)
        {
            return;
        }

        foreach ((int bot, Burst burst) in _frame)
        {
            if (burst.Failed + burst.Skipped == 0)
            {
                continue;
            }

            Total++;
            if (note is not null && (burst.Lost >= NotableLoss || burst.Skipped >= NotableSkips) && _notes++ < MaxNotes)
            {
                note(string.Create(System.Globalization.CultureInfo.InvariantCulture,
                    $"Path burst of bot {bot}: {burst.Real} searches, {burst.Failed} failed, {burst.Lost:F1} ms lost, {burst.Skipped} skipped, last one {(burst.LastFound ? "found a way" : "found nothing")}"));
            }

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
