namespace Outrider.Core;

/// <summary>
/// Spreads evaluations over frames. Each frame runs at most a fixed number, most overdue first,
/// so a slow frame delays decisions instead of making the frame slower.
/// </summary>
public sealed class BotScheduler
{
    private const int StaggerSlots = 8;
    private const float StaggerStep = 0.05f;
    private readonly Dictionary<int, Entry> _entries = [];
    private int _added;

    public int Count => _entries.Count;

    /// <summary>Evaluations that were due in the last frame but did not fit.</summary>
    public int Backlog { get; private set; }

    public int MaxBacklog { get; private set; }

    public void Add(int id, float now, float interval) =>
        _entries[id] = new Entry { Interval = interval, Due = now + (_added++ % StaggerSlots * StaggerStep) };

    public void Remove(int id) => _entries.Remove(id);

    public void SetInterval(int id, float interval, float now)
    {
        if (_entries.TryGetValue(id, out Entry? entry) && entry.Interval != interval)
        {
            entry.Interval = interval;
            entry.Due = Math.Min(entry.Due, now + interval);
        }
    }

    /// <summary>Fills <paramref name="due"/> with bots to evaluate now and plans their next turn.</summary>
    public int Collect(float now, Span<int> due)
    {
        int count = 0;
        int waiting = 0;
        foreach (Entry entry in _entries.Values)
        {
            waiting += entry.Due <= now ? 1 : 0;
        }

        while (count < due.Length)
        {
            int pick = -1;
            float worst = -1;
            foreach ((int id, Entry entry) in _entries)
            {
                float late = (now - entry.Due) / entry.Interval;
                if (late >= 0 && late > worst)
                {
                    worst = late;
                    pick = id;
                }
            }

            if (pick < 0)
            {
                break;
            }

            Entry picked = _entries[pick];
            picked.Due = now + picked.Interval;
            due[count++] = pick;
        }

        Backlog = waiting - count;
        MaxBacklog = Math.Max(MaxBacklog, Backlog);
        return count;
    }

    public void Clear()
    {
        _entries.Clear();
        _added = Backlog = MaxBacklog = 0;
    }

    private sealed class Entry
    {
        public float Interval;
        public float Due;
    }
}
