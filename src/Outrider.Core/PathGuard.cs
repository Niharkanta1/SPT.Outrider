namespace Outrider.Core;

public enum PathAnswer
{
    /// <summary>Let the game search.</summary>
    Search,

    /// <summary>The same search failed a short time ago.</summary>
    Remembered,

    /// <summary>This bot lost too much time on failed searches recently.</summary>
    BotLimit,

    /// <summary>All bots together lost too much time on failed searches in this frame.</summary>
    FrameLimit,
}

/// <summary>
/// Skips native path searches that are likely to waste time. A failed search can be slow, because the game
/// explores everything the bot can reach first, and native bots repeat them hundreds of times.
/// Only time lost on failures counts, so successful searches and quick failures never limit a bot.
/// </summary>
public sealed class PathGuard
{
    /// <summary>
    /// Milliseconds a bot may lose in a burst before it is limited. On a long way the game loses 5 to 8 ms on
    /// failures before it finds its own way round, and a bot stopped halfway gets no way at all.
    /// </summary>
    public const float BotBurst = 16;

    /// <summary>Milliseconds a bot regains per second.</summary>
    public const float BotRefill = 4;

    /// <summary>After losing this many milliseconds in one frame, bots that already lost some in it wait for the next one. Leaves room for a squad that sets off together.</summary>
    public const float FrameLimit = 30;

    /// <summary>Failures quicker than this are neither counted nor remembered.</summary>
    public const float WorthSkipping = 0.1f;

    public const float FirstMemory = 10;
    public const float LongestMemory = 30;

    private const float FromCell = 2;
    private const float ToCell = 1;
    private const int CleanUpSize = 1024;
    private readonly Dictionary<Route, Memory> _failed = [];
    private readonly Dictionary<int, Allowance> _bots = [];
    private float _frameLost;
    private int _frame;

    public int Remembered => _failed.Count;

    public void NextFrame()
    {
        _frame++;
        _frameLost = 0;
    }

    /// <param name="bot">Zero when the search does not come from a bot's brain. Those are never skipped.</param>
    public PathAnswer Ask(int bot, Vec3 from, Vec3 to, float time)
    {
        if (bot == 0)
        {
            return PathAnswer.Search;
        }

        if (_failed.TryGetValue(Route.Of(from, to), out Memory memory) && time < memory.Until)
        {
            return PathAnswer.Remembered;
        }

        if (!_bots.TryGetValue(bot, out Allowance? allowance))
        {
            return PathAnswer.Search;
        }

        allowance.Refill(time);
        return allowance.Left <= 0 ? PathAnswer.BotLimit
            : _frameLost >= FrameLimit && allowance.FailedInFrame == _frame ? PathAnswer.FrameLimit
            : PathAnswer.Search;
    }

    /// <summary>Call after every search the game really did.</summary>
    /// <param name="milliseconds">How long the search took.</param>
    public void Report(int bot, Vec3 from, Vec3 to, float time, bool found, float milliseconds)
    {
        if (bot == 0)
        {
            return;
        }

        var route = Route.Of(from, to);
        if (found)
        {
            _failed.Remove(route);
            return;
        }

        if (milliseconds < WorthSkipping)
        {
            return;
        }

        if (_failed.Count >= CleanUpSize)
        {
            RemoveOld(time);
        }

        float length = _failed.TryGetValue(route, out Memory memory)
            ? Math.Min(memory.Length + FirstMemory, LongestMemory)
            : FirstMemory;
        _failed[route] = new Memory(time + length, length);

        if (!_bots.TryGetValue(bot, out Allowance? allowance))
        {
            _bots.Add(bot, allowance = new Allowance(time));
        }

        allowance.Refill(time);
        allowance.Left -= milliseconds;
        allowance.FailedInFrame = _frame;
        _frameLost += milliseconds;
    }

    public void RemoveBot(int bot) => _bots.Remove(bot);

    private void RemoveOld(float time)
    {
        // Keeps routes for a while after they expire, so that a repeated failure is remembered for longer.
        foreach ((Route route, Memory memory) in _failed)
        {
            if (time > memory.Until + LongestMemory)
            {
                _failed.Remove(route);
            }
        }

        if (_failed.Count >= CleanUpSize)
        {
            _failed.Clear();
        }
    }

    private readonly record struct Memory(float Until, float Length);

    /// <summary>Two searches are the same when both ends fall into the same small cells.</summary>
    private readonly record struct Route(int FromX, int FromY, int FromZ, int ToX, int ToY, int ToZ)
    {
        public static Route Of(Vec3 from, Vec3 to) => new(
            Cell(from.X, FromCell), Cell(from.Y, FromCell), Cell(from.Z, FromCell),
            Cell(to.X, ToCell), Cell(to.Y, ToCell), Cell(to.Z, ToCell));

        private static int Cell(float value, float size) => (int)MathF.Floor(value / size);
    }

    private sealed class Allowance(float time)
    {
        private float _time = time;

        public float Left { get; set; } = BotBurst;

        public int FailedInFrame { get; set; } = -1;

        public void Refill(float now)
        {
            Left = Math.Min(Left + ((now - _time) * BotRefill), BotBurst);
            _time = now;
        }
    }
}
