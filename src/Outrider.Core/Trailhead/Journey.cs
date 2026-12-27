namespace Outrider.Core;

public enum JourneyOrder
{
    /// <summary>Nothing to do; the bot is on its way or waiting.</summary>
    Continue,

    /// <summary>Search a path to the goal and follow it.</summary>
    Search,

    /// <summary>Step aside to a nearby point. A new search follows.</summary>
    StepAside,

    Finished,
}

public enum JourneyResult
{
    Pending,
    Arrived,

    /// <summary>The game found no path, also after a few tries.</summary>
    NoPath,

    /// <summary>The bot stopped getting anywhere and every recovery failed.</summary>
    Stuck,

    TimedOut,
}

/// <param name="StallDistance">Moving less than this counts as standing still.</param>
/// <param name="DoorStallTime">Replaces the stall time at a door, because opening one takes a while.</param>
/// <param name="ClearDistance">Getting this far from where it stalled means that the recovery worked.</param>
/// <param name="StageDistance">Getting this close to the end of a partial path is enough to search the next part.</param>
/// <param name="MaxStages">A goal that needs more parts than this counts as unreachable.</param>
/// <param name="MaxRecoveries">Limit for the whole journey, so that no bot tries forever.</param>
public sealed record JourneySettings(
    float ArrivalDistance = 1.5f,
    float StallTime = 3,
    float DoorStallTime = 8,
    float StallDistance = 0.4f,
    float ClearDistance = 3,
    float StepAsideTime = 1.5f,
    int TriesPerPlace = 3,
    int MaxRecoveries = 8,
    float StageDistance = 4,
    int MaxStages = 10,
    float BaseTime = 20,
    float SecondsPerMetre = 3);

/// <summary>
/// Follows one bot to one goal: notices when it stops getting anywhere, tries to free it, and gives up
/// after a fixed number of tries. Contains no game calls.
/// </summary>
public sealed class Journey
{
    private static readonly float[] SearchDelays = [1, 3];
    private readonly JourneySettings _settings;
    private readonly float _deadline;
    private Vec3 _progressAt;
    private float _progressTime;
    private Vec3 _stalledAt;
    private int _triesHere;
    private int _failedSearches;
    private float? _searchAt;
    private bool _waitingForPath;
    private Vec3? _stage;

    public Journey(Vec3 start, Vec3 goal, float time, JourneySettings settings)
    {
        Goal = goal;
        _settings = settings;
        _deadline = time + settings.BaseTime + (start.DistanceTo(goal) * settings.SecondsPerMetre);
        _progressAt = _stalledAt = start;
        _progressTime = time;
        _searchAt = time;
    }

    public Vec3 Goal { get; }

    public JourneyResult Result { get; private set; }

    /// <summary>How often the bot had to be freed.</summary>
    public int Recoveries { get; private set; }

    /// <summary>How many partial paths the bot followed because the game found no complete one.</summary>
    public int Stages { get; private set; }

    public bool Finished => Result != JourneyResult.Pending;

    /// <param name="atDoor">The bot is opening or passing a door.</param>
    public JourneyOrder Tick(float time, Vec3 position, bool atDoor)
    {
        if (Finished)
        {
            return JourneyOrder.Finished;
        }

        if (position.DistanceTo(Goal) <= _settings.ArrivalDistance)
        {
            return End(JourneyResult.Arrived);
        }

        if (time >= _deadline)
        {
            return End(JourneyResult.TimedOut);
        }

        if (position.DistanceTo(_progressAt) >= _settings.StallDistance)
        {
            Progress(time, position);
        }

        if (_waitingForPath)
        {
            _progressTime = time;
            return JourneyOrder.Continue;
        }

        if (_searchAt is { } due)
        {
            if (time < due)
            {
                return JourneyOrder.Continue;
            }

            _searchAt = null;
            _waitingForPath = true;
            return JourneyOrder.Search;
        }

        if (_stage is { } stage && position.DistanceTo(stage) <= _settings.StageDistance)
        {
            _stage = null;
            _waitingForPath = true;
            return JourneyOrder.Search;
        }

        return time - _progressTime < (atDoor ? _settings.DoorStallTime : _settings.StallTime)
            ? JourneyOrder.Continue
            : Recover(time, position);
    }

    /// <summary>Call with the outcome of every ordered search.</summary>
    /// <param name="stage">Where the path ends when it covers only the first part of the way.</param>
    public void Searched(float time, bool found, Vec3? stage = null)
    {
        if (Finished)
        {
            return;
        }

        _waitingForPath = false;
        _progressTime = time;
        _stage = found ? stage : null;
        if (found && stage is not null && ++Stages > _settings.MaxStages)
        {
            End(JourneyResult.NoPath);
        }
        else if (found)
        {
            _failedSearches = 0;
        }
        else if (_failedSearches >= SearchDelays.Length)
        {
            End(JourneyResult.NoPath);
        }
        else
        {
            _searchAt = time + SearchDelays[_failedSearches++];
        }
    }

    private void Progress(float time, Vec3 position)
    {
        _progressAt = position;
        _progressTime = time;
        if (_triesHere > 0 && position.DistanceTo(_stalledAt) >= _settings.ClearDistance)
        {
            _triesHere = 0;
        }
    }

    private JourneyOrder Recover(float time, Vec3 position)
    {
        if (_triesHere >= _settings.TriesPerPlace || Recoveries >= _settings.MaxRecoveries)
        {
            return End(JourneyResult.Stuck);
        }

        if (_triesHere == 0)
        {
            _stalledAt = position;
        }

        Recoveries++;
        _triesHere++;
        _progressTime = time;

        // A new search is enough when something moved into the way. Stepping aside helps against corners and other bots.
        if (_triesHere == 1)
        {
            _waitingForPath = true;
            return JourneyOrder.Search;
        }

        _searchAt = time + _settings.StepAsideTime;
        return JourneyOrder.StepAside;
    }

    private JourneyOrder End(JourneyResult result)
    {
        Result = result;
        return JourneyOrder.Finished;
    }
}
