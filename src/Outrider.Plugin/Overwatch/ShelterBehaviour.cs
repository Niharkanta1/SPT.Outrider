using System.Diagnostics;
using Outrider.Core;
using UnityEngine;
using UnityEngine.AI;

namespace Outrider.Plugin;

/// <summary>
/// A bot under fire in the open runs to cover. A badly hurt one breaks contact, then reloads and heals.
/// Places and medicine are the game's own.
/// </summary>
internal sealed class ShelterBehaviour(Navigator navigator, CoverMap covers, FightHelp? help) : ICombatBehaviour
{
    private const float HitMemory = 1.5f;
    private const float RetryAfterNoPlace = 3;
    private const int PlacesTested = 24;
    private const float EyeHeight = 1.5f;
    private const float BodyHalf = 0.35f;

    /// <summary>Places looked at after the first one that hides the bot, in the hope of a better one. Each costs up to eight looks.</summary>
    private const int MoreTested = 4;
    private const float CrouchedHead = 0.95f;
    private const float RunningChest = 1.2f;

    /// <summary>Places this close to one that failed stand at the same wall and would fail too.</summary>
    private const float Spacing = 1.5f;
    private static readonly ShelterSettings Settings = new();
    private readonly Dictionary<int, State> _states = [];
    private readonly List<(float Score, int Place)> _ranked = [];
    private readonly List<int> _near = [];
    private readonly List<Vec3> _failed = [];
    private readonly List<Vec3> _others = [];
    private readonly DeathGround _deaths = new();

    /// <summary>Of the place chosen last, see <see cref="Run.InView"/>.</summary>
    private float _inView;

    public List<Run> Runs { get; } = [];

    /// <summary>Times a bot wanted shelter but no place near it hides it.</summary>
    public int NoPlace { get; private set; }

    /// <summary>Times a bot with hurt legs or no breath kept fighting instead.</summary>
    public int CannotRun { get; private set; }

    /// <summary>Metres that were missing when a bot stopped before its shelter and recovered there.</summary>
    public List<float> StoppedShort { get; } = [];

    /// <summary>Retreats to a near wall by bots that could not run.</summary>
    public int OnFoot { get; private set; }

    /// <summary>Times a badly hurt bot had neither medicine nor a reason to reload, so it fought on.</summary>
    public int NothingToDo { get; private set; }

    /// <summary>Times a bot was on its way to cover where another one had just died.</summary>
    public int Redirected { get; private set; }

    /// <summary>Times a bot under fire left a cover place that hid nothing.</summary>
    public int LeftOpenCover { get; private set; }

    /// <summary>Choices with more than one known enemy, and how often the place hid the bot from all of them.</summary>
    public (int All, int Hidden) Crowded { get; private set; }

    /// <summary>Times the head of a bot was in the open after it had reached its place.</summary>
    public int OpenArrivals { get; private set; }

    /// <summary>Of <see cref="OpenArrivals"/>: getting lower did not help either.</summary>
    public int StillOpen { get; private set; }

    public double SlowestChoiceMs { get; private set; }

    /// <summary>The slowest one is often the first of the raid, which pays for loading the code.</summary>
    public double SecondSlowestChoiceMs { get; private set; }

    public double ChoicesMs { get; private set; }

    /// <summary>Retreats of hurt bots whose enemy was out of sight.</summary>
    public int Mends { get; private set; }

    /// <summary>Retreats to a spot that only breaks the line of sight, because no cover place was near or safe to reach.</summary>
    public int BrokeAway { get; private set; }

    /// <summary>Bots that left the open because their magazine was nearly empty.</summary>
    public int ToReload { get; private set; }

    /// <summary>Reloads begun while the enemy was out of sight.</summary>
    public int ReloadedInLull { get; private set; }

    /// <summary>Times a hiding place farther away was taken, because the way to it is out of the enemy's view.</summary>
    public int SaferWays { get; private set; }

    /// <summary>Times the way to every hiding place led too long through the view of a near enemy.</summary>
    public int DeadlyWays { get; private set; }

    public int KnownPlaces => covers.Count;

    /// <summary>How many places were left after each step, over the whole raid.</summary>
    public PlaceCounts Places { get; } = new();

    public string? Wants(BotHandle bot, in BotSnapshot snapshot)
    {
        if (!_states.TryGetValue(bot.Id, out State? state))
        {
            _states.Add(bot.Id, state = new State());
        }

        bool justHit = bot.SinceHit() < HitMemory;
        bool deadly = snapshot.HasEnemy && DeathGround.IsOnItsWay(snapshot.NativeDecision)
            && bot.ChosenCover() is { } chosen && _deaths.IsNear(chosen, snapshot.Time);
        if (!snapshot.UnderFire && !justHit)
        {
            state.ExposedSince = null;
            if (!snapshot.EnemyVisible && !deadly)
            {
                return WantsToMend(bot, state, snapshot);
            }
        }
        else
        {
            state.ExposedSince ??= snapshot.Time;
        }

        if (snapshot.Time < state.NextTry || bot.ReadKnowledge(snapshot.Time) is not { } known)
        {
            return null;
        }

        // Just above zero, so that the first moment already counts as exposed.
        float exposed = state.ExposedSince is { } since ? snapshot.Time - since + 0.01f : 0;
        float health = bot.Health();
        float distance = snapshot.Position.DistanceTo(known.Believed);
        bool open = false;
        bool covered = bot.InCover();
        if (covered && exposed > ShelterRules.TrustsCover
            && !Walls.Block(BotHandle.ToUnity(known.Believed) + (Vector3.up * EyeHeight), bot.HeadPoint()))
        {
            // The game calls it cover, but shots come in and nothing solid is in the way.
            covered = false;
            open = true;
        }

        var danger = new Danger(bot.Personality.Courage / 100, exposed, justHit, health, covered, snapshot.Moving, snapshot.EnemyVisible, distance, snapshot.NativeDecision);
        ShelterKind kind = ShelterRules.Choose(danger, Settings);
        bool canRun = bot.CanRun();
        bool redirects = kind == ShelterKind.None && deadly && distance >= Settings.TooClose;
        kind = redirects ? ShelterKind.Cover : kind;

        // An empty magazine in front of the enemy is as bad as a wound.
        bool reloads = kind != ShelterKind.Retreat && canRun && snapshot.Time >= state.NextReload
            && ReloadRules.Hides(bot.MagazineShare(), exposed > 0 || snapshot.EnemyVisible, covered, distance, bot.CanReload());
        kind = reloads ? ShelterKind.Retreat : kind;
        if (kind == ShelterKind.Cover && !canRun)
        {
            CannotRun++;
            state.NextTry = snapshot.Time + RetryAfterNoPlace;
            return null;
        }

        if (kind == ShelterKind.None || (kind == ShelterKind.Retreat && !reloads && snapshot.Time < state.NextRetreat))
        {
            return null;
        }

        if (kind == ShelterKind.Retreat && !reloads && !bot.IsLowOnAmmo() && bot.NextTreatment(PartRules.WorthHiding).Step == HealStep.Done)
        {
            // Hiding would change nothing, and turning its back costs the bot its last chance.
            NothingToDo++;
            state.NextRetreat = snapshot.Time + Settings.CoverPause;
            return null;
        }

        long start = Stopwatch.GetTimestamp();
        CustomNavigationPoint? place = FindPlace(bot, kind, snapshot.Position, known.Believed, canRun, snapshot.Time);
        bool breaks = !SetPlace(state, place) && kind == ShelterKind.Retreat && BreakAway(bot, state, snapshot.Position, known.Believed);
        CountChoice(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        if (place is null && !breaks)
        {
            NoPlace += canRun ? 1 : 0;
            CannotRun += canRun ? 0 : 1;
            state.NextTry = snapshot.Time + RetryAfterNoPlace;
            return null;
        }

        Redirected += redirects ? 1 : 0;
        LeftOpenCover += open && kind == ShelterKind.Cover ? 1 : 0;
        BrokeAway += breaks ? 1 : 0;
        ToReload += reloads ? 1 : 0;
        state.Kind = kind;
        state.Reloads = reloads;
        state.Wanted = new Run(bot.Id, bot.BotType, kind, snapshot.Time, health, distance,
            snapshot.Position.DistanceTo(BotHandle.ToCore(state.Spot)), snapshot.NativeDecision ?? "-") { InView = state.InView };
        return kind == ShelterKind.Cover ? "run to cover" : reloads ? "behind cover to reload" : breaks ? "out of sight" : "retreat";
    }

    /// <summary>The enemy is out of sight but not forgotten: a hurt bot changes its position and heals before it goes on.</summary>
    private string? WantsToMend(BotHandle bot, State state, in BotSnapshot snapshot)
    {
        if (snapshot.HasEnemy && snapshot.Time >= state.NextReload && ReloadRules.InLull(bot.MagazineShare(), bot.SinceTrigger(), bot.SinceHit())
            && !bot.IsHealing() && !bot.IsThrowing() && !bot.IsRunning())
        {
            state.NextReload = snapshot.Time + ReloadRules.Pause;
            ReloadedInLull += bot.TryReload(ReloadRules.WhenQuiet) ? 1 : 0;
        }

        if (!snapshot.HasEnemy || snapshot.Time < Math.Max(state.NextLull, Math.Max(state.NextTry, state.NextRetreat)) || bot.IsHealing() || bot.IsThrowing())
        {
            return null;
        }

        state.NextLull = snapshot.Time + LullRules.CheckEvery;
        if (bot.ReadKnowledge(snapshot.Time) is not { } known)
        {
            return null;
        }

        float health = bot.Health();
        float distance = snapshot.Position.DistanceTo(known.Believed);
        if (!LullRules.Suits(known.SinceGroup, bot.SinceHit(), distance, health, bot.IsBleeding(), bot.HasDestroyedPart(), Settings.TooClose)
            || bot.NextTreatment(PartRules.WorthHiding).Step == HealStep.Done)
        {
            return null;
        }

        long start = Stopwatch.GetTimestamp();
        CustomNavigationPoint? place = FindPlace(bot, ShelterKind.Retreat, snapshot.Position, known.Believed, bot.CanRun(), snapshot.Time);
        CountChoice(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        if (place is null)
        {
            NoPlace++;
            state.NextTry = snapshot.Time + RetryAfterNoPlace;
            return null;
        }

        Mends++;
        SetPlace(state, place);
        state.Kind = ShelterKind.Retreat;
        state.Reloads = false;
        state.Wanted = new Run(bot.Id, bot.BotType, ShelterKind.Retreat, snapshot.Time, health, distance,
            snapshot.Position.DistanceTo(BotHandle.ToCore(place.Position)), snapshot.NativeDecision ?? "-") { InView = state.InView };
        return "change position and heal";
    }

    public void Start(BotHandle bot, float now)
    {
        State state = _states[bot.Id];
        state.Run = state.Wanted!;
        Runs.Add(state.Run);
        state.Plan = new ShelterPlan(state.Kind, now, Settings);
        state.Trip = JourneyResult.Pending;
        state.From = bot.Position();
        bot.CancelHealing();
        TakePlace(bot, state);
        OnFoot += bot.CanRun() ? 0 : 1;
        navigator.Go(bot, state.Spot, now, run: true);
    }

    public string? Interruption(BotHandle bot, in BotSnapshot snapshot)
    {
        // On the run the bot sees its enemy and is shot at; that is why it runs.
        // The game forgets an enemy after a while; the bot still has a reason to hide as long as it remembers one itself.
        if (!snapshot.HasEnemy && !bot.Contact.IsOpen)
        {
            return "target gone";
        }

        State state = _states[bot.Id];
        if (state.Exposed is not null || state.Plan!.Exposure(snapshot.Time, snapshot.EnemyVisible, bot.SinceHit()) is not { } reason)
        {
            return null;
        }

        if (bot.ReadKnowledge(snapshot.Time) is not { } known
            || !ShelterRules.MovesOn(state.Kind, state.Run!.Moves, snapshot.Position.DistanceTo(known.Believed), Settings))
        {
            return reason;
        }

        // The next tick looks for a better place.
        state.Exposed = reason;
        return null;
    }

    public string? Tick(BotHandle bot, float now)
    {
        State state = _states[bot.Id];
        if (state.Exposed is { } exposed)
        {
            state.Exposed = null;
            if (!MoveOn(bot, state, now))
            {
                return exposed;
            }
        }

        ShelterPlan plan = state.Plan!;
        if (state.Trip == JourneyResult.Pending)
        {
            state.Trip = navigator.Follow(bot, now).Result;
        }

        bool recovered = state.Recovery?.Tick(bot, now) ?? false;
        Vector3 here = bot.Position();
        float moved = Vector3.Distance(here, state.From);
        float left = Vector3.Distance(here, state.Spot);
        ShelterOrder order = plan.Tick(now, state.Trip, moved, left, recovered);
        if (state.Trip == JourneyResult.Pending && plan.StoppedShort is { } missing)
        {
            state.Trip = JourneyResult.Arrived;
            navigator.Cancel(bot);
            StoppedShort.Add(missing);
        }

        switch (order)
        {
            case ShelterOrder.Run:
                bot.LookAhead();
                return null;
            case ShelterOrder.Recover:
                if (state.Recovery is null)
                {
                    state.Recovery = new Recovery(now, PartRules.WorthHiding, 10, 0, help is null ? null : help.Inject, hides: true);
                    bot.StopRunning();
                    bot.DuckBehind(state.Level);
                }

                bot.LookAtTarget();
                if (!CheckHiding(bot, state, now))
                {
                    MoveOn(bot, state, now);
                }

                return null;
            default:
                return plan.Outcome;
        }
    }

    /// <summary>Looks twice after the arrival whether the bot is really hidden. The first time it only gets lower.</summary>
    /// <returns>False when it should look for another place.</returns>
    private bool CheckHiding(BotHandle bot, State state, float now)
    {
        state.Arrived ??= now;
        if (state.Looks >= ShelterRules.LooksAt.Count || now - state.Arrived < ShelterRules.LooksAt[state.Looks])
        {
            return true;
        }

        state.Looks++;
        if (bot.ReadKnowledge(now) is not { } known || Walls.Block(BotHandle.ToUnity(known.Believed) + (Vector3.up * EyeHeight), bot.HeadPoint()))
        {
            return true;
        }

        if (state.Looks < ShelterRules.LooksAt.Count)
        {
            OpenArrivals++;
            bot.DuckBehind(CoverLevel.Sit);
            return true;
        }

        StillOpen++;
        return !ShelterRules.MovesOn(state.Kind, state.Run!.Moves, BotHandle.ToCore(bot.Position()).DistanceTo(known.Believed), Settings);
    }

    /// <summary>Whoever found the bot is its target now or among the others, so the new place hides it from them too.</summary>
    private bool MoveOn(BotHandle bot, State state, float now)
    {
        if (bot.ReadKnowledge(now) is not { } known)
        {
            return false;
        }

        long start = Stopwatch.GetTimestamp();
        CustomNavigationPoint? place = FindPlace(bot, state.Kind, BotHandle.ToCore(bot.Position()), known.Believed, bot.CanRun(), now, BotHandle.ToCore(state.Spot));
        bool breaks = place is null && state.Kind == ShelterKind.Retreat && BreakAway(bot, state, BotHandle.ToCore(bot.Position()), known.Believed);
        CountChoice(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        if (!SetPlace(state, place) && !breaks)
        {
            return false;
        }

        BrokeAway += breaks ? 1 : 0;

        bool ducked = state.Recovery is not null;
        CopyRecovery(state);
        if (ducked)
        {
            bot.StandUp();
        }

        state.Run!.Moves++;
        state.Arrived = null;
        state.Looks = 0;
        state.Plan = new ShelterPlan(state.Kind, now, Settings);
        state.Trip = JourneyResult.Pending;
        state.From = bot.Position();
        bot.CancelHealing();
        TakePlace(bot, state);
        navigator.Go(bot, state.Spot, now, run: true);
        return true;
    }

    public void Stop(BotHandle bot, string reason, float now)
    {
        State state = _states[bot.Id];
        if (reason != "recovered")
        {
            bot.CancelHealing();
        }

        bool ducked = state.Recovery is not null;
        CopyRecovery(state);
        if (ducked)
        {
            bot.StandUp();
        }

        bot.LookAtTarget();
        state.NextTry = now + Settings.CoverPause;
        state.NextReload = now + ReloadRules.Pause;
        if (state.Kind == ShelterKind.Retreat && !state.Reloads)
        {
            bool useless = reason == "recovered" && state.Run is { Heals: 0, Reloaded: false };
            state.NextRetreat = now + (useless ? Settings.UselessPause : reason == "found by the enemy" ? Settings.FoundPause : Settings.RetreatPause);
        }

        if (state.Run is { } run)
        {
            run.HealthAfter = bot.Health();
        }

        Close(state, reason, now);
    }

    public void Forget(BotHandle bot, string reason, float now)
    {
        if (_states.Remove(bot.Id, out State? state))
        {
            Close(state, reason, now);
        }
    }

    /// <summary>Whoever killed this bot can shoot at the place, so the others near it take other cover for a while.</summary>
    public void Died(Vec3 place, IEnumerable<BotHandle> others, float now)
    {
        _deaths.Add(place, now);
        covers.Near(place, DeathGround.Around, _near);
        foreach (BotHandle other in others)
        {
            if (!other.IsAlive() || BotHandle.ToCore(other.Position()).DistanceTo(place) > DeathGround.Warns)
            {
                continue;
            }

            foreach (int cover in _near)
            {
                covers.Avoid(other, cover, DeathGround.Lasts);
            }
        }
    }

    public void EndAll(float now)
    {
        foreach (State state in _states.Values)
        {
            Close(state, "raid ended", now);
        }
    }

    private static void Close(State state, string reason, float now)
    {
        CopyRecovery(state);
        if (state.Run is { } run)
        {
            run.Ended = reason;
            run.Seconds = now - run.Time;
        }

        state.Run = null;
        state.Plan = null;
        state.Place = null;
        state.Recovery = null;
        state.Exposed = null;
        state.Arrived = null;
        state.Looks = 0;
    }

    private static void CopyRecovery(State state)
    {
        if (state is { Run: { } run, Recovery: { } recovery })
        {
            // A retreat with several places has a recovery at each.
            run.Reloaded |= recovery.Reloaded;
            run.Waited |= recovery.Waited;
            run.Heals += recovery.Heals;
            run.Helped += recovery.Helped;
            run.FailedHeals += recovery.Refused;
            state.Recovery = null;
        }
    }

    private void CountChoice(double milliseconds)
    {
        ChoicesMs += milliseconds;
        SecondSlowestChoiceMs = Math.Max(SecondSlowestChoiceMs, Math.Min(SlowestChoiceMs, milliseconds));
        SlowestChoiceMs = Math.Max(SlowestChoiceMs, milliseconds);
    }

    private CustomNavigationPoint? FindPlace(BotHandle bot, ShelterKind kind, Vec3 position, Vec3 threat, bool canRun, float now, Vec3? avoid = null)
    {
        _ranked.Clear();
        _failed.Clear();
        Places.Choices++;
        var from = new Vector3(threat.X, threat.Y, threat.Z);
        covers.Near(position, kind == ShelterKind.Cover ? Settings.CoverRange : Settings.RetreatRange, _near);
        Places.Listed += _near.Count;
        foreach (int place in _near)
        {
            if (ShelterRules.Score(kind, position, threat, covers.PositionOf(place), Settings, canRun) is { } score)
            {
                _ranked.Add((score, place));
            }
        }

        Places.InRange += _ranked.Count;
        _ranked.Sort((left, right) => left.Score.CompareTo(right.Score));
        bot.OtherThreats(_others);

        // The game lets a bot lie down in the lowest cover. During a retreat Outrider holds it, and then it only crouches.
        bool crouches = kind == ShelterKind.Retreat;
        int tested = 0;
        int afterBest = 0;
        CustomNavigationPoint? narrow = null;
        CustomNavigationPoint? best = null;
        int bestQuality = -1;
        float bestWorth = float.MinValue;
        float inView = 0;
        int hiding = 0;
        foreach ((_, int place) in _ranked)
        {
            if (tested == PlacesTested || afterBest == MoreTested)
            {
                break;
            }

            Vec3 position3 = covers.PositionOf(place);
            if (_deaths.IsNear(position3, now) || (avoid is { } left && left.DistanceTo(position3) < Spacing) || _failed.Exists(other => other.DistanceTo(position3) < Spacing) || covers.For(bot, place) is not { } point)
            {
                continue;
            }

            tested++;
            afterBest += best is null ? 0 : 1;
            Places.Tested++;
            var spot = new Vector3(position3.X, position3.Y, position3.Z);
            if (Hides(point, crouches, spot, from, 0))
            {
                if (Hides(point, crouches, spot, from, BodyHalf) && Hides(point, crouches, spot, from, -BodyHalf))
                {
                    bool apart = ShelterRules.IsClearOf(position3, _others, Settings) && _others.TrueForAll(other => Hides(point, crouches, spot, BotHandle.ToUnity(other), 0));
                    int quality = (apart ? 2 : 0) + (HidesFromSteps(point, crouches, spot, from) ? 1 : 0);
                    float seen = InView(bot.Position(), spot, from);
                    float worth = RouteRules.Worth(quality, seen);
                    hiding++;
                    if (worth > bestWorth)
                    {
                        SaferWays += hiding > 1 && quality <= bestQuality ? 1 : 0;
                        (best, bestQuality, bestWorth, inView) = (point, quality, worth, seen);
                    }

                    if (RouteRules.IsGoodEnough(quality, seen))
                    {
                        break;
                    }

                    // Another place at the same wall may be better, so this one does not count as failed.
                    continue;
                }

                narrow ??= point;
            }

            _failed.Add(position3);
        }

        // The edge of a wall, or a thin tree, is still better than nothing.
        Crowded = _others.Count > 0 && (best ?? narrow) is not null ? (Crowded.All + 1, Crowded.Hidden + (bestQuality >= 2 ? 1 : 0)) : Crowded;
        if (best is null && narrow is not null)
        {
            inView = InView(bot.Position(), narrow.Position, from);
        }

        _inView = inView;
        if ((best ?? narrow) is not null && RouteRules.IsDeadly(inView, position.DistanceTo(threat)))
        {
            DeadlyWays++;
            return null;
        }

        if (best is not null)
        {
            Places.Hiding++;
            return best;
        }

        Places.Hiding += narrow is null ? 0 : 1;
        Places.Narrow += narrow is null ? 0 : 1;
        return narrow;
    }

    /// <summary>Metres of the straight way there on which the enemy sees the bot. The first step is left out: there it stands already.</summary>
    private static float InView(Vector3 start, Vector3 end, Vector3 threat)
    {
        float length = Vector3.Distance(start, end);
        int steps = Math.Clamp((int)(length / RouteRules.Step), 1, RouteRules.MostSteps);
        int seen = 0;
        for (int i = 1; i <= steps; i++)
        {
            Vector3 there = Vector3.Lerp(start, end, i / (steps + 1f));
            seen += Walls.Block(threat + (Vector3.up * EyeHeight), there + (Vector3.up * RunningChest)) ? 0 : 1;
        }

        return length * seen / steps;
    }

    /// <summary>Anything near that hides a crouching bot, with the shortest way through the enemy's view.</summary>
    private bool BreakAway(BotHandle bot, State state, Vec3 position, Vec3 threat)
    {
        Vector3 here = bot.Position();
        Vector3 enemy = BotHandle.ToUnity(threat);
        float best = float.MaxValue;
        foreach (Vec3 place in BreakAwayRules.Places(position, threat, Settings.TooClose))
        {
            if (!NavMesh.SamplePosition(BotHandle.ToUnity(place), out NavMeshHit ground, 1.5f, NavMesh.AllAreas)
                || !Walls.Block(enemy + (Vector3.up * EyeHeight), ground.position + (Vector3.up * CrouchedHead)))
            {
                continue;
            }

            float way = Vector3.Distance(here, ground.position);
            float seen = InView(here, ground.position, enemy);
            float score = BreakAwayRules.Score(way, seen);
            if (score < best && navigator.CanWalk(here, ground.position, way * 1.6f))
            {
                best = score;
                (state.Place, state.Spot, state.Level, state.InView) = (null, ground.position, CoverLevel.Sit, seen);
            }
        }

        return best < float.MaxValue;
    }

    private bool SetPlace(State state, CustomNavigationPoint? place)
    {
        if (place is null)
        {
            return false;
        }

        (state.Place, state.Spot, state.Level, state.InView) = (place, place.Position, place.CoverLevel, _inView);
        return true;
    }

    private static void TakePlace(BotHandle bot, State state)
    {
        if (state.Place is { } place)
        {
            bot.TakeCoverPoint(place);
        }
    }

    /// <summary>The place still hides the bot when the enemy takes a few steps to either side.</summary>
    private static bool HidesFromSteps(CustomNavigationPoint point, bool crouches, Vector3 place, Vector3 threat)
    {
        Vector3 line = place - threat;
        Vector3 step = new Vector3(line.z, 0, -line.x).normalized * ShelterRules.StepAside(line.magnitude);
        return Hides(point, crouches, place, threat + step, 0) && Hides(point, crouches, place, threat - step, 0);
    }

    /// <summary>True when something solid stands between the threat's eyes and a bot as low as its cover allows.</summary>
    /// <param name="aside">Metres to the side of the middle of the body.</param>
    private static bool Hides(CustomNavigationPoint point, bool crouches, Vector3 place, Vector3 threat, float aside)
    {
        float height = point.CoverLevel switch
        {
            CoverLevel.Stay => EyeHeight,
            _ when crouches => CrouchedHead,
            CoverLevel.Sit => 0.8f,
            _ => 0.3f,
        };
        Vector3 line = place - threat;
        Vector3 side = new Vector3(line.z, 0, -line.x).normalized * aside;
        return Walls.Block(threat + (Vector3.up * EyeHeight), place + (Vector3.up * height) + side);
    }

    internal sealed class PlaceCounts
    {
        public int Choices { get; set; }

        public int Listed { get; set; }

        public int InRange { get; set; }

        public int Tested { get; set; }

        public int Hiding { get; set; }

        /// <summary>Of <see cref="Hiding"/>: cover thinner than the bot.</summary>
        public int Narrow { get; set; }
    }

    /// <summary>One run to shelter, for the raid summary.</summary>
    internal sealed class Run(int bot, string botType, ShelterKind kind, float time, float health, float threat, float distance, string before)
    {
        public int Bot { get; } = bot;

        public string BotType { get; } = botType;

        public ShelterKind Kind { get; } = kind;

        public float Time { get; } = time;

        public float Health { get; } = health;

        public float Threat { get; } = threat;

        public float Distance { get; } = distance;

        /// <summary>What the bot did when Outrider took over.</summary>
        public string Before { get; } = before;

        public float? HealthAfter { get; set; }

        public bool Reloaded { get; set; }

        /// <summary>Stayed hidden until surgery was possible.</summary>
        public bool Waited { get; set; }

        /// <summary>Metres of the way that the enemy could see when the bot chose it.</summary>
        public float InView { get; init; }

        public int Heals { get; set; }

        /// <summary>Treatments that raised the health or stopped a bleeding. A cancelled one looks finished too.</summary>
        public int Helped { get; set; }

        /// <summary>Times the game did not start a treatment.</summary>
        public int FailedHeals { get; set; }

        /// <summary>Times the bot was found and went on to another place.</summary>
        public int Moves { get; set; }

        public float Seconds { get; set; }

        public string? Ended { get; set; }
    }

    private sealed class State
    {
        public ShelterKind Kind;
        public CustomNavigationPoint? Place;
        public ShelterPlan? Plan;
        public Run? Wanted;
        public Run? Run;
        public JourneyResult Trip;
        public Vector3 From;
        public float? ExposedSince;
        public float NextTry;
        public float NextRetreat;
        public float NextLull;
        public float NextReload;

        /// <summary>The bot is only here to reload.</summary>
        public bool Reloads;

        /// <summary>Where to go. <see cref="Place"/> is null for a spot that the game does not list as cover.</summary>
        public Vector3 Spot;
        public CoverLevel Level;
        public float InView;
        public Recovery? Recovery;

        /// <summary>Why the present place is worth nothing any more.</summary>
        public string? Exposed;
        public float? Arrived;
        public int Looks;
    }
}
