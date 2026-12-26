using System.Diagnostics;
using Outrider.Core;
using UnityEngine;

namespace Outrider.Plugin;

/// <summary>
/// A bot under fire in the open runs to cover. A badly hurt one breaks contact, then reloads and heals.
/// Places and medicine are the game's own.
/// </summary>
internal sealed class ShelterBehaviour(Navigator navigator) : ICombatBehaviour
{
    private const float HitMemory = 1.5f;
    private const float RetryAfterNoPlace = 3;
    private const int PlacesTested = 24;
    private const float EyeHeight = 1.5f;
    private const float RetreatCentre = 15;
    private const float RetreatRadius = 25;

    /// <summary>Places this close to one that failed stand at the same wall and would fail too.</summary>
    private const float Spacing = 1.5f;
    private const float ReloadBelow = 0.7f;
    private const float HealRetry = 0.5f;
    private const int MostHeals = 10;
    private const int MostFailedHeals = 10;
    private static readonly ShelterSettings Settings = new();
    private readonly Dictionary<int, State> _states = [];
    private readonly List<(float Score, Vector3 Position, CustomNavigationPoint Point)> _ranked = [];
    private readonly List<Vector3> _failed = [];

    private static int Walls => LayersMaskController.HighPolyWithTerrainMask.value;

    public List<Run> Runs { get; } = [];

    /// <summary>Times a bot wanted shelter but no place near it hides it.</summary>
    public int NoPlace { get; private set; }

    /// <summary>Times a bot with hurt legs or no breath kept fighting instead.</summary>
    public int CannotRun { get; private set; }

    public double SlowestChoiceMs { get; private set; }

    /// <summary>Of <see cref="SlowestChoiceMs"/>: the game's own list of places.</summary>
    public double SlowestListMs { get; private set; }

    /// <summary>How many places were left after each step, over the whole raid.</summary>
    public PlaceCounts Places { get; } = new();

    public string? Wants(BotHandle bot, in BotSnapshot snapshot)
    {
        if (!_states.TryGetValue(bot.Id, out State? state))
        {
            _states.Add(bot.Id, state = new State());
        }

        bool justHit = bot.SinceHit() < HitMemory;
        if (!snapshot.UnderFire && !justHit)
        {
            state.ExposedSince = null;
            if (!snapshot.EnemyVisible)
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
        var danger = new Danger(bot.Personality.Courage / 100, exposed, justHit, health, bot.InCover(), snapshot.Moving, snapshot.EnemyVisible, distance, snapshot.NativeDecision);
        ShelterKind kind = ShelterRules.Choose(danger, Settings);
        if (kind != ShelterKind.None && !bot.CanRun())
        {
            CannotRun++;
            state.NextTry = snapshot.Time + RetryAfterNoPlace;
            return null;
        }

        if (kind == ShelterKind.None || (kind == ShelterKind.Retreat && snapshot.Time < state.NextRetreat))
        {
            return null;
        }

        long start = Stopwatch.GetTimestamp();
        CustomNavigationPoint? place = FindPlace(bot, kind, snapshot.Position, known.Believed);
        SlowestChoiceMs = Math.Max(SlowestChoiceMs, Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        if (place is null)
        {
            NoPlace++;
            state.NextTry = snapshot.Time + RetryAfterNoPlace;
            return null;
        }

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
        navigator.Go(bot, state.Place!.Position, now, run: true);
    }

    public string? Interruption(BotHandle bot, in BotSnapshot snapshot)
    {
        // On the run the bot sees its enemy and is shot at; that is why it runs.
        if (!snapshot.HasEnemy)
        {
            return "target gone";
        }

        return _states[bot.Id].Plan!.Arrived
            ? snapshot.EnemyVisible ? "found by the enemy" : bot.SinceHit() < 0.5f ? "hit in shelter" : null
            : null;
    }

    public string? Tick(BotHandle bot, float now)
    {
        State state = _states[bot.Id];
        ShelterPlan plan = state.Plan!;
        if (state.Trip == JourneyResult.Pending)
        {
            state.Trip = navigator.Follow(bot, now).Result;
        }

        bool recovered = plan.Arrived && Recover(state, bot, now);
        Vector3 here = bot.Position();
        float moved = Vector3.Distance(here, state.From);
        float left = Vector3.Distance(here, state.Place!.Position);
        switch (plan.Tick(now, state.Trip, moved, left, recovered))
        {
            case ShelterOrder.Run:
                bot.LookAhead();
                return null;
            case ShelterOrder.Recover:
                if (!state.Settled)
                {
                    state.Settled = true;
                    bot.StopRunning();
                    bot.DuckBehind(state.Place!.CoverLevel);
                    bot.LookAtTarget();
                }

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

        if (state.Settled)
        {
            bot.StandUp();
        }

        state.NextTry = now + Settings.CoverPause;
        if (state.Kind == ShelterKind.Retreat)
        {
            bool useless = reason == "recovered" && state.Run is { Heals: 0, Reloaded: false };
            state.NextRetreat = now + (useless ? Settings.UselessPause : Settings.RetreatPause);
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

    public void EndAll(float now)
    {
        foreach (State state in _states.Values)
        {
            Close(state, "raid ended", now);
        }
    }

    private static void Close(State state, string reason, float now)
    {
        if (state.Run is { } run)
        {
            run.Ended = reason;
            run.Seconds = now - run.Time;
        }

        state.Run = null;
        state.Plan = null;
        state.Place = null;
        state.Settled = false;
        state.Healing = false;
        state.Reloaded = false;
        state.FailedHeals = 0;
        state.NextHeal = 0;
    }

    /// <summary>First the weapon, which takes seconds, then the wounds.</summary>
    /// <returns>True when nothing is left to do.</returns>
    private static bool Recover(State state, BotHandle bot, float now)
    {
        if (bot.IsReloading() || bot.IsHealing())
        {
            return false;
        }

        if (!state.Reloaded)
        {
            state.Reloaded = true;
            if (bot.TryReload(ReloadBelow))
            {
                state.Run!.Reloaded = true;
                return false;
            }
        }

        if (state.Healing)
        {
            state.Healing = false;
            state.Run!.Heals++;
            state.Run.Helped += state.Before!.HelpedBy(bot.ReadTreatment(state.Before)) ? 1 : 0;
        }

        if (now < state.NextHeal)
        {
            return false;
        }

        // The game refuses for a moment after a sprint, so one failure means nothing.
        state.NextHeal = now + HealRetry;
        HealStep step = bot.NextTreatment();
        if (state.Run!.Heals == MostHeals || step == HealStep.Done || state.FailedHeals == MostFailedHeals)
        {
            return true;
        }

        if (step == HealStep.Wait)
        {
            return false;
        }

        state.Healing = bot.TryTreat(step);
        if (state.Healing)
        {
            state.FailedHeals = 0;
            state.Before = bot.ReadTreatment();
        }
        else
        {
            state.FailedHeals++;
            state.Run.FailedHeals++;
        }

        return false;
    }

    private CustomNavigationPoint? FindPlace(BotHandle bot, ShelterKind kind, Vec3 position, Vec3 threat)
    {
        _ranked.Clear();
        _failed.Clear();
        Places.Choices++;
        var from = new Vector3(threat.X, threat.Y, threat.Z);
        Vector3 here = bot.Position();
        Vector3 away = here - from;
        away.y = 0;
        long start = Stopwatch.GetTimestamp();
        var points = kind == ShelterKind.Cover
            ? bot.CoverPoints(here, Settings.CoverRange)
            : bot.CoverPoints(here + (away.normalized * RetreatCentre), RetreatRadius);
        SlowestListMs = Math.Max(SlowestListMs, Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        int count = points?.Count ?? 0;
        Places.Listed += count;
        for (int i = 0; i < count; i++)
        {
            CustomNavigationPoint point = points![i];
            Vector3 place = point.Position;
            if (ShelterRules.Score(kind, position, threat, BotHandle.ToCore(place), Settings) is { } score)
            {
                _ranked.Add((score, place, point));
            }
        }

        Places.InRange += _ranked.Count;
        _ranked.Sort((left, right) => left.Score.CompareTo(right.Score));
        int tested = 0;
        foreach ((_, Vector3 place, CustomNavigationPoint point) in _ranked)
        {
            if (tested == PlacesTested)
            {
                break;
            }

            if (_failed.Exists(other => (other - place).sqrMagnitude < Spacing * Spacing) || !bot.CanUse(point))
            {
                continue;
            }

            tested++;
            Places.Tested++;
            if (Hides(point, place, from))
            {
                Places.Hiding++;
                return point;
            }

            _failed.Add(place);
        }

        return null;
    }

    /// <summary>True when something solid stands between the threat's eyes and a bot as low as its cover allows.</summary>
    private static bool Hides(CustomNavigationPoint point, Vector3 place, Vector3 threat)
    {
        float height = point.CoverLevel switch
        {
            CoverLevel.Stay => EyeHeight,
            CoverLevel.Sit => 0.8f,
            _ => 0.3f,
        };
        return Physics.Linecast(threat + (Vector3.up * EyeHeight), place + (Vector3.up * height), Walls);
    }

    internal sealed class PlaceCounts
    {
        public int Choices { get; set; }

        public int Listed { get; set; }

        public int InRange { get; set; }

        public int Tested { get; set; }

        public int Hiding { get; set; }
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
        public float NextHeal;
        public int FailedHeals;
        public float? ExposedSince;
        public float NextTry;
        public float NextRetreat;
        public bool Settled;
        public bool Reloaded;
        public bool Healing;
        public BotHandle.Treatment? Before;
    }
}
