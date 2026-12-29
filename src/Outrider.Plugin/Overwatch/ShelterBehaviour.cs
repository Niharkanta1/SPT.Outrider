using System.Diagnostics;
using Outrider.Core;
using UnityEngine;

namespace Outrider.Plugin;

/// <summary>
/// A bot under fire in the open runs to cover. A badly hurt one breaks contact, then reloads and heals.
/// Places and medicine are the game's own.
/// </summary>
internal sealed class ShelterBehaviour(Navigator navigator, CoverMap covers) : ICombatBehaviour
{
    private const float HitMemory = 1.5f;
    private const float RetryAfterNoPlace = 3;
    private const int PlacesTested = 24;
    private const float EyeHeight = 1.5f;
    private const float BodyHalf = 0.35f;

    /// <summary>Places this close to one that failed stand at the same wall and would fail too.</summary>
    private const float Spacing = 1.5f;
    private static readonly ShelterSettings Settings = new();
    private readonly Dictionary<int, State> _states = [];
    private readonly List<(float Score, int Place)> _ranked = [];
    private readonly List<int> _near = [];
    private readonly List<Vec3> _failed = [];
    private readonly DeathGround _deaths = new();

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

    public double SlowestChoiceMs { get; private set; }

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
                return null;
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
        if (kind == ShelterKind.Cover && !canRun)
        {
            CannotRun++;
            state.NextTry = snapshot.Time + RetryAfterNoPlace;
            return null;
        }

        if (kind == ShelterKind.None || (kind == ShelterKind.Retreat && snapshot.Time < state.NextRetreat))
        {
            return null;
        }

        if (kind == ShelterKind.Retreat && !bot.IsLowOnAmmo() && bot.NextTreatment(PartRules.WorthHiding).Step == HealStep.Done)
        {
            // Hiding would change nothing, and turning its back costs the bot its last chance.
            NothingToDo++;
            state.NextRetreat = snapshot.Time + Settings.CoverPause;
            return null;
        }

        long start = Stopwatch.GetTimestamp();
        CustomNavigationPoint? place = FindPlace(bot, kind, snapshot.Position, known.Believed, canRun, snapshot.Time);
        SlowestChoiceMs = Math.Max(SlowestChoiceMs, Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        if (place is null)
        {
            NoPlace += canRun ? 1 : 0;
            CannotRun += canRun ? 0 : 1;
            state.NextTry = snapshot.Time + RetryAfterNoPlace;
            return null;
        }

        Redirected += redirects ? 1 : 0;
        LeftOpenCover += open && kind == ShelterKind.Cover ? 1 : 0;
        state.Kind = kind;
        state.Place = place;
        state.Wanted = new Run(bot.Id, bot.BotType, kind, snapshot.Time, health, distance,
            snapshot.Position.DistanceTo(BotHandle.ToCore(place.Position)), snapshot.NativeDecision ?? "-");
        return kind == ShelterKind.Cover ? "run to cover" : "retreat";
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
        bot.TakeCoverPoint(state.Place!);
        OnFoot += bot.CanRun() ? 0 : 1;
        navigator.Go(bot, state.Place!.Position, now, run: true);
    }

    public string? Interruption(BotHandle bot, in BotSnapshot snapshot)
    {
        // On the run the bot sees its enemy and is shot at; that is why it runs.
        // The game forgets an enemy after a while; the bot still has a reason to hide as long as it remembers one itself.
        if (!snapshot.HasEnemy && !bot.Contact.IsOpen)
        {
            return "target gone";
        }

        return _states[bot.Id].Plan!.Exposure(snapshot.Time, snapshot.EnemyVisible, bot.SinceHit());
    }

    public string? Tick(BotHandle bot, float now)
    {
        State state = _states[bot.Id];
        ShelterPlan plan = state.Plan!;
        if (state.Trip == JourneyResult.Pending)
        {
            state.Trip = navigator.Follow(bot, now).Result;
        }

        bool recovered = state.Recovery?.Tick(bot, now) ?? false;
        Vector3 here = bot.Position();
        float moved = Vector3.Distance(here, state.From);
        float left = Vector3.Distance(here, state.Place!.Position);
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
                    state.Recovery = new Recovery(now, PartRules.WorthHiding, 10, 0);
                    bot.StopRunning();
                    bot.DuckBehind(state.Place!.CoverLevel);
                }

                bot.LookAtTarget();

                return null;
            default:
                return plan.Outcome;
        }
    }

    public void Stop(BotHandle bot, string reason, float now)
    {
        State state = _states[bot.Id];
        if (reason != "recovered")
        {
            bot.CancelHealing();
        }

        CopyRecovery(state);
        if (state.Recovery is not null)
        {
            bot.StandUp();
        }

        bot.LookAtTarget();
        state.NextTry = now + Settings.CoverPause;
        if (state.Kind == ShelterKind.Retreat)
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
    }

    private static void CopyRecovery(State state)
    {
        if (state is { Run: { } run, Recovery: { } recovery })
        {
            run.Reloaded = recovery.Reloaded;
            run.Heals = recovery.Heals;
            run.Helped = recovery.Helped;
            run.FailedHeals = recovery.Refused;
        }
    }

    private CustomNavigationPoint? FindPlace(BotHandle bot, ShelterKind kind, Vec3 position, Vec3 threat, bool canRun, float now)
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
        int tested = 0;
        CustomNavigationPoint? narrow = null;
        foreach ((_, int place) in _ranked)
        {
            if (tested == PlacesTested)
            {
                break;
            }

            Vec3 position3 = covers.PositionOf(place);
            if (_deaths.IsNear(position3, now) || _failed.Exists(other => other.DistanceTo(position3) < Spacing) || covers.For(bot, place) is not { } point)
            {
                continue;
            }

            tested++;
            Places.Tested++;
            var spot = new Vector3(position3.X, position3.Y, position3.Z);
            if (Hides(point, spot, from, 0))
            {
                if (Hides(point, spot, from, BodyHalf) && Hides(point, spot, from, -BodyHalf))
                {
                    Places.Hiding++;
                    return point;
                }

                narrow ??= point;
            }

            _failed.Add(position3);
        }

        // A thin tree is still better than nothing.
        Places.Hiding += narrow is null ? 0 : 1;
        Places.Narrow += narrow is null ? 0 : 1;
        return narrow;
    }

    /// <summary>True when something solid stands between the threat's eyes and a bot as low as its cover allows.</summary>
    /// <param name="aside">Metres to the side of the middle of the body.</param>
    private static bool Hides(CustomNavigationPoint point, Vector3 place, Vector3 threat, float aside)
    {
        float height = point.CoverLevel switch
        {
            CoverLevel.Stay => EyeHeight,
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

        public int Heals { get; set; }

        /// <summary>Treatments that raised the health or stopped a bleeding. A cancelled one looks finished too.</summary>
        public int Helped { get; set; }

        /// <summary>Times the game did not start a treatment.</summary>
        public int FailedHeals { get; set; }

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
        public Recovery? Recovery;
    }
}
