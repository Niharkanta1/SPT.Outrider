using EFT;
using Outrider.Core;
using Outrider.Core.Recording;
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

    public BotMind Mind { get; } = new();

    /// <summary>True while a module controls the bot and its native brain is paused.</summary>
    public bool Held => Mind.Lease is not null;

    /// <summary>Last answer of <see cref="FindNativeWish"/>, and when it should be asked again.</summary>
    public (string? Name, int Priority) Wish { get; set; }

    public float NextWish { get; set; }

    public string BotType { get; } = owner.Role.ToString();

    public bool Protected { get; } = BotTypes.IsProtected(owner.Role.ToString());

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

    /// <param name="thorough">Lets the game link a way through its own waypoints when a direct search fails. Can take over 10 ms.</param>
    public bool MoveTo(Vector3 destination, bool thorough = false)
    {
        owner.Mover.Stop();
        owner.Mover.SetPose(StandingPose);
        owner.Mover.SetTargetMoveSpeed(WalkSpeed);
        NavMeshPathStatus status = owner.Mover.GoToPoint(destination, true, ReachDistance, onlyShortTrie: !thorough);
        return status == NavMeshPathStatus.PathComplete;
    }

    /// <summary>
    /// Runs the game's own door code: it opens the door in the bot's way. Native actions call it on every
    /// brain update, so a held bot needs it from us, or it walks through shut doors.
    /// </summary>
    public void UseDoors() => owner.DoorOpener?.UpdateDoorInteractionStatus();

    /// <summary>What the game's door code thinks, for notes.</summary>
    public string DoorThoughts() => owner.DoorOpener is { } opener
        ? $"near {opener.NearDoor}, door to open {opener.HaveDoorToOpen}, interacting {opener.Interacting}, last {opener._lastFrameDoorInteractionStatus}"
        : "no door code";

    /// <summary>True while the game's own door handling is busy with this bot.</summary>
    public bool AtDoor() => owner.DoorOpener is { } opener && (opener.Interacting || opener.NearDoor);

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

    /// <summary>Copies everything one evaluation needs. Game objects are not read again until the next one.</summary>
    public BotSnapshot ReadSnapshot(float time, IReadOnlyList<Vector3> humans)
    {
        Vector3 position = owner.Position;
        float nearest = float.MaxValue;
        for (int i = 0; i < humans.Count; i++)
        {
            nearest = Math.Min(nearest, (humans[i] - position).sqrMagnitude);
        }

        BotMemory? memory = owner.Memory;
        EnemyInfo? enemy = memory?.GoalEnemy;
        Lease? lease = Mind.Lease;
        AICoreLayer<BotLogicDecision>? layer = lease is null ? owner.Brain?.BaseBrain?.CurLayer : null;
        return new BotSnapshot(
            time,
            Id,
            ToCore(position),
            humans.Count == 0 ? BotSnapshot.NoPlayer : MathF.Sqrt(nearest),
            enemy is not null,
            enemy is not null && enemy.IsVisible,
            memory?.IsUnderFire ?? false,
            owner.Mover?.IsMoving ?? false,
            Protected,
            lease is null ? layer?.Name() : lease.LayerBefore,
            lease?.PriorityBefore ?? layer?.Priority ?? 0,
            lease is null ? Decision() : null,
            lease is null ? null : Wish.Name,
            lease is null ? 0 : Wish.Priority).Rounded();
    }

    /// <returns>One native behaviour, in the game's own order, or null after the last one.</returns>
    public NativeLayer? ReadLayer(int index)
    {
        var layers = owner.Brain?.BaseBrain?._activeLayers;
        return index < (layers?.Count ?? 0) ? new NativeLayer(layers![index].Name(), layers[index].Priority) : null;
    }

    public static Vec3 ToCore(Vector3 value) => new(value.x, value.y, value.z);
}
