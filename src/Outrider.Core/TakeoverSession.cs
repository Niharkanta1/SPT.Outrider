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
    NoPath,
    Stuck,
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

public sealed record TakeoverSettings(float ActiveDistance = 0.4f, float ObserveTime = 45, int MinNativeUpdates = 10);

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
/// One takeover test: control a bot until its journey ends, then release it and
/// check that the native brain carries on. Contains no game calls.
/// </summary>
public sealed class TakeoverSession
{
    private readonly TakeoverSettings _settings;
    private float _releaseTime;
    private Vec3 _releasePosition;
    private long _releaseUpdates;
    private string? _firstDecision;
    private bool _changedDecision;
    private readonly List<string> _doorStates = [];

    public TakeoverSession(int botId, Vec3 start, Vec3 destination, TakeoverSettings settings)
    {
        BotId = botId;
        Destination = destination;
        _settings = settings;
        LastPosition = start;
    }

    public int BotId { get; }

    public Vec3 Destination { get; }

    public string BotType { get; init; } = "unknown";

    /// <summary>The native behaviour that was active before the takeover.</summary>
    public string? LayerBefore { get; init; }

    /// <summary>Every state of the door on the way, in order; empty without a door.</summary>
    public IReadOnlyList<string> DoorStates => _doorStates;

    /// <summary>State of the door when the bot was first seen on its far side; null when it never got there.</summary>
    public string? PassedWhile { get; private set; }

    /// <summary>How close the bot came to the middle of the doorway.</summary>
    public float DoorDistance { get; private set; } = float.MaxValue;

    /// <summary>Straight distance to the goal at the start, for trips the game cannot search in one go; otherwise 0.</summary>
    public float LongTrip { get; init; }

    /// <summary>Partial paths followed on the way.</summary>
    public int Stages { get; set; }

    public int Recoveries { get; set; }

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

    /// <param name="beyond">The bot is on the far side of the doorway.</param>
    public void SeeDoor(string state, float distance, bool beyond)
    {
        if (_doorStates.Count == 0 || _doorStates[^1] != state)
        {
            _doorStates.Add(state);
        }

        DoorDistance = Math.Min(DoorDistance, distance);
        if (beyond)
        {
            PassedWhile ??= state;
        }
    }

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
            if (now.HasEnemy)
            {
                EndMove(MoveResult.Interrupted, now);
            }
        }
        else
        {
            TickObserve(now);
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
        bool active = _changedDecision || DistanceAfterRelease >= _settings.ActiveDistance;
        Release = !resumed ? ReleaseResult.Failed : active ? ReleaseResult.Clean : ReleaseResult.Review;
        Phase = TakeoverPhase.Finished;
    }
}
