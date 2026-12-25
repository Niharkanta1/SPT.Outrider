namespace Outrider.Core;

/// <summary>
/// Counts which native behaviour the game would have picked while a module held the bot.
/// Shows whether holding a bot hides urgent reactions such as avoiding a grenade.
/// </summary>
public sealed class NativeWishLog
{
    private readonly Dictionary<string, Entry> _entries = [];

    public long Samples { get; private set; }

    public IEnumerable<Entry> Entries => _entries.Values.OrderByDescending(entry => entry.Changes).ThenByDescending(entry => entry.Samples);

    /// <param name="takeover">Identifies the takeover, so each one counts once per behaviour.</param>
    /// <param name="before">The behaviour that was active when the bot was taken over.</param>
    /// <param name="wanted">The behaviour the game would run now, or null for none.</param>
    public void Add(int takeover, string? before, string? wanted, int priority)
    {
        Samples++;
        string name = wanted ?? "(none)";
        if (!_entries.TryGetValue(name, out Entry? entry))
        {
            _entries.Add(name, entry = new Entry(name, priority));
        }

        entry.Samples++;
        if (wanted is not null && wanted != before && entry.Seen.Add(takeover))
        {
            entry.Changes++;
        }
    }

    public void Clear()
    {
        _entries.Clear();
        Samples = 0;
    }

    public sealed class Entry(string name, int priority)
    {
        internal HashSet<int> Seen { get; } = [];

        public string Name { get; } = name;

        public int Priority { get; } = priority;

        public long Samples { get; internal set; }

        /// <summary>Takeovers in which the game would have switched to this behaviour.</summary>
        public int Changes { get; internal set; }
    }
}
