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

    /// <summary>The native behaviours this bot has, in the game's own order.</summary>
    public List<NativeLayer> ReadLayers()
    {
        var result = new List<NativeLayer>();
        var layers = owner.Brain?.BaseBrain?._activeLayers;
        for (int i = 0; i < (layers?.Count ?? 0); i++)
        {
            result.Add(new NativeLayer(layers![i].Name(), layers[i].Priority));
        }

        return result;
    }

    public static Vec3 ToCore(Vector3 value) => new(value.x, value.y, value.z);
}
