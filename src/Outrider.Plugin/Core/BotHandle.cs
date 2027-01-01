using Comfort.Common;
using EFT;
using EFT.Ballistics;
using EFT.HealthSystem;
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
    private const float FullLean = 5;

    /// <summary>A bot counts as fighting this long after the last sight of an enemy, in seconds.</summary>
    private const float FightLasts = 25;

    /// <summary>Metres. Farther away an enemy does not make the bot break off its surgery.</summary>
    private const float SurgeryDanger = 80;
    private static readonly AIGreandeAng[] ThrowAngles = [AIGreandeAng.ang25, AIGreandeAng.ang35, AIGreandeAng.ang45, AIGreandeAng.ang15, AIGreandeAng.ang55];
    private BotSettingsInGameModif? _skill;
    private BotSettingsInGameModif? _panic;
    private BotSettingsInGameModif? _senses;
    private const float LeastPause = 1.5f;

    /// <summary>Longer than the time between two looks at the hands.</summary>
    private const float SurgeryWait = 0.5f;
    private ShootFromPlace? _shooter;
    private (EnemyPartVision Sight, Vector3 Found, Vector3 Set)? _bodyPoint;
    private float _ownPause = -1;
    private float _gamePause;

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

    /// <summary>The game's own id of the bot's profile.</summary>
    public string ProfileId { get; } = owner.ProfileId;

    /// <summary>Where the bot appeared. Only the scripted test moves it.</summary>
    public Vec3 Home { get; set; } = ToCore(owner.Position);

    /// <summary>The bot does not search for a lost target further than this from <see cref="Home"/>.</summary>
    public float SearchLimit { get; set; } = float.MaxValue;

    public float NextKnowledge { get; set; }

    private const int MostSkills = 12;

    /// <summary>In the order in which a replay shows them.</summary>
    private static readonly EquipmentSlot[] ShownSlots =
    [
        EquipmentSlot.FirstPrimaryWeapon, EquipmentSlot.SecondPrimaryWeapon, EquipmentSlot.Holster, EquipmentSlot.ArmorVest, EquipmentSlot.TacticalVest,
        EquipmentSlot.Headwear, EquipmentSlot.Earpiece, EquipmentSlot.FaceCover, EquipmentSlot.Eyewear, EquipmentSlot.Backpack,
    ];

    public string BotType { get; } = owner.Role.ToString();

    public BotGroup Group { get; } = BotTypes.GroupOf(owner.Role.ToString());

    /// <summary>Goes where it likes and leaves through an exit, as players do. Scavs that stand for players do so too.</summary>
    public bool Wanders { get; set; } = BotTypes.GroupOf(owner.Role.ToString()) == BotGroup.Pmc;

    /// <summary>On its way out of the raid, so it stops for nothing but enemies.</summary>
    public bool GoesHome { get; set; }

    /// <summary>It was brought for a staged fight: it only fights, without errands and without going home.</summary>
    public bool Staged { get; set; }

    /// <summary>The type whose skills and character it gets. Player scavs think like PMCs; only their gear is poor.</summary>
    public string MindType => Wanders && Group == BotGroup.Scav ? "pmcUSEC" : BotType;

    /// <summary>Switched off by <see cref="Sleepers"/>.</summary>
    public bool Asleep { get; private set; }

    /// <summary>Stands still for a staged fight; no module may take it.</summary>
    public bool Waits { get; set; }

    /// <summary>Character of its group; null while it is alone.</summary>
    public Squad? Squad { get; set; }

    /// <summary>Its personality and skill as other mods can read them; null until they are chosen.</summary>
    public CharacterRecord? Description { get; set; }

    public Personality Personality { get; set; } = new(PersonalityProfile.Tactical, 50, 50, 50, 50);

    /// <summary>The last enemy it knew about. Lasts longer than the game's own memory.</summary>
    public ContactMemory Contact { get; } = new();

    /// <summary>Null when the bot keeps the game's own values.</summary>
    public SkillLevel? Rank { get; set; }

    /// <summary>Steps heard while its enemy was out of sight.</summary>
    public HeardSteps? Heard { get; set; }

    /// <summary>Seconds from a clear line of fire until it must be shooting.</summary>
    public float ReactionTime { get; set; } = Outrider.Core.Skill.Vanilla.ReactionTime;

    /// <summary>True while <see cref="Shoot"/> has to run in place of the native brain.</summary>
    public bool Shooting { get; private set; }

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

    /// <summary>
    /// Never lets the game link a way through its own waypoints when the direct search fails: measured, that takes up to 145 ms.
    /// </summary>
    /// <param name="run">At full speed, as is <see cref="Hurries"/>.</param>
    public bool MoveTo(Vector3 destination, bool run = false)
    {
        if (owner.BotLay is { IsLay: true } lay)
        {
            lay.GetUp(false);
        }

        owner.Mover.Stop();
        owner.Mover.SetPose(StandingPose);
        owner.Mover.SetTargetMoveSpeed(run || Hurries ? RunSpeed : WalkSpeed);
        NavMeshPathStatus status = owner.Mover.GoToPoint(destination, true, ReachDistance, onlyShortTrie: true);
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

    /// <summary>Walks upright at full speed instead of strolling.</summary>
    public bool Hurries { get; set; }

    public void LookAhead() => owner.Steering.LookToMovingDirection();

    public Vector3 LookDirection() => owner.LookDirection;

    public void LookTo(Vector3 direction) => owner.Steering.LookToDirection(direction);

    /// <summary>The bot's current target, or zero.</summary>
    /// <summary>Where the game measures the bot's sight from.</summary>
    public Vector3 HeadPoint() => owner.LookSensor.HeadPoint;

    /// <summary>The game's own test of the field of view. Walls do not count.</summary>
    public bool CouldSee(Vector3 place) => owner.LookSensor.IsPointInVisibleSector(place);

    /// <summary>For the debug view: how far the bot sees and hears, and what it knows about this person.</summary>
    public SenseState? ReadSenses(Player you)
    {
        if (owner.LookSensor is not { } look || owner.Settings is not { Current: { } now, FileSettings: { } file })
        {
            return null;
        }

        EnemyInfo? enemy = owner.Memory?.GoalEnemy;
        if (enemy?.Person?.Id != you.Id && !owner.EnemiesController.EnemyInfos.TryGetValue(you.Cast<IPlayer>(), out enemy))
        {
            enemy = null;
        }

        Awareness awareness = enemy is null ? Awareness.None
            : Sees(enemy) ? Awareness.Sees
            : enemy.IsVisible ? Awareness.Senses
            : enemy.HaveSeen ? Awareness.Knows
            : Awareness.None;
        return new SenseState(look.VisibleDist, now.CurrentHearingSense, file.Hearing.GUNSHOT_HEARING_COEF,
            look.IsFullSectorView ? (float)file.Look.FULL_SECTOR_VIEW_DIST : 0, awareness,
            awareness == Awareness.Knows ? Math.Clamp(Time.time - enemy!.TimeLastSeenReal, 0, 9999) : 0);
    }

    public int TargetId() => owner.Memory?.GoalEnemy?.Person?.Id ?? 0;

    public bool CanRun() => owner.CanSprintPlayer && !owner.Mover.NoSprint;

    /// <summary>For reports: why the bot cannot run.</summary>
    public string RunFlags() => $"can sprint {owner.CanSprintPlayer}, sprint forbidden {owner.Mover.NoSprint}, lies {owner.BotLay is { IsLay: true }}, legs {PartHealth(EBodyPart.LeftLeg):P0}/{PartHealth(EBodyPart.RightLeg):P0}";

    /// <summary>For running, 0 to 1.</summary>
    public float StaminaLeft() => owner.GetPlayer?.Physical?.Stamina?.NormalValue ?? 0;

    public void Halt() => owner.Mover.Stop();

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

    public bool IsRunning() => owner.Mover.Sprinting || owner.GetPlayer.IsSprintEnabled;

    public void LookAtTarget()
    {
        if (Guess() is { } guess)
        {
            owner.Steering.LookToPoint(guess.Place + Vector3.up);
        }
        else if (Contact.IsOpen)
        {
            owner.Steering.LookToPoint(ToUnity(Contact.Place) + Vector3.up);
        }
    }

    /// <summary>
    /// Keeps the game from forgetting an enemy that lives and is near, and moves the place where the bot and its group take it to be
    /// closer to the real one. How long ago it was really seen stays as it is.
    /// </summary>
    /// <param name="feel">Also a new place, not only the clock.</param>
    public (bool Kept, bool Felt) Track(bool feel)
    {
        if (owner.Memory?.GoalEnemy is not { HaveSeen: true, GroupInfo: { } group, Person: { } person } enemy || Sees(enemy) || !IsPlayerAlive(person)
            || owner.Settings?.FileSettings?.Mind is not { } mind)
        {
            return default;
        }

        float now = Time.time;
        float seen = now - enemy.TimeLastSeenReal;
        Vector3 real = enemy.CurrPosition;
        float distance = Vector3.Distance(real, owner.Position);
        if (!SixthSense.Keeps(seen, distance, Personality.MemoryTime))
        {
            return default;
        }

        bool kept = false;
        if (SixthSense.Age(now - group.EnemyLastSeenTimeSense, mind.TIME_TO_FORGOR_ABOUT_ENEMY_SEC) is { } age)
        {
            group.EnemyLastSeenTimeSense = now - age;
            kept = true;
        }

        if (!feel || seen < SixthSense.From)
        {
            return (kept, false);
        }

        Vector3 place = ToUnity(SixthSense.Place(ToCore(real), SixthSense.Error(Rank, distance), UnityEngine.Random.value, UnityEngine.Random.value));

        // On ground that can be walked, and not on another floor.
        if (!NavMesh.SamplePosition(place, out NavMeshHit ground, 3, NavMesh.AllAreas) || Mathf.Abs(ground.position.y - real.y) > 1.5f)
        {
            if (!NavMesh.SamplePosition(real, out ground, 3, NavMesh.AllAreas))
            {
                return (kept, false);
            }
        }

        // The field, because the property would also count as a new sight.
        group._enemyLastPosition = ground.position;
        group.IsLastPositionChecked = false;
        return (kept, true);

        static bool IsPlayerAlive(IPlayer person) => person.HealthController is { IsAlive: true };
    }

    /// <summary>Tells the enemies of different groups apart.</summary>
    public IntPtr EnemyKey() => owner.Memory?.GoalEnemy?.GroupInfo?.Pointer ?? IntPtr.Zero;

    /// <summary>The bot gets the small helps of <see cref="GuessRules"/> and <see cref="CreditRules"/>.</summary>
    public bool Helped { get; set; }

    /// <summary>Where the bot takes its target to be, and seconds since the last news of it. Null without a target.</summary>
    public (Vector3 Place, float Since)? Guess()
    {
        if (owner.Memory?.GoalEnemy is not { } enemy)
        {
            return null;
        }

        float since = enemy.HaveSeen ? Time.time - enemy.TimeLastSeenReal : float.MaxValue;
        Vector3 believed = enemy.EnemyLastPosition;
        return (Helped ? ToUnity(GuessRules.Place(ToCore(believed), ToCore(enemy.CurrPosition), since, Rank)) : believed, since);
    }

    /// <summary>Like <see cref="ReadKnowledge"/>, with the guess in place of what the game believes. For looking and aiming.</summary>
    public KnowledgeRecord? ReadGuess(float time) => ReadKnowledge(time) is { } known ? Helped ? GuessRules.Sharpen(known, Rank) : known : null;

    /// <summary>The place that the bot must look at although the game looks elsewhere, see <see cref="FightHelp"/>.</summary>
    public Vector3? Faces { get; set; }

    /// <summary>A grenade that explodes into fragments is at hand, and the bot is not throwing.</summary>
    public bool HasFragGrenade() => owner.WeaponManager?.Grenades is { ThrowindNow: false, grenade: { } item } && item.ThrowType == ThrowWeapType.frag_grenade;

    public bool IsThrowing() => owner.WeaponManager?.Grenades is { ThrowindNow: true };

    /// <summary>Looks for a curve on which a grenade gets there, the flat ones first, because they are quicker.</summary>
    /// <returns>False when a wall is in the way of all of them.</returns>
    public bool AimGrenade(Vector3 target)
    {
        if (owner.WeaponManager?.Grenades is not { } grenades || owner.GetPlayer?.PlayerBones?.BodyTransform is not { } body
            || owner.Settings?.FileSettings?.Grenade is not { } values)
        {
            return false;
        }

        Vector3 from = body.position;
        foreach (AIGreandeAng angle in ThrowAngles)
        {
            if (AIGrenadeHelper.CanThrowGrenade2(from, target, grenades.MaxPower, angle, -1, values.MIN_THROW_DIST_PERCENT_0_1) is { CanThrow: true } way)
            {
                return grenades.SetThrowData(way);
            }
        }

        return false;
    }

    /// <summary>Turns to where the grenade must go and throws once it looks there. Call until <see cref="IsThrowing"/>.</summary>
    public void ThrowGrenade() => owner.WeaponManager?.Grenades?.DoThrow();

    /// <summary>What to do about an enemy that the game has forgotten.</summary>
    public ContactPlan PlanForContact(float now) =>
        ContactRules.Choose(Contact, Personality, now, ToCore(owner.Position), Health(), Contact.Place.DistanceTo(Home), SearchLimit);

    /// <summary>Metres to the current target; very large without one.</summary>
    public float TargetDistance() => owner.Memory?.GoalEnemy?.Distance ?? 1000;

    public void LookAt(Vector3 point) => owner.Steering.LookToPoint(point);

    /// <summary>Call often: the game decides when the finger really moves.</summary>
    public void PullTrigger() => owner.ShootData?.Shoot();

    public void ReleaseTrigger() => owner.ShootData?.EndShoot();

    /// <summary>0 to 1; 1 when unknown.</summary>
    public float MagazineShare() => owner.WeaponManager?.Reload is { MaxBulletCount: > 0 } reload ? reload.BulletCount / (float)reload.MaxBulletCount : 1;

    /// <summary>Chosen by <see cref="HeadAim"/>: the bot aims for the head while it can hit it.</summary>
    public bool WantsHead { get; set; }

    /// <summary>
    /// Runs right before the game aims. The game takes the middle of the body whenever it can hit it and never looks for another part,
    /// so the point on the body moves to where the head is open. Afterwards, the old point comes back.
    /// </summary>
    public void AimForHead()
    {
        if (!WantsHead && _bodyPoint is null)
        {
            return;
        }

        if (WantsHead && owner.Memory?.GoalEnemy is { } enemy && enemy.Distance <= HeadRules.Farthest
            && enemy.TryGetEnemyPartVision(BodyPartType.head, out EnemyPartVision sight) && sight is { Visible: true, CanShoot: true }
            && enemy.TryGetEnemyPartVision(BodyPartType.body, out EnemyPartVision target) && target is { CanShoot: true }
            && enemy.TryGetEnemyPart(BodyPartType.head, out EnemyPart head) && head?._bifacialTransform is { } skull
            && enemy.TryGetEnemyPart(BodyPartType.body, out EnemyPart body) && body?._bifacialTransform is { } chest)
        {
            if (_bodyPoint is { } old && old.Sight.Pointer != target.Pointer)
            {
                ReturnBodyPoint();
            }

            // The game measures the point anew all the time; what it found last is what comes back.
            Vector3 found = target.LastShootCastOffsetLocal;
            if (_bodyPoint is not { } now || found != now.Set)
            {
                _bodyPoint = (target, found, found);
            }

            Vector3 point = chest.InverseTransformVector(skull.position + skull.TransformVector(sight.LastShootCastOffsetLocal) - chest.position);
            target.LastShootCastOffsetLocal = point;
            _bodyPoint = _bodyPoint!.Value with { Set = target.LastShootCastOffsetLocal };
            return;
        }

        ReturnBodyPoint();
    }

    private void ReturnBodyPoint()
    {
        if (_bodyPoint is { } point && point.Sight.LastShootCastOffsetLocal == point.Set)
        {
            point.Sight.LastShootCastOffsetLocal = point.Found;
        }

        _bodyPoint = null;
    }

    /// <summary>Metres between the point that the bot aims at, without its spread, and the head of its target.</summary>
    public float? AimsBesideHead() =>
        owner.AimingManager?.CurrentAiming is { } aiming && owner.Memory?.GoalEnemy is { } enemy
        && enemy.TryGetEnemyPart(BodyPartType.head, out EnemyPart head) && head is not null ? Vector3.Distance(aiming.RealTargetPoint, head.Position) : null;

    /// <summary>The bot sees its enemy and nothing stands in the line of fire.</summary>
    public bool HasClearShot() => owner.Memory?.GoalEnemy is { IsVisible: true, CanShoot: true };

    /// <summary>What <see cref="FightWatch"/> needs to know about the current target.</summary>
    public (int Enemy, bool Visible, bool Clear)? ReadLineOfFire() =>
        owner.Memory?.GoalEnemy is { Person: { } person } enemy ? (person.Id, enemy.IsVisible, enemy.IsVisible && enemy.CanShoot) : null;

    public float SinceTrigger() => Time.time - LastTrigger();

    /// <summary>Where to aim at an enemy in the open: the head for a bot that wants it, else the chest, else what can be hit. Null without a line of fire.</summary>
    public Vector3? ShotPoint()
    {
        if (owner.Memory?.GoalEnemy is not { } enemy || HasLostTarget())
        {
            return null;
        }

        Vector3? head = Open(BodyPartType.head);
        return WantsHead && head is not null ? head : Open(BodyPartType.body) ?? head;

        Vector3? Open(BodyPartType type)
        {
            if (!enemy.TryGetEnemyPartVision(type, out EnemyPartVision sight) || sight is not { Visible: true, CanShoot: true }
                || !enemy.TryGetEnemyPart(type, out EnemyPart part) || part is null)
            {
                return null;
            }

            Vector3 place = part.Position;
            return place;
        }
    }

    /// <summary>Until <see cref="EndShooting"/>, the game's own action for shooting from the spot runs instead of the native brain.</summary>
    public void BeginShooting()
    {
        _shooter ??= new ShootFromPlace(owner);
        Shooting = true;
    }

    /// <summary>Call once per brain update, as the game does.</summary>
    public void Shoot()
    {
        // The action reads the target without checking it, or whether it is still in the raid.
        if (HasEnemy() && !HasLostTarget())
        {
            _shooter!.UpdateNodeByBrain(null);
        }
    }

    public void EndShooting()
    {
        Shooting = false;
        owner.ShootData?.EndShoot();
    }

    /// <summary>All body parts together, 0 to 1.</summary>
    public float Health() => owner.HealthController?.GetBodyPartHealth(EBodyPart.Common, false).Normalized ?? 1;

    public bool IsBleeding() => owner.Medecine?.FirstAid?.IsBleeding ?? false;

    /// <summary>What killed the bot, for reports.</summary>
    public string CauseOfDeath()
    {
        try
        {
            Player body = owner.GetPlayer;
            string killer = body.LastAggressor is not { } other ? "nobody known"
                : other.IsAI ? $"{other.Profile?.Info?.Settings?.Role} (player {other.Id})"
                : $"a human (player {other.Id})";
            return $"{body.LastDamageType} by {killer}, {body.LastDamagedBodyPart}";
        }
        catch (Exception error)
        {
            // The body can already be gone. The death itself still counts.
            return $"unknown ({error.Message})";
        }
    }

    /// <summary>Seconds since the last hit, or a large number.</summary>
    public float SinceHit() => owner.Memory is { LastTimeHit: > 0 } memory ? Time.time - memory.LastTimeHit : float.MaxValue;

    public bool InCover() => owner.Memory?.IsInCover ?? false;

    /// <summary>The game keeps one copy of every cover place per bot.</summary>
    public CustomNavigationPoint? OwnView(GroupPoint place) => place._childs is { } copies && copies.ContainsKey(owner.Id) ? place.GetById(owner.Id) : null;

    /// <summary>The cover place that the game chose for the bot.</summary>
    public Vec3? ChosenCover() => owner.Memory?.CurCustomCoverPoint is { } point ? ToCore(point.Position) : null;

    /// <summary>Not blocked, and not taken by another bot. The game knows bots by its own numbers, not by <see cref="Id"/>.</summary>
    public bool CanUse(CustomNavigationPoint point) => !point.IsSpotted && point.IsFreeById(owner.Id);

    public void StandUp() => owner.Mover.SetPose(StandingPose);

    /// <summary>Makes the bot as low as its cover.</summary>
    public void DuckBehind(CoverLevel level) => owner.Mover.SetPose(level == CoverLevel.Stay ? StandingPose : 0);

    /// <summary>Reserves the place, and lets the native brain go on from it afterwards.</summary>
    public void TakeCoverPoint(CustomNavigationPoint point) => owner.Memory.SetCoverPoints(point, "Outrider");

    /// <summary>Which side of its cover the bot can lean around (-1 left, 1 right, 0 none), and whether it can look over it.</summary>
    public (int Side, bool Low, bool Both)? ReadCoverEdges()
    {
        if (owner.Memory?.CurCustomCoverPoint is not { } point)
        {
            return null;
        }

        int side = point.CanLookLeft && point.CanLookRight ? (point.TiltType == BotTiltType.left ? -1 : 1)
            : point.CanLookLeft ? -1
            : point.CanLookRight ? 1
            : 0;
        return (side, point.CoverLevel != CoverLevel.Stay, point.CanLookLeft && point.CanLookRight);
    }

    /// <param name="side">-1 left, 1 right, 0 upright.</param>
    public void Lean(int side) => owner.GetPlayer?.MovementContext?.SetTilt(side * FullLean, false);

    /// <summary>The game's own lean, which it ends itself after a moment.</summary>
    public void LeanBriefly(int side) => owner.Tilt?.Set(side < 0 ? BotTiltType.left : BotTiltType.right);

    /// <param name="share">0 crouched, 1 standing.</param>
    public void SetHeight(float share) => owner.Mover.SetPose(share);

    /// <summary>The bot belongs to a group and follows somebody else.</summary>
    public bool HasLeader() => owner.BotFollower is { HaveBoss: true };

    /// <summary>Makes this bot the leader of others in the way the game does it for its own groups.</summary>
    /// <returns>How many follow it now.</returns>
    public int Lead(IReadOnlyList<BotHandle> members)
    {
        if (owner.Boss is not { } boss || HasLeader())
        {
            return 0;
        }

        // The game itself offers the members of the same group to the new leader here.
        boss.SetBoss(members.Count);
        foreach (BotHandle member in members)
        {
            if (!member.HasLeader())
            {
                boss.OfferSelf(member.AsMember());
            }
        }

        return members.Count(member => member.LeaderBody() == Body.Id);
    }

    private IBotOwner AsMember() => owner.Cast<IBotOwner>();

    /// <returns>The raid number of the body it follows, or null.</returns>
    public int? LeaderBody() => owner.BotFollower is { HaveBoss: true } follower ? follower.BossToFollow?.Player()?.Id : null;

    /// <param name="body">The raid number of a body.</param>
    public bool HasBody(int body) => Body.Id == body;

    /// <summary>The game stops bots that are far from every player.</summary>
    public bool IsAsleep() => owner.StandBy is { StandByType: BotStandByType.paused };

    /// <summary>Moves the bot at once, the way the game brings followers back to their boss.</summary>
    public void PutAt(Vector3 place)
    {
        owner.Mover.Stop();
        if (!owner.Mover.Teleport(place, true))
        {
            owner.GetPlayer.Teleport(place + (Vector3.up * 0.1f), true);
        }
    }

    /// <summary>
    /// The target is no longer in the raid. The game does not check that: a bot that shoots from cover then fails in every
    /// update of its brain and stays where it is.
    /// </summary>
    public bool HasLostTarget()
    {
        if (owner.Memory?.GoalEnemy?.Person is not { } person)
        {
            return false;
        }

        // Not by GetAlivePlayerByRaidID: Id need not be the RaidId. In a raid without Fika (2026-12-28) bots forgot the living player that way.
        int id = person.Id;
        var living = Singleton<GameWorld>.Instance.AllAlivePlayersList;
        for (int i = 0; i < living.Count; i++)
        {
            if (living[i].Id == id)
            {
                return false;
            }
        }

        return true;
    }

    public bool IsAfter(BotHandle other) => owner.Memory?.GoalEnemy?.Person is { } person && person.Id == other.Body.Id;

    public void ForgetTarget()
    {
        if (owner.Memory?.GoalEnemy?.Person is { } person)
        {
            Forget(person);
        }
    }

    /// <summary>The bot and its whole group forget somebody, with the function the game uses when a group makes peace.</summary>
    private void Forget(IPlayer person)
    {
        if (owner.BotsGroup?.BotGroupHostility is { } group)
        {
            group.Enemies?.Remove(person);
            group.Warns?.Remove(person);
            group.Neutrals?.Remove(person);
            group.Allies?.Remove(person);
            group.RemoveEnemyAction(person);
        }

        owner.Memory?.DeleteInfoAboutEnemy(person);
    }

    /// <summary>Makes sure that this person is nobody's enemy here.</summary>
    /// <returns>True when the bot or its group had to forget them.</returns>
    public bool Ignore(Player you)
    {
        IPlayer person = you.Cast<IPlayer>();
        bool known = owner.BotsGroup?.IsEnemy(person) ?? false;
        if (!known && !(owner.EnemiesController?.EnemyInfos?.ContainsKey(person) ?? false))
        {
            return false;
        }

        if (owner.BotsGroup?.BotGroupHostility?.InnerHostilityData is { } reasons)
        {
            reasons.EnemiesByPairLogic?.Remove(you.Id);
            reasons.EnemiesByHit?.Remove(you.Id);
            reasons.NeutralsByFollow?.Add(you.Id);
        }

        Forget(person);
        return true;
    }

    /// <summary>Takes the bot out of the raid without a body, as when a bot leaves the map.</summary>
    /// <param name="all">Everybody in the raid. The game tells nobody that a bot left, so the others would hunt it for ever.</param>
    public void Leave(IEnumerable<BotHandle> all)
    {
        IPlayer self = owner.GetPlayer.Cast<IPlayer>();
        foreach (BotHandle other in all)
        {
            if (other != this && other.IsAlive() && !other.IsWith(this))
            {
                other.Forget(self);
            }
        }

        if (Asleep)
        {
            WakeUp();
        }

        // Somebody may be watching through this bot. The game destroys the body with everything on it.
        if (Camera.main is { } camera && camera != null && camera.transform.IsChildOf(owner.transform))
        {
            camera.transform.SetParent(null, true);
        }

        owner.LeaveData.RemoveFromMap();
    }

    public bool IsCalmFor(float seconds) =>
        !HasEnemy() && !(owner.Memory?.IsUnderFire ?? false) && SinceHit() >= seconds && !Contact.IsOpen && !IsHealing() && !IsReloading();

    /// <summary>The game's own pause stops senses, medicine and movement. Without its body the bot also needs no animation.</summary>
    public void FallAsleep()
    {
        owner.Mover.Stop();
        owner.StandBy.CanDoStandBy = false;
        owner.StandBy.StandByType = BotStandByType.paused;
        foreach (Animator animator in owner.gameObject.GetComponentsInChildren<Animator>(true))
        {
            animator.keepAnimatorStateOnDisable = true;
        }

        Asleep = true;
        owner.gameObject.SetActive(false);

        // The game still calls these two. An error there would come back every frame, so it must show up here, where it ends the feature.
        owner.GetPlayer.UpdateTick();
        owner.GetPlayer.FixedUpdateTick();
    }

    /// <summary>Only the game's own pause; the body stays.</summary>
    public void PauseThinking(bool pause)
    {
        if (pause)
        {
            owner.Mover.Stop();
            owner.StandBy.CanDoStandBy = false;
        }

        owner.StandBy.StandByType = pause ? BotStandByType.paused : BotStandByType.active;
    }

    /// <summary>All components of this kind in the bot's body and gear.</summary>
    public IEnumerable<T> PartsOf<T>() where T : Component => owner.gameObject.GetComponentsInChildren<T>(true);

    public void WakeUp()
    {
        Asleep = false;
        owner.gameObject.SetActive(true);
        owner.StandBy.StandByType = BotStandByType.active;
    }

    /// <summary>What the bot's enemy is busy with. The caller decides whether the bot could notice it.</summary>
    public (bool Reloading, bool Healing, float Health) ReadEnemyTrouble()
    {
        if (owner.Memory?.GoalEnemy?.Person?.TryCast<Player>() is not { } enemy || enemy.HandsController is not { } hands)
        {
            return (false, false, 1);
        }

        return (hands.TryCast<Player.FirearmController>()?.IsInReloadOperation() ?? false,
            hands.TryCast<Player.MedsController>() is not null,
            enemy.HealthController?.GetBodyPartHealth(EBodyPart.Common, false).Normalized ?? 1);
    }

    /// <summary>Less than half a magazine is left.</summary>
    public bool IsLowOnAmmo() => owner.WeaponManager?.Reload is { MaxBulletCount: > 0 } reload && reload.BulletCount * 2 < reload.MaxBulletCount;

    /// <summary>Tells the bot where this player is, as if it had just seen them.</summary>
    /// <returns>False when the bot does not count the player as an enemy.</returns>
    public bool Notice(Player player)
    {
        IPlayer person = player.Cast<IPlayer>();
        if (owner.BotsGroup is not { } group || !group.IsEnemy(person))
        {
            return false;
        }

        group.ReportAboutEnemy(person, EEnemyPartVisibleType.Visible, owner);
        return true;
    }

    public bool IsEnemyOf(Player player) => owner.BotsGroup?.IsEnemy(player.Cast<IPlayer>()) ?? false;

    public bool IsMoving() => owner.Mover?.IsMoving ?? false;

    public float HearingValue() => owner.Settings?.Current?.CurrentHearingSense ?? 0;

    /// <summary>The bot and its group have heard something there. The game then decides whether they listen, hide or go and look.</summary>
    public void Suspect(Vector3 place, float power) => owner.BotsGroup?.AddPointToSearch(place, power, owner, true, true);

    /// <summary>Somebody shoots at the bot. The game then lets it take cover, as after a near miss of its own reckoning.</summary>
    public void TakeFire(Player shooter) => owner.Memory?.SetUnderFire(shooter.Cast<IPlayer>());

    public bool CountsAsEnemy(BotHandle other) => owner.BotsGroup?.IsEnemy(other.Body.Cast<IPlayer>()) ?? false;

    /// <summary>What this bot's group thinks of another bot, and which of the game's rules decided it.</summary>
    public string AttitudeTo(BotHandle other)
    {
        try
        {
            return ReadAttitude(other);
        }
        catch (Exception error)
        {
            return "unreadable: " + error.Message.Split('\n')[0];
        }
    }

    private string ReadAttitude(BotHandle other)
    {
        if (owner.BotsGroup?.BotGroupHostility is not { } hostility)
        {
            return "no group";
        }

        IPlayer person = other.Body.Cast<IPlayer>();
        return Look(hostility.Enemies, "enemy") ?? Look(hostility.Warns, "warned") ?? Look(hostility.Neutrals, "neutral") ?? Look(hostility.Allies, "ally") ?? "not judged";

        string? Look(Il2CppSystem.Collections.Generic.Dictionary<IPlayer, BotGroupEnemyInfo>? list, string name) =>
            list is null || !list.ContainsKey(person) ? null : $"{name}, {list[person].LastHostilityRule ?? "no rule"}";
    }

    /// <summary>This bot's group attacks that player or bot on sight. Uses the list with which the game keeps single enemies.</summary>
    public void MakeEnemy(int player) => owner.BotsGroup.BotGroupHostility.InnerHostilityData.EnemiesByPairLogic.Add(player);

    public IntPtr GroupPointer => owner.BotsGroup?.Pointer ?? IntPtr.Zero;

    /// <summary>Bots of one group share what they know.</summary>
    public bool IsWith(BotHandle other) => owner.BotsGroup is { } group && group.Pointer == other.GroupPointer;

    public int GroupSize() => owner.BotsGroup?.MembersCount ?? 1;

    public bool HasSniperRifle() => owner.WeaponManager?.CurrentWeapon?.WeapClass is "sniperRifle" or "marksmanRifle";

    /// <summary>What the bot heard and has not looked into yet. <c>Danger</c> means gunfire, at any distance and at anybody.</summary>
    public (float Distance, bool Danger)? ReadNoise() => owner.Memory?.GoalTarget is not { } target ? null
        : target._goalTarget is { } place ? (Vector3.Distance(place.BasePoint, owner.Position), place.IsDanger)
        : null;

    /// <summary>The bot and its group treat the noise as looked into, as the game does when somebody was there.</summary>
    /// <returns>False when there was none.</returns>
    public bool ForgetNoise()
    {
        if (owner.Memory?.GoalTarget is not { } target || !target.HaveMainTarget())
        {
            return false;
        }

        if (target._goalTarget is { } place)
        {
            owner.BotsGroup?.PointChecked(place);
        }

        target.Clear();
        return true;
    }

    /// <summary>Tells the game's own looting to work here next.</summary>
    public void LootAround(AILootPointsCluster cluster)
    {
        // The game never chooses a place in a part of the map that it does not connect with the bot's own.
        if (!cluster.Looted && owner.StartCorePoint is { } start && start.ConnectionGroupId == cluster.ConnectionGroup)
        {
            owner.PatrollingData?._lootData?.SetTargetLootCluster(cluster);
        }
    }

    public int Level() => owner.Profile?.Info?.Level ?? 1;

    /// <summary>The game decides whether the group has just talked enough.</summary>
    public void Speak(EPhraseTrigger what) => owner.BotTalk?.TrySay(what, true);

    /// <summary>Items in a container, those inside of others included.</summary>
    public static int CountItems(EFT.InventoryLogic.Item? root)
    {
        if (root is null)
        {
            return 0;
        }

        var items = new Il2CppSystem.Collections.Generic.List<Item>();
        root.GetAllItemsNonAlloc(items, false, false);
        return items.Count;
    }

    /// <summary>Lets the game's own code take what this bot can use from a container.</summary>
    public Il2CppSystem.Threading.Tasks.Task<bool> TakeFrom(EFT.InventoryLogic.Item root, Il2CppSystem.Threading.CancellationToken token) =>
        owner.Looting.LootItemsAsync(root, EBotLootSource.LootPointContainer, token);

    public bool SeesEnemy() => owner.Memory?.GoalEnemy is { } enemy && Sees(enemy);

    /// <summary>
    /// The game also calls an enemy visible that the bot only senses, for example because its group sees it. Measured: up to 40 % of
    /// the time, also for bots that never saw the enemy at all.
    /// </summary>
    private static bool Sees(EnemyInfo enemy) => enemy.IsVisible && enemy.VisibleType == EEnemyPartVisibleType.Visible;

    /// <summary>A hit from somebody, with everything that follows from it in the game.</summary>
    public void Hit(EBodyPart part, EBodyPartColliderType spot, float damage, Player from)
    {
        var hit = new DamageInfo
        {
            DamageType = EDamageType.Bullet,
            Damage = damage,
            Player = Comfort.Common.Singleton<GameWorld>.Instance.GetAlivePlayerBridgeByRaidID(from.RaidId),
            Weapon = from.HandsController?.Item,
            Direction = (Position() - from.Position).normalized,
            HitPoint = Position() + Vector3.up,
        };
        owner.GetPlayer.ApplyDamageInfo(hit, part, spot, 0);
    }

    public void GrazedBy(BotHandle other) => Hit(EBodyPart.RightArm, EBodyPartColliderType.RightUpperArm, 3, other.Body);

    public void KilledBy(BotHandle killer) => Hit(EBodyPart.Head, EBodyPartColliderType.HeadCommon, 1000, killer.Body);

    /// <summary>Leaves this share of health in arms, legs and body, and a bleeding. The head stays whole, so nobody dies of it.</summary>
    public void Wound(float share)
    {
        ActiveHealthController health = owner.GetPlayer.ActiveHealthController;
        foreach (EBodyPart part in new[] { EBodyPart.LeftArm, EBodyPart.RightArm, EBodyPart.LeftLeg, EBodyPart.RightLeg, EBodyPart.Stomach, EBodyPart.Chest })
        {
            float now = health.GetBodyPartHealth(part, false).Current;
            health.ApplyDamage(part, now * (1 - share), new DamageInfo { DamageType = EDamageType.Undefined });
        }

        health.DoBleed(false, EBodyPart.LeftArm);
    }

    private Player Body => owner.GetPlayer;

    public int PlayerId() => owner.GetPlayer.Id;

    /// <summary>Every body the game's bots know about.</summary>
    public Il2CppSystem.Collections.Generic.List<DeadBody>? Bodies() => owner.BotsGroup?.DeadBodiesController?.Bodies;

    /// <summary>Nobody else works on this body, and this bot on no other one.</summary>
    public bool CanSearch(DeadBody body) =>
        body.IsOnNavMesh && body.IsFreeFor(owner) && owner.DeadBodyWork is { } work && (work._activeBody is null || work._activeBody.Pointer == body.Pointer);

    /// <summary>Stands for the body that the bot works on; 0 without one.</summary>
    public long BodyAtWork() => owner.DeadBodyWork?._activeBody?.Pointer ?? 0;

    /// <summary>The game's own end of a search. The body is done with for this bot's group.</summary>
    public void LeaveBody()
    {
        owner.DeadBodyWork.LeaveBody();
        StandUp();
    }

    /// <summary>Gives the body to the game's own search, as if the game had chosen it.</summary>
    public void BeginSearch(DeadBody body)
    {
        BotDeadBodyWork work = owner.DeadBodyWork;
        body.SetUnderWork(owner);
        work._activeBody = body;
        work._isStay = false;
        work._lookInProgress = false;
        work._nextCheckClose = 0;
        work._nextPosibleGo = 0;
        work.ShallUse = true;
    }

    /// <returns>False when the game is finished with the body.</returns>
    public bool ContinueSearch()
    {
        BotDeadBodyWork work = owner.DeadBodyWork;
        if (work._activeBody is null || work.ShallLeave)
        {
            return false;
        }

        work.ManualUpdate();
        return true;
    }

    /// <param name="finished">False leaves the body for a later visit, by this bot or another one.</param>
    public void EndSearch(bool finished)
    {
        BotDeadBodyWork work = owner.DeadBodyWork;
        if (finished)
        {
            work.LeaveBody();
        }
        else
        {
            // The game's own cancel lets a running item move end cleanly.
            work.CancelLootingProcessIfNeeded();
            if (work._activeBody is { } body && body._observer == owner.Id)
            {
                body._observer = 0;
            }

            work._activeBody = null;
            work._isStay = false;
            work._lookInProgress = false;
            work.ShallUse = false;
        }

        StandUp();
    }

    /// <summary>Reads the whole inventory, so call it rarely.</summary>
    public Belongings ReadBelongings()
    {
        var items = new Il2CppSystem.Collections.Generic.List<Item>();
        owner.GetPlayer.Inventory.GetPlayerItemsNonAlloc(items, EPlayerItems.Equipment);
        double value = 0;
        for (int i = 0; i < items.Count; i++)
        {
            value += BotLootingData.GetLootPrice(items[i]);
        }

        return new Belongings(items.Count, (float)value, owner.WeaponManager?.CurrentWeapon?.Id);
    }

    internal readonly record struct Belongings(int Items, float Value, string? Weapon);

    /// <summary>A magazine is left and the hands are free for it.</summary>
    public bool CanReload() => owner.WeaponManager is { IsWeaponReady: true, Reload: { Reloading: false } reload } && reload.CanReload(false);

    /// <summary>The bot needs surgery, which has to wait for the end of the fight. Known since the last <see cref="NextTreatment"/>.</summary>
    public bool SurgeryWaits { get; private set; }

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

    /// <summary>When the bot last had an enemy or was shot at, in raid time.</summary>
    public float LastEnemyAt { get; set; } = float.MinValue;

    /// <summary>Until then nobody sends the bot anywhere, because it is about to treat its wounds. In raid time.</summary>
    public float CareUntil { get; set; }

    /// <summary>Until then it does not set out on an errand, because it killed a PMC and wants its gear. In raid time.</summary>
    public float LootsUntil { get; set; }

    private readonly HandsWatch _hands = new();

    /// <summary>Surgery may begin; see <see cref="HandsWatch"/>.</summary>
    private bool _handsFree = true;
    private float _handsSeenAt;
    private float? _aidSince;
    private float? _surgerySince;

    /// <summary>First aid waits until then, because it would hang so soon after surgery.</summary>
    private float _aidFrom;

    /// <summary>Outrider itself ends first aid now.</summary>
    private bool _endsFirstAid;
    private bool _fightIsClose;

    /// <summary>In raid time: when the bot or its group last saw an enemy or was shot at, and how far away the enemy was.</summary>
    private float _fightAt = float.MinValue;
    private float _fightDistance;

    /// <summary>In raid time: when the bot itself last saw an enemy or was hit.</summary>
    private float _dangerAt = float.MinValue;

    /// <summary>In raid time: the last shot within <see cref="WoundRules.ShotsWithin"/>, by anybody.</summary>
    public float ShotsNearAt { get; set; } = float.MinValue;

    /// <summary>Surgeries that Outrider broke off because a fight came.</summary>
    public int BrokenSurgeries { get; private set; }

    /// <summary>Seconds since the bot itself saw an enemy or was hit.</summary>
    public float SinceDanger(float now) => now - _dangerAt;

    /// <summary>The bot or its group was in a fight a moment ago.</summary>
    public bool IsFighting(float now) => now - _fightAt < FightLasts;

    private void WatchFight(float now)
    {
        if (owner.Memory is not { } memory)
        {
            return;
        }

        EnemyInfo? enemy = memory.GoalEnemy;
        if ((enemy is not null && Sees(enemy)) || memory.IsUnderFire || SinceHit() < 1)
        {
            _fightAt = _dangerAt = now;
            _fightDistance = enemy?.Distance ?? 0;
        }
        else if (enemy is { HaveSeen: true } && now - (Time.time - enemy.TimeLastSeenReal) is var seen && seen > _fightAt)
        {
            _fightAt = seen;
            _fightDistance = enemy.Distance;
        }
    }

    /// <summary>About ten times a second. Keeps the game from operating too early, by lengthening its own pause before surgery.</summary>
    /// <returns>Whether a surgery that the bot needs has to wait for its hands, or for the end of the fight.</returns>
    public (bool Hands, bool Fight) WatchHands(float now)
    {
        if (owner.Medecine is not { SurgicalKit: { } surgery } medicine)
        {
            return default;
        }

        _handsSeenAt = Time.time;
        _aidSince = medicine.FirstAid.Using ? _aidSince ?? Time.time : null;
        PauseAfterSurgery(medicine, surgery.Using);
        _handsFree = _hands.See(medicine.Using || medicine.FirstAid.Using || surgery.Using, IsWeaponReady(), now);
        WatchFight(now);
        _fightIsClose = WoundRules.IsTooCloseForSurgery(now - _fightAt, _fightDistance, now - ShotsNearAt, TargetDistance(), owner.Memory is { IsUnderFire: true });
        if (surgery.Using)
        {
            if (!surgery._lastIsCanceled && _surgerySince is { } began
                && WoundRules.ShouldStopSurgery(now - _dangerAt < 0.3f && _fightDistance < SurgeryDanger, Time.time - began))
            {
                BrokenSurgeries++;
                surgery.CancelCurrent();
            }

            return default;
        }

        if (_handsFree && !_fightIsClose)
        {
            return default;
        }

        surgery._nextPosibleUseTime = Math.Max(surgery._nextPosibleUseTime, Time.time + SurgeryWait);
        return surgery.Damaged ? (!_handsFree, _fightIsClose) : default;
    }

    /// <summary>Set already during the surgery, because the game may begin first aid in the same frame in which it ends.</summary>
    private void PauseAfterSurgery(BotMedecine medicine, bool operating)
    {
        if (!operating)
        {
            _surgerySince = null;
            return;
        }

        _surgerySince ??= Time.time;
        _aidFrom = Time.time + HealRules.PauseAfterSurgery(Time.time - _surgerySince.Value);
        medicine.FirstAid._nextPosibleUseTime = Math.Max(medicine.FirstAid._nextPosibleUseTime, _aidFrom);
        if (medicine.Stimulators is { } injector)
        {
            injector._nextPosibleUseTime = Math.Max(injector._nextPosibleUseTime, _aidFrom);
        }
    }

    /// <summary>Whether this is the bot's own first aid, and what the game's timer would break.</summary>
    /// <returns>Null when the first aid belongs to another bot, or when it may end.</returns>
    public string? ShieldsTreatment(BotFirstAid ending)
    {
        if (_endsFirstAid || owner.Medecine is not { FirstAid: { } aid } medicine || aid.Pointer != ending.Pointer
            || !HealRules.IsForgottenTimer(aid.Using ? Time.time - (_aidSince ?? Time.time) : null))
        {
            return null;
        }

        return medicine.SurgicalKit.Using ? "surgery" : aid.Using ? "first aid" : "nothing";
    }

    /// <summary>Takes an injector if the bot has one, with the game's own animation.</summary>
    /// <returns>True when it began.</returns>
    public bool TryInjector()
    {
        if (owner.Medecine is not { Stimulators: { _stimulator: not null, Using: false } injector } || IsHealing() || IsReloading() || IsThrowing()
            || !IsWeaponReady() || !_handsFree || !injector.CanUseNow())
        {
            return false;
        }

        injector.TryApply(false, null, null);
        return injector.Using;
    }

    public bool HasInjector() => owner.Medecine?.Stimulators?._stimulator is not null;

    /// <summary>What the game gives several bosses at the start of a fight: the pain is gone, so hurt legs can run.</summary>
    public void TakePainkiller() => owner.GetPlayer?.ActiveHealthController?.DoPainKiller();

    public bool HasDestroyedPart() => ReadParts().Any(part => part.Destroyed);

    /// <summary>Gives the bot what a whole treatment should have done, and takes it out of its kit.</summary>
    /// <returns>What was missing, for the report; null when nothing was.</returns>
    public string? GiveTreatment(Treatment before)
    {
        if (owner.GetPlayer?.ActiveHealthController is not { IsAlive: true } health)
        {
            return null;
        }

        EBodyPart part = before.Part;
        if (before.Kind == "surgery")
        {
            if (part == EBodyPart.Common || !health.IsBodyPartDestroyed(part) || !health.RestoreBodyPart(part, CreditRules.LeftBySurgery))
            {
                return null;
            }

            Pay(before.Item, 1);
            return $"surgery on {part}";
        }

        bool bled = before.Bleeding && owner.Medecine.FirstAid.IsBleeding;
        if (bled)
        {
            for (EBodyPart each = EBodyPart.Head; each < EBodyPart.Common; each++)
            {
                health.RemoveBleedingEffects(each);
            }
        }

        if (part == EBodyPart.Common || health.IsBodyPartDestroyed(part))
        {
            part = (EBodyPart)ReadParts().Where(one => !one.Destroyed).OrderBy(one => one.Health).Select(one => one.Part).FirstOrDefault((int)EBodyPart.Chest);
        }

        var state = health.GetBodyPartHealth(part, false);
        float points = CreditRules.Health(state.Maximum - state.Current, before.Item?.MedKitComponent?.HpResource ?? 0);
        if (points > 0)
        {
            health.ChangeHealth(part, points, new DamageInfo { DamageType = EDamageType.Medicine });
            Pay(before.Item, points);
        }

        return points > 0 || bled ? FormattableString.Invariant($"first aid on {part}: {points:F0} health{(bled ? ", bleeding" : "")}") : null;
    }

    private static void Pay(Meds? item, float points)
    {
        if (item?.MedKitComponent is { } kit)
        {
            kit.HpResource = Math.Max(Math.Min(kit.HpResource, CreditRules.LeastInKit), kit.HpResource - points);
        }
    }

    public PartHealth[] ReadParts()
    {
        var parts = new PartHealth[(int)EBodyPart.Common];
        for (int i = 0; i < parts.Length; i++)
        {
            parts[i] = new PartHealth(i, PartHealth((EBodyPart)i), owner.HealthController?.IsBodyPartDestroyed((EBodyPart)i) ?? false);
        }

        return parts;
    }

    /// <summary>
    /// What to treat next. The game itself chooses only for a bleeding; see <see cref="PartRules"/> for what it does wrong otherwise.
    /// </summary>
    /// <param name="below">Parts with less health than this are treated.</param>
    /// <param name="given">Parts where a treatment did nothing.</param>
    public (HealStep Step, EBodyPart Part) NextTreatment(float below, IReadOnlySet<EBodyPart>? given = null)
    {
        if (owner.Medecine is not { } medicine || owner.HealthController is not { } health)
        {
            return (HealStep.Done, EBodyPart.Common);
        }

        // The game itself looks for new wounds only every 20 s.
        medicine.FirstAid.FindDamagedPart();
        medicine.SurgicalKit.FindDamagedPart();
        PartHealth[] parts = ReadParts();
        Meds? kit = medicine.FirstAid.CurUsingMeds;
        bool bleeds = medicine.FirstAid.IsBleeding && kit is not null && given?.Contains(EBodyPart.Common) != true;
        int? wound = bleeds ? (int)EBodyPart.Common : kit is null ? null : PartRules.ForFirstAid(parts, below, part => CanTreat(kit, part));
        Meds? tools = medicine.SurgicalKit.CurUsingMeds;
        int? broken = tools is null ? null : PartRules.ForSurgery(parts, part => CanTreat(tools, part));
        HealStep step = HealRules.Next(wound is not null, medicine.FirstAid.CanUseByTime(), broken is not null);
        SurgeryWaits = broken is not null && _fightIsClose;
        if (step == HealStep.Surgery && Time.time - _handsSeenAt < 2)
        {
            // In a fight nothing is left to do for now, so that nobody hides just to wait for it.
            step = _fightIsClose ? HealStep.Done : _handsFree ? step : HealStep.Wait;
        }

        return (step, (EBodyPart)((step == HealStep.Surgery ? broken : wound) ?? (int)EBodyPart.Common));

        bool CanTreat(Meds item, int part) => given?.Contains((EBodyPart)part) != true && health.CanApplyItem(item, (EBodyPart)part);
    }

    /// <summary>For reports: the health of each part, "no" where the first aid at hand is refused.</summary>
    public string CareFlags()
    {
        Meds? kit = owner.Medecine?.FirstAid?.CurUsingMeds;
        IEnumerable<string> parts = ReadParts().Where(part => part.Health < PartRules.Healed).Select(part =>
            $"{(EBodyPart)part.Part} {part.Health:P0}{(part.Destroyed ? " destroyed" : "")}{(kit is not null && owner.HealthController.CanApplyItem(kit, (EBodyPart)part.Part) ? "" : " no")}");
        return $"first aid left {(kit is null ? "none" : $"{kit.MedKitComponent?.HpResource ?? 0:F0}")}; {string.Join(", ", parts)}";
    }

    /// <summary>The game looks for wounds again every 20 s, but until then its bot goes on instead of waiting for a treatment.</summary>
    public void DropHealWish()
    {
        if (owner.Medecine is { FirstAid: { } aid, SurgicalKit: { } surgery } && !IsHealing())
        {
            aid.Damaged = false;
            surgery.Damaged = false;
        }
    }

    /// <summary>For reports: why the game wants to heal and does not begin.</summary>
    public string StallFlags() => FormattableString.Invariant($"wound {owner.Medecine.FirstAid.Damaged}, may begin {owner.Medecine.FirstAid.ShallStartUse()}; {CareFlags()}; surgery: {SurgeryFlags()}; waits for the end of a fight {_fightIsClose}, for the hands {!_handsFree}");

    /// <summary>Ends the game's pause between two treatments early, but not before the hands are free.</summary>
    public void ShortenPause()
    {
        if (owner.Medecine?.FirstAid is { Using: false } medicine && !IsHealing() && IsWeaponReady() && Time.time >= _aidFrom && Time.time - medicine.LastEndTime >= LeastPause)
        {
            medicine._nextPosibleUseTime = Math.Min(medicine._nextPosibleUseTime, Time.time);
        }
    }

    /// <param name="part">From <see cref="NextTreatment"/>; Common leaves the choice to the game, which knows what bleeds.</param>
    /// <returns>True when the bot started. The game can refuse without an error.</returns>
    public bool TryTreat(HealStep step, EBodyPart part)
    {
        BotMedecine medicine = owner.Medecine;
        if (step == HealStep.FirstAid && part == EBodyPart.Common && medicine.FirstAid.ShallStartUse())
        {
            medicine.FirstAid.TryApplyToCurrentPart(null, null);
            return medicine.FirstAid.Using;
        }

        // The same conditions as the game's own, without its choice of the part.
        if (step == HealStep.FirstAid && part != EBodyPart.Common && medicine.FirstAid.CanUseByTime() && !medicine.FirstAid.Using
            && owner.WeaponManager?.Grenades?.ThrowindNow != true && ChoosePart(medicine.FirstAid, part))
        {
            medicine.FirstAid.TryApplyToCurrentPart(null, null);
            return medicine.FirstAid.Using;
        }

        if (step == HealStep.Surgery && medicine.SurgicalKit.ShallStartUse() && ChoosePart(medicine.SurgicalKit, part))
        {
            medicine.SurgicalKit.ApplyToCurrentPart(null);
            return medicine.SurgicalKit.Using;
        }

        return false;
    }

    /// <returns>False when the game did not take over the choice.</returns>
    private static bool ChoosePart(BotAbstractMedsToPart kit, EBodyPart part)
    {
        kit._bodyPartToHeal = new Il2CppSystem.Nullable<EBodyPart>(part);
        return kit._bodyPartToHeal is { HasValue: true } chosen && chosen.Value == part;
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

    /// <summary>First aid that nobody has stopped yet. Surgery does not count.</summary>
    public bool IsFirstAidUsed() => owner.Medecine?.FirstAid is { Using: true, _lastIsCanceled: false };

    /// <summary>The bot sees its enemy, or somebody shoots at it.</summary>
    public bool IsInSightOfEnemy() => owner.Memory is { GoalEnemy: { } enemy } memory && (memory.IsUnderFire || Sees(enemy));

    /// <summary>A wound that the bot has first aid for, as the game knows it.</summary>
    public bool HasWound() => owner.Medecine?.FirstAid is { Damaged: true };

    /// <summary>Not during a treatment: it also chooses the body part.</summary>
    public void FindWounds() => owner.Medecine?.FirstAid?.FindDamagedPart();

    public WoundState ReadWounds() => new(
        Health(),
        Math.Min(PartHealth(EBodyPart.Head), PartHealth(EBodyPart.Chest)),
        owner.Medecine?.FirstAid?._isBleedingHeavy ?? false);

    private float PartHealth(EBodyPart part) => owner.HealthController?.GetBodyPartHealth(part, false).Normalized ?? 1;

    /// <summary>Lengthens the pause before the next first aid, never shortens it.</summary>
    /// <returns>The end of the pause now, and the one that the game had set; null when that one is later anyway.</returns>
    public (float Ours, float Game)? ForbidFirstAid(float seconds)
    {
        BotFirstAid medicine = owner.Medecine.FirstAid;
        float before = medicine._nextPosibleUseTime;
        float until = Time.time + seconds;
        if (before >= until)
        {
            return null;
        }

        medicine._nextPosibleUseTime = until;
        _gamePause = before == _ownPause ? _gamePause : before;
        _ownPause = until;
        return (until, _gamePause);
    }

    /// <summary>Takes back a pause set by <see cref="ForbidFirstAid"/>, unless the game has set another one since.</summary>
    public void AllowFirstAid((float Ours, float Game) pause)
    {
        if (owner.Medecine?.FirstAid is { } medicine && medicine._nextPosibleUseTime == pause.Ours)
        {
            medicine._nextPosibleUseTime = pause.Game;
        }
    }

    /// <summary>The game asked to stop the treatment, but still counts it as running.</summary>
    public bool IsCancelledTreatmentRunning() => owner.Medecine is { } medicine
        && ((medicine.FirstAid.Using && medicine.FirstAid._lastIsCanceled) || (medicine.SurgicalKit.Using && medicine.SurgicalKit._lastIsCanceled));

    /// <summary>A cancelled first aid is over, but the game forgot to tell the bot, which goes on as if it were healing.</summary>
    /// <returns>True when that was so. It is put right then.</returns>
    public bool ClearForgottenHealing()
    {
        if (owner.Medecine is not { Using: true } medicine || medicine.FirstAid.Using || medicine.SurgicalKit.Using
            || !medicine.FirstAid._lastIsCanceled || !IsWeaponReady())
        {
            return false;
        }

        medicine._Using_k__BackingField = false;
        return true;
    }

    /// <summary>First aid counts as running, whatever the hands do.</summary>
    public bool IsFirstAidRunning() => owner.Medecine is { } medicine && !medicine.SurgicalKit.Using && (medicine.Using || medicine.FirstAid.Using);

    /// <summary>Ends first aid like the game does; the weapon comes back.</summary>
    public void EndFirstAid()
    {
        _endsFirstAid = true;
        try
        {
            if (owner.Medecine.Stimulators is { Using: true } injector)
            {
                injector._using = false;
                injector._callback?.Invoke(false);
            }

            owner.Medecine.FirstAid.StopUse();
        }
        finally
        {
            _endsFirstAid = false;
        }
    }

    public string TreatmentFlags()
    {
        BotMedecine medicine = owner.Medecine;
        return $"healing {medicine.Using}, first aid {medicine.FirstAid.Using}/{medicine.FirstAid._lastIsCanceled}, surgery {medicine.SurgicalKit.Using}/{medicine.SurgicalKit._lastIsCanceled}";
    }

    public bool IsWeaponReady() => owner.WeaponManager?.Selector is { IsWeaponReady: true };

    /// <summary>Does for a cancelled treatment what the game does when one ends normally.</summary>
    public void EndCancelledTreatment()
    {
        BotMedecine medicine = owner.Medecine;
        if (medicine.FirstAid.Using && medicine.FirstAid._lastIsCanceled)
        {
            EndFirstAid();
        }

        if (medicine.SurgicalKit.Using && medicine.SurgicalKit._lastIsCanceled)
        {
            EndSurgery();
        }
    }

    public bool IsSurgeryRunning() => owner.Medecine is { SurgicalKit.Using: true };

    /// <summary>The game has a function like this for first aid only.</summary>
    public void EndSurgery()
    {
        BotSurgicalKit surgery = owner.Medecine.SurgicalKit;
        surgery._using = false;
        surgery._callback?.Invoke(false);
        owner.WeaponManager?.Selector?.TakePrevWeapon();
    }

    /// <summary>What the game looks at before it allows surgery.</summary>
    public string SurgeryFlags()
    {
        BotSurgicalKit surgery = owner.Medecine.SurgicalKit;
        return FormattableString.Invariant($"pause {surgery._nextPosibleUseTime - UnityEngine.Time.time:F1} s, grenade {owner.WeaponManager?.Grenades?.ThrowindNow}, running {surgery._using}/{surgery._lastIsCanceled}, damaged {surgery.Damaged}, kit {surgery.CurUsingMeds is not null}, allowed {surgery.ShallStartUse()}");
    }

    /// <summary>Changes when one treatment ends and another begins. Never the default value during a treatment.</summary>
    public (IntPtr Item, float LastEnd, bool Surgery) TreatmentMark()
    {
        BotMedecine medicine = owner.Medecine;
        bool surgery = medicine.SurgicalKit.Using;
        Meds? item = surgery ? medicine.SurgicalKit.CurUsingMeds : medicine.FirstAid.CurUsingMeds;
        return (item?.Pointer ?? 1, surgery ? 0 : medicine.FirstAid.LastEndTime, surgery);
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

    /// <summary>On top of the skill. Replaces what an earlier call set.</summary>
    public void SetSenses(float sight, float hearing)
    {
        if (_senses is not null)
        {
            owner.Settings.Current.Dismiss(_senses);
            _senses = null;
        }

        if (sight != 1 || hearing != 1)
        {
            _senses = new BotSettingsInGameModif { VisibleDistCoef = sight, HearingDistCoef = hearing };
            owner.Settings.Current.Apply(_senses, 0);
        }
    }

    /// <summary>Level, gear and character skills, for the recording.</summary>
    public ProfileRecord? ReadProfile(float now)
    {
        if (owner.GetPlayer?.Profile is not { } profile)
        {
            return null;
        }

        var gear = new List<GearItem>();
        foreach (EquipmentSlot slot in ShownSlots)
        {
            if (profile.Inventory?.Equipment?.GetSlot(slot)?.ContainedItem is { } item)
            {
                string key = item.Name;
                gear.Add(new GearItem(slot.ToString(), LocalizationExtensions.Localized(key, (string)null!) is { Length: > 0 } known ? known : key));
            }
        }

        var skills = new List<GameSkill>();
        var all = profile.Skills?.Skills;
        for (int i = 0; i < (all?.Length ?? 0); i++)
        {
            if (all![i] is { Level: > 0 and var level } skill)
            {
                skills.Add(new GameSkill(skill.Id.ToString(), level));
            }
        }

        return new ProfileRecord(now, Id, profile.Info?.Level ?? 0, profile.Info?.Settings?.BotDifficulty.ToString(), gear, [.. skills.OrderByDescending(skill => skill.Level).Take(MostSkills)]);
    }

    /// <summary>Headset in the ear slot or on the helmet, and the strongest scope on the weapon in use.</summary>
    public SenseGear ReadGear()
    {
        if (owner.GetPlayer?.Inventory?.Equipment is not { } equipment)
        {
            return SenseGear.None;
        }

        bool headset = equipment.GetSlot(EquipmentSlot.Earpiece)?.ContainedItem is not null
            || Parts(equipment.GetSlot(EquipmentSlot.Headwear)?.ContainedItem, 0).Any(part => part.TryCast<Headphones>() is not null);
        Item? weapon = owner.WeaponManager?.CurrentWeapon ?? equipment.GetSlot(EquipmentSlot.FirstPrimaryWeapon)?.ContainedItem;
        float zoom = 1;
        foreach (Item part in Parts(weapon, 0))
        {
            // The game fails here when a sight has no list of magnifications.
            if (part.TryCast<SightMod>()?.Sight is { _template.Zooms: { Length: > 0 } zooms } sight
                && sight.SelectedScope >= 0 && sight.SelectedScope < zooms.Length && zooms[sight.SelectedScope] is not null)
            {
                zoom = Math.Max(zoom, sight.GetMaxOpticZoom());
            }
        }

        return new SenseGear(headset, zoom);

        static IEnumerable<Item> Parts(Item? item, int depth)
        {
            if (depth > 6 || item?.TryCast<CompoundItem>()?.Slots is not { } slots)
            {
                yield break;
            }

            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i]?.ContainedItem is { } part)
                {
                    yield return part;
                    foreach (Item inner in Parts(part, depth + 1))
                    {
                        yield return inner;
                    }
                }
            }
        }
    }

    /// <summary>The game replaced the values, so nothing of ours is in them.</summary>
    public void ForgetSkill()
    {
        _senses = null;
        _skill = null;
        _panic = null;
    }

    internal sealed record Treatment(string Kind, Meds? Item, string ItemName, EBodyPart Part, float Health, float PartHealth, bool Bleeding, float Resource)
    {
        public string PartName => Part.ToString();

        public bool HelpedBy(Treatment after) => after.Health > Health + 0.005f || after.PartHealth > PartHealth + 0.01f
            || (Bleeding && !after.Bleeding) || after.Resource < Resource;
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

    /// <summary>Where the bot or its squad last saw enemies other than its target, the nearest first. For rare decisions only.</summary>
    public void OtherThreats(List<Vec3> found)
    {
        found.Clear();
        if (owner.EnemiesController?.EnemyInfos is not { } enemies)
        {
            return;
        }

        int target = owner.Memory?.GoalEnemy?.Person?.Id ?? -1;
        Vec3 here = ToCore(Position());
        float now = Time.time;
        var living = Comfort.Common.Singleton<GameWorld>.Instance.AllAlivePlayersList;
        for (int i = 0; i < living.Count; i++)
        {
            Player player = living[i];
            if (player.Id != target && enemies.TryGetValue(player.Cast<IPlayer>(), out EnemyInfo enemy) && enemy is { HaveSeen: true })
            {
                Vec3 place = ToCore(enemy.EnemyLastPosition);
                if (ShelterRules.AlsoThreatens(now - enemy.TimeLastSeenReal, here.DistanceTo(place)))
                {
                    found.Add(place);
                }
            }
        }

        found.Sort((left, right) => here.DistanceTo(left).CompareTo(here.DistanceTo(right)));
        if (found.Count > ShelterRules.MostOthers)
        {
            found.RemoveRange(ShelterRules.MostOthers, found.Count - ShelterRules.MostOthers);
        }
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
            enemy is not null && Sees(enemy),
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

    public static Vector3 ToUnity(Vec3 point) => new(point.X, point.Y, point.Z);

    public static Vec3 ToCore(Vector3 value) => new(value.x, value.y, value.z);
}
