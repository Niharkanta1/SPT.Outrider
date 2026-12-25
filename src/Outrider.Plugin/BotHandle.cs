using EFT;
using Outrider.Core;
using UnityEngine;
using UnityEngine.AI;

namespace Outrider.Plugin;

/// <summary>One living bot. This is the only type that touches a bot's game objects.</summary>
internal sealed class BotHandle(BotOwner owner, int id)
{
    private const float WalkSpeed = 0.7f;
    private const float StandingPose = 1f;
    private const float ReachDistance = 0.7f;

    public int Id { get; } = id;

    public IntPtr Pointer { get; } = owner.Pointer;

    public IntPtr AgentPointer { get; private set; }

    /// <summary>Counts only updates that reached the native brain.</summary>
    public long NativeUpdates { get; set; }

    public TakeoverSession? Session { get; set; }

    public int Takeovers { get; set; }

    public bool Held => Session is { HoldsBot: true };

    public string BotType { get; } = owner.Role.ToString();

    /// <summary>
    /// The agent is created after activation, and the game can replace it during a raid, so it is looked up repeatedly.
    /// </summary>
    /// <returns>True when the agent differs from the last one seen.</returns>
    public bool RefreshAgent(out IntPtr previous)
    {
        previous = AgentPointer;
        AgentPointer = owner.Brain?.Agent?.Pointer ?? IntPtr.Zero;
        return AgentPointer != previous;
    }

    public bool IsAlive() => owner != null && !owner.IsDead && owner.BotState == EBotState.Active;

    public bool IsDead() => owner != null && owner.IsDead;

    public string? ActiveLayer() => owner.Brain?.BaseBrain?.CurLayer?.Name();

    public string? Decision() => owner.Brain?.Agent?.LastNode;

    public bool HasEnemy() => owner.Memory?.GoalEnemy is not null;

    public Vector3 Position() => owner.Position;

    public TakeoverObservation Observe(float time)
    {
        if (!IsAlive())
        {
            return new TakeoverObservation(time, default, false, false, NativeUpdates, null, IsDead());
        }

        return new TakeoverObservation(time, ToCore(Position()), true, HasEnemy(), NativeUpdates, Decision());
    }

    public bool MoveTo(Vector3 destination)
    {
        owner.Mover.Stop();
        owner.Mover.SetPose(StandingPose);
        owner.Mover.SetTargetMoveSpeed(WalkSpeed);
        NavMeshPathStatus status = owner.Mover.GoToPoint(destination, true, ReachDistance);
        return status == NavMeshPathStatus.PathComplete;
    }

    public void LookAhead() => owner.Steering.LookToMovingDirection();

    /// <summary>Leaves no movement of ours behind and asks the native brain for a fresh decision.</summary>
    public void ReturnToNative()
    {
        owner.Mover.Stop();
        owner.Brain.BaseBrain?.CalcActionNextFrame();
    }

    /// <summary>
    /// Asks the native behaviours in the game's own order which one would run now. Starts nothing.
    /// </summary>
    public (string? Name, int Priority) FindNativeWish()
    {
        var layers = owner.Brain?.BaseBrain?._activeLayers;
        int count = layers?.Count ?? 0;
        for (int i = 0; i < count; i++)
        {
            AICoreLayer<BotLogicDecision> layer = layers![i];
            if (layer.ShallUseNow())
            {
                return (layer.Name(), layer.Priority);
            }
        }

        return (null, 0);
    }

    /// <summary>Reads what a real decision would need, so its cost can be measured.</summary>
    public int ReadSnapshot()
    {
        Vector3 position = owner.Position;
        Vector3 look = owner.LookDirection;
        BotMover mover = owner.Mover;
        BotMemory memory = owner.Memory;
        int checksum = owner.IsDead ? 1 : 0;
        checksum += (int)owner.BotState;
        checksum += mover.IsMoving ? 2 : 0;
        checksum += mover.HasPathAndNoComplete ? 4 : 0;
        checksum += memory.GoalEnemy is not null ? 8 : 0;
        checksum += position.x > look.x ? 16 : 0;
        return checksum;
    }

    public static Vec3 ToCore(Vector3 value) => new(value.x, value.y, value.z);
}
