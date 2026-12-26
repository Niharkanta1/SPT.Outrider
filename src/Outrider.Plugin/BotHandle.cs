using EFT;
using EFT.InventoryLogic;
using Outrider.Core;
using Outrider.Core.Recording;
using UnityEngine;
using UnityEngine.AI;

namespace Outrider.Plugin;

/// <summary>One living bot. This is the only type that touches a bot's game objects.</summary>
internal sealed class BotHandle(BotOwner owner, int id)
{
    private const float WalkSpeed = 0.7f;
    private const float RunSpeed = 1f;
    private const float StandingPose = 1f;
    private const float ReachDistance = 0.7f;
    private BotSettingsInGameModif? _skill;
    private BotSettingsInGameModif? _panic;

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

    public float NextKnowledge { get; set; }

    public string BotType { get; } = owner.Role.ToString();

    public BotGroup Group { get; } = BotTypes.GroupOf(owner.Role.ToString());

    public Personality Personality { get; set; } = new(PersonalityProfile.Tactical, 50, 50, 50, 50);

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
    public bool MoveTo(Vector3 destination, bool thorough = false, bool run = false)
    {
        if (owner.BotLay is { IsLay: true } lay)
        {
            lay.GetUp(false);
        }

        owner.Mover.Stop();
        owner.Mover.SetPose(StandingPose);
        owner.Mover.SetTargetMoveSpeed(run ? RunSpeed : WalkSpeed);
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

    public Vector3 LookDirection() => owner.LookDirection;

    public void LookTo(Vector3 direction) => owner.Steering.LookToDirection(direction);

    /// <summary>The bot's current target, or zero.</summary>
    public int TargetId() => owner.Memory?.GoalEnemy?.Person?.Id ?? 0;

    public bool CanRun() => owner.CanSprintPlayer && !owner.Mover.NoSprint;

    public void KeepRunning()
    {
        if (!owner.Mover.Sprinting && CanRun())
        {
            owner.Sprint(true);
        }
    }

    public void StopRunning()
    {
        if (owner.Mover.Sprinting)
        {
            owner.Sprint(false);
        }
    }

    public void LookAtTarget()
    {
        if (owner.Memory?.GoalEnemy is { } enemy)
        {
            owner.Steering.LookToPoint(enemy.EnemyLastPosition + Vector3.up);
        }
    }

    /// <summary>All body parts together, 0 to 1.</summary>
    public float Health() => owner.HealthController?.GetBodyPartHealth(EBodyPart.Common, false).Normalized ?? 1;

    /// <summary>Seconds since the last hit, or a large number.</summary>
    public float SinceHit() => owner.Memory is { LastTimeHit: > 0 } memory ? Time.time - memory.LastTimeHit : float.MaxValue;

    public bool InCover() => owner.Memory?.IsInCover ?? false;

    /// <summary>The game's own cover places around a point near the bot.</summary>
    public Il2CppSystem.Collections.Generic.List<CustomNavigationPoint>? CoverPoints(Vector3 around, float distance) => owner.Covers?.GetClosePoints(around, distance);

    /// <summary>Not blocked, and not taken by another bot. The game knows bots by its own numbers, not by <see cref="Id"/>.</summary>
    public bool CanUse(CustomNavigationPoint point) => !point.IsSpotted && point.IsFreeById(owner.Id);

    public void StandUp() => owner.Mover.SetPose(StandingPose);

    /// <summary>Makes the bot as low as its cover.</summary>
    public void DuckBehind(CoverLevel level) => owner.Mover.SetPose(level == CoverLevel.Stay ? StandingPose : 0);

    /// <summary>Reserves the place, and lets the native brain go on from it afterwards.</summary>
    public void TakeCoverPoint(CustomNavigationPoint point) => owner.Memory.SetCoverPoints(point, "Outrider");

    public bool IsReloading() => owner.WeaponManager?.Reload?.Reloading ?? false;

    /// <param name="below">Reloads only with less than this share of a magazine left.</param>
    /// <returns>True when a reload started.</returns>
    public bool TryReload(float below)
    {
        BotReload? reload = owner.WeaponManager?.IsWeaponReady == true ? owner.WeaponManager.Reload : null;
        return reload is not null && !reload.Reloading && reload.MaxBulletCount > 0
            && reload.BulletCount < reload.MaxBulletCount * below && reload.CanReload(false) && reload.TryReload();
    }

    public bool IsHealing() => owner.Medecine is { } medicine && (medicine.Using || medicine.FirstAid.Using || medicine.SurgicalKit.Using);

    /// <summary>Wounds the bot has the means to treat.</summary>
    public bool HasWounds() => owner.Medecine is { } medicine && 
        ((medicine.FirstAid.Damaged && medicine.FirstAid.HaveSmth2Use) || medicine.SurgicalKit.HaveWork);

    /// <returns>True when the bot started to treat a wound. The game can refuse without an error.</returns>
    public bool TryHeal()
    {
        if (owner.Medecine is not { } medicine)
        {
            return false;
        }

        if (medicine.FirstAid.Have2Do && medicine.FirstAid.ShallStartUse())
        {
            medicine.FirstAid.TryApplyToCurrentPart(null, null);
            if (medicine.FirstAid.Using)
            {
                return true;
            }
        }

        if (medicine.SurgicalKit.HaveWork && medicine.SurgicalKit.ShallStartUse())
        {
            medicine.SurgicalKit.ApplyToCurrentPart(null);
            return medicine.SurgicalKit.Using;
        }

        return false;
    }

    public void CancelHealing()
    {
        if (owner.Medecine is not { } medicine)
        {
            return;
        }

        if (medicine.FirstAid.Using)
        {
            medicine.FirstAid.CancelCurrent();
        }

        if (medicine.SurgicalKit.Using)
        {
            medicine.SurgicalKit.CancelCurrent();
        }
    }

    /// <summary>Changes when one treatment ends and another begins. Never the default value during a treatment.</summary>
    public (IntPtr Item, float LastEnd, bool Surgery) TreatmentMark()
    {
        BotMedecine medicine = owner.Medecine;
        bool surgery = medicine.SurgicalKit.Using;
        Meds? item = surgery ? medicine.SurgicalKit.CurUsingMeds : medicine.FirstAid.CurUsingMeds;
        return (item?.Pointer ?? 1, medicine.FirstAid.LastEndTime, surgery);
    }

    /// <summary>State of the wounds and of the item in use, or of the same item and body part as before.</summary>
    public Treatment ReadTreatment(Treatment? before = null)
    {
        BotMedecine medicine = owner.Medecine;
        bool surgery = medicine.SurgicalKit.Using;
        bool firstAid = medicine.FirstAid.Using;
        BotAbstractMedsToPart kit = surgery ? medicine.SurgicalKit : medicine.FirstAid;
        Meds? item = before is null ? surgery || firstAid ? kit.CurUsingMeds : null : before.Item;
        EBodyPart part = before?.Part ?? (kit._bodyPartToHeal is { HasValue: true } chosen ? chosen.Value : EBodyPart.Common);
        return new Treatment(
            before?.Kind ?? (surgery ? "surgery" : firstAid ? "first aid" : "injector"),
            item,
            before?.ItemName ?? item?.StringTemplateId ?? "-",
            part,
            Health(),
            owner.HealthController?.GetBodyPartHealth(part, false).Normalized ?? 0,
            medicine.FirstAid.IsBleeding,
            item?.MedKitComponent?.HpResource ?? 0);
    }

    /// <summary>Wounds as the game counts them, to see whether a treatment helped.</summary>
    public (float Health, bool Bleeding) Wounds() => (Health(), owner.Medecine?.FirstAid.IsBleeding ?? false);

    /// <summary>When the bot last pulled the trigger, in game time.</summary>
    public float LastTrigger() => owner.ShootData?.LastTriggerPressd ?? 0;

    /// <summary>The game's own numbers for the last aim.</summary>
    public (float Distance, float Time, float Spread)? ReadAim() =>
        owner.AimingManager?.CurrentAiming?.TryCast<BotAimingData>() is { } aim ? (aim.LastDist2Target, aim.LastAimTime, aim.LastSpreadCount) : null;

    public (int Enemy, float SeenAt)? ReadFirstSight() =>
        owner.Memory?.GoalEnemy is { HaveSeenPersonal: true, Person: { } person } enemy && enemy.FirstTimeSeen > 0 ? (person.Id, enemy.FirstTimeSeen) : null;

    /// <summary>Identifies the values that <see cref="SetSkill"/> changes.</summary>
    public IntPtr SkillPointer() => owner.Settings?.Current?.Pointer ?? IntPtr.Zero;

    public SkillValues? ReadSkill() => owner.Settings?.Current is { } now
        ? new SkillValues(now._runtimeVisionEffectK, now.CurrentAccuratySpeed, now.CurrentScattering, now.CurrentVisibleDistance, now.CurrentHearingSense)
        : null;

    /// <summary>Multiplies the game's values for this bot until it is gone. Call once per set of values.</summary>
    public void SetSkill(SkillFactors factors)
    {
        _skill = new BotSettingsInGameModif
        {
            RuntimeVisionEffectK = factors.SightGain,
            AccuratySpeedCoef = factors.AimTime,
            ScatteringCoef = factors.Spread,
            PriorityScatteringCoef = factors.Spread,
            VisibleDistCoef = factors.SightRange,
            HearingDistCoef = factors.HearingRange,
        };
        owner.Settings.Current.Apply(_skill, 0);
    }

    /// <param name="spread">Times the normal spread; 1 ends the panic.</param>
    public void SetPanic(float spread)
    {
        if (_panic is not null)
        {
            owner.Settings.Current.Dismiss(_panic);
            _panic = null;
        }

        if (spread > 1)
        {
            _panic = new BotSettingsInGameModif { ScatteringCoef = spread, PriorityScatteringCoef = spread };
            owner.Settings.Current.Apply(_panic, 0);
        }
    }

    /// <summary>The game replaced the values, so nothing of ours is in them.</summary>
    public void ForgetSkill()
    {
        _skill = null;
        _panic = null;
    }

    internal sealed record Treatment(string Kind, Meds? Item, string ItemName, EBodyPart Part, float Health, float PartHealth, bool Bleeding, float Resource)
    {
        public string PartName => Part.ToString();
    }

    /// <summary>Leaves no movement of ours behind and asks the native brain for a fresh decision.</summary>
    public void ReturnToNative()
    {
        StopRunning();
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

    /// <summary>What the bot knows about its target, or null without one. Changes nothing.</summary>
    /// <param name="time">Raid time for the record. The game stores its own times in Unity time.</param>
    public KnowledgeRecord? ReadKnowledge(float time)
    {
        const float never = 9999;
        EnemyInfo? enemy = owner.Memory?.GoalEnemy;
        IPlayer? person = enemy?.Person;
        if (enemy is null || person is null)
        {
            return null;
        }

        float unityTime = Time.time;
        // The game also sets this mark for bots that only sensed the target; their time is then far in the past.
        float sinceOwn = unityTime - enemy.PersonalLastSeenTime;
        bool seenItself = enemy.HaveSeenPersonal && enemy.PersonalLastSeenTime > 0;
        float since = unityTime - enemy.TimeLastSeenReal;
        return new KnowledgeRecord(
            time,
            Id,
            person.Id,
            !person.IsAI,
            enemy.VisibleType.ToString(),
            seenItself,
            seenItself ? Round(sinceOwn) : -1,
            enemy.HaveSeen ? Round(Math.Clamp(since, 0, never)) : never,
            ToCore(enemy.EnemyLastPosition),
            ToCore(enemy.CurrPosition),
            Held ? null : Decision());

        static float Round(float value) => MathF.Round(value, 1);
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
