namespace Outrider.Core;

public enum TakeoverPhase
{
    Moving,
    Observing,
    Finished,
}

public enum MoveResult
{
    Pending,
    Arrived,
    PathRejected,
    Stalled,
    TimedOut,
    Interrupted,
    BotLost,
}

public enum ReleaseResult
{
    Pending,

    /// <summary>The native brain is running and the bot visibly did something afterwards.</summary>
    Clean,

    /// <summary>The native brain is running, but the bot neither moved nor changed decision. Needs a human look.</summary>
    Review,

    /// <summary>The native brain did not resume.</summary>
    Failed,

    /// <summary>The bot died or despawned before the result was known.</summary>
    BotLost,
}

public enum LostReason
{
    None,
    Died,

    /// <summary>Alive but no longer active.</summary>
    Inactive,

    /// <summary>The game removed the bot, by despawning it or ending the raid.</summary>
    Removed,
    RaidEnded,

    /// <summary>A developer command started a new takeover of the same bot.</summary>
    Replaced,
}

public readonly record struct TakeoverSettings(
    float ArrivalDistance = 1.5f,
    float MoveTimeout = 40f,
    float StallTime = 6f,
    float StallDistance = 0.4f,
    float ObserveTime = 45f,
    int MinNativeUpdates = 10)
{
    public static TakeoverSettings Default => new(1.5f);
}

/// <summary>What the game side saw this tick. Contains copied values only.</summary>
public readonly record struct TakeoverObservation(
    float Time,
    Vec3 Position,
    bool Alive,
    bool HasEnemy,
    long NativeUpdates,
    string? NativeDecision,
    bool Dead = false);

/// <summary>
/// One takeover test: control a bot until it arrives or the move ends, then release it and
/// check that the native brain carries on. Contains no game calls.
/// </summary>
public sealed class TakeoverSession
{
    private readonly TakeoverSettings _settings;
    private readonly float _startTime;
    private Vec3 _progressPosition;
    private float _progressTime;
    private float _releaseTime;
    private Vec3 _releasePosition;
    private long _releaseUpdates;
    private string? _firstDecision;
    private bool _changedDecision;

    public TakeoverSession(int botId, Vec3 start, Vec3 destination, float time, TakeoverSettings settings)
    {
        BotId = botId;
        Destination = destination;
        _settings = settings;
        _startTime = time;
        _progressPosition = start;
        _progressTime = time;
        LastPosition = start;
    }

    public int BotId { get; }

    public Vec3 Destination { get; }

    public string BotType { get; init; } = "unknown";

    /// <summary>The native behaviour that was active before the takeover.</summary>
    public string? LayerBefore { get; init; }

    public string? DecisionBefore { get; init; }

    /// <summary>The latest native decision seen after release.</summary>
    public string? DecisionAfter { get; private set; }

    public Vec3 LastPosition { get; private set; }

    public LostReason Lost { get; private set; }

    public float LostTime { get; private set; }

    public TakeoverPhase Phase { get; private set; } = TakeoverPhase.Moving;

    public MoveResult Move { get; private set; } = MoveResult.Pending;

    public ReleaseResult Release { get; private set; } = ReleaseResult.Pending;

    public float DistanceAfterRelease { get; private set; }

    /// <summary>True while the native brain must be held back.</summary>
    public bool HoldsBot => Phase == TakeoverPhase.Moving;

    /// <summary>Ends the move early. Observation of the release still follows.</summary>
    public void EndMove(MoveResult result, TakeoverObservation now)
    {
        if (Phase != TakeoverPhase.Moving)
        {
            return;
        }

        Move = result;
        Phase = TakeoverPhase.Observing;
        _releaseTime = now.Time;
        _releasePosition = now.Position;
        _releaseUpdates = now.NativeUpdates;
    }

    public void BotLost(LostReason reason, float time)
    {
        if (Phase == TakeoverPhase.Finished)
        {
            return;
        }

        if (Phase == TakeoverPhase.Moving)
        {
            Move = MoveResult.BotLost;
        }

        Lost = reason;
        LostTime = time;
        Release = ReleaseResult.BotLost;
        Phase = TakeoverPhase.Finished;
    }

    public void Tick(TakeoverObservation now)
    {
        if (Phase == TakeoverPhase.Finished)
        {
            return;
        }

        if (!now.Alive)
        {
            BotLost(now.Dead ? LostReason.Died : LostReason.Inactive, now.Time);
            return;
        }

        LastPosition = now.Position;
        if (Phase == TakeoverPhase.Moving)
        {
            TickMove(now);
        }
        else
        {
            TickObserve(now);
        }
    }

    private void TickMove(TakeoverObservation now)
    {
        if (now.HasEnemy)
        {
            EndMove(MoveResult.Interrupted, now);
            return;
        }

        if (now.Position.DistanceTo(Destination) <= _settings.ArrivalDistance)
        {
            EndMove(MoveResult.Arrived, now);
            return;
        }

        if (now.Time - _startTime >= _settings.MoveTimeout)
        {
            EndMove(MoveResult.TimedOut, now);
            return;
        }

        if (now.Position.DistanceTo(_progressPosition) >= _settings.StallDistance)
        {
            _progressPosition = now.Position;
            _progressTime = now.Time;
        }
        else if (now.Time - _progressTime >= _settings.StallTime)
        {
            EndMove(MoveResult.Stalled, now);
        }
    }

    private void TickObserve(TakeoverObservation now)
    {
        DistanceAfterRelease = Math.Max(DistanceAfterRelease, now.Position.DistanceTo(_releasePosition));
        if (now.NativeDecision is not null)
        {
            DecisionAfter = now.NativeDecision;
            _firstDecision ??= now.NativeDecision;
            _changedDecision |= now.NativeDecision != _firstDecision;
        }

        if (now.Time - _releaseTime < _settings.ObserveTime)
        {
            return;
        }

        bool resumed = now.NativeUpdates - _releaseUpdates >= _settings.MinNativeUpdates && _firstDecision is not null;
        bool active = _changedDecision || DistanceAfterRelease >= _settings.StallDistance;
        Release = !resumed ? ReleaseResult.Failed : active ? ReleaseResult.Clean : ReleaseResult.Review;
        Phase = TakeoverPhase.Finished;
    }
}
