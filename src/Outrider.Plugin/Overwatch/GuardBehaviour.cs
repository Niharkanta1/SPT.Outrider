using EFT;
using Outrider.Core;
using UnityEngine;

namespace Outrider.Plugin;

/// <summary>
/// A member of the squad treats itself: the nearest healthy friend goes to cover beside it, watches the side of the enemy and
/// does not run off meanwhile. As soon as it sees the enemy, it fights as usual.
/// </summary>
internal sealed class GuardBehaviour(Navigator navigator, CoverMap covers, IReadOnlyDictionary<int, BotHandle> bots) : ICombatBehaviour
{
    private const float LongestWay = 40;
    private const float CheckInterval = 0.4f;
    private const float RetryAfterNoPlace = 4;
    private const float EyeHeight = 1.5f;
    private const float ChestHeight = 1.2f;
    private const float GlanceTime = 2.5f;
    private const float GlanceAngle = 15;
    private const int PlacesTested = 12;
    private static readonly GuardSettings Settings = new();
    private readonly Dictionary<int, State> _states = [];
    private readonly List<int> _near = [];
    private readonly List<(float Score, int Place)> _ranked = [];

    public int Started { get; private set; }

    /// <summary>The friend finished, or the guard saw the enemy coming.</summary>
    public int Good { get; private set; }

    /// <summary>Times a friend needed a guard and no place near it has a view and a way to it.</summary>
    public int NoPlace { get; private set; }

    public Dictionary<string, int> Ends { get; } = [];

    /// <summary>A bot that hunts, pushes or goes round the side comes back for this.</summary>
    public bool IsNeeded(BotHandle bot, in BotSnapshot snapshot) => Wants(bot, snapshot) is not null;

    public string? Wants(BotHandle bot, in BotSnapshot snapshot)
    {
        if (!_states.TryGetValue(bot.Id, out State? state))
        {
            _states.Add(bot.Id, state = new State());
        }

        if (snapshot.EnemyVisible || snapshot.UnderFire || snapshot.Protected || snapshot.Time < state.NextTry || SearchRules.IsBusy(snapshot.NativeDecision))
        {
            return null;
        }

        state.NextTry = snapshot.Time + CheckInterval;
        if (Threat(bot, snapshot.Time) is not { } threat || FindFriend(bot, snapshot.Position, threat) is not { } friend)
        {
            return null;
        }

        Vector3 place = bot.Position();
        bool sees = snapshot.Position.DistanceTo(BotHandle.ToCore(friend.Position())) <= Settings.PostWithin && HasView(place, threat);
        CustomNavigationPoint? post = sees && bot.InCover() ? null : FindPost(bot, snapshot.Position, BotHandle.ToCore(friend.Position()), threat);
        if (post is not null && !navigator.CanWalk(place, post.Position, LongestWay))
        {
            post = null;
        }

        if (post is null && !sees)
        {
            NoPlace++;
            state.NextTry = snapshot.Time + RetryAfterNoPlace;
            return null;
        }

        state.Friend = friend;
        state.Post = post;
        state.Threat = threat;

        // Asked again in the same evaluation after another behaviour gave way.
        state.NextTry = snapshot.Time;
        return "cover a friend";
    }

    public void Start(BotHandle bot, float now)
    {
        State state = _states[bot.Id];
        Started++;
        state.Active = true;
        state.Began = state.LastTreatment = now;
        state.NextGlance = 0;
        state.Side = -1;
        state.Travels = state.Post is not null;
        bot.StandUp();
        if (state.Post is { } post)
        {
            bot.TakeCoverPoint(post);
            navigator.Go(bot, post.Position, now, run: true);
        }
        else
        {
            bot.StopRunning();
            bot.Halt();
            bot.SetHeight(bot.InCover() ? 1 : 0);
        }

        if (UnityEngine.Random.value * 100 < bot.Squad?.Talk)
        {
            bot.Speak(EPhraseTrigger.Covering);
        }
    }

    public string? Interruption(BotHandle bot, in BotSnapshot snapshot) =>
        snapshot.EnemyVisible ? "saw the target"
        : snapshot.UnderFire || bot.SinceHit() < 0.5f ? "under fire"
        : null;

    public string? Tick(BotHandle bot, float now)
    {
        State state = _states[bot.Id];
        bool lives = state.Friend!.IsAlive();
        if (lives && state.Friend.IsHealing())
        {
            state.LastTreatment = now;
        }

        if (GuardRules.End(now - state.LastTreatment, now - state.Began, lives, Settings) is { } end)
        {
            return end;
        }

        if (state.Travels)
        {
            JourneyResult trip = navigator.Follow(bot, now).Result;
            if (trip == JourneyResult.Pending)
            {
                bot.LookAhead();
                return null;
            }

            if (trip != JourneyResult.Arrived)
            {
                return "no way there";
            }

            state.Travels = false;
            bot.StopRunning();
        }

        if (now >= state.NextGlance)
        {
            state.NextGlance = now + GlanceTime;
            state.Threat = Threat(bot, now) ?? state.Threat;
            state.Side = state.Side == 1 ? -1 : state.Side + 1;
            Vector3 there = BotHandle.ToUnity(state.Threat) - bot.Position();
            bot.LookTo(Quaternion.Euler(0, state.Side * GlanceAngle, 0) * there);
        }

        return null;
    }

    public void Stop(BotHandle bot, string reason, float now)
    {
        State state = _states[bot.Id];
        End(state, reason);
        state.NextTry = now + Settings.Pause;
        bot.StopRunning();
        bot.StandUp();
        bot.LookAtTarget();
    }

    public void Forget(BotHandle bot, string reason, float now)
    {
        if (_states.Remove(bot.Id, out State? state) && state.Active)
        {
            End(state, reason);
        }
    }

    private void End(State state, string reason)
    {
        state.Active = false;
        state.Friend = null;
        state.Post = null;
        Ends[reason] = Ends.GetValueOrDefault(reason) + 1;
        Good += reason is GuardRules.Done or "saw the target" ? 1 : 0;
    }

    /// <summary>Where the bot believes the enemy is, also after the game forgot it.</summary>
    private static Vec3? Threat(BotHandle bot, float now) =>
        bot.ReadKnowledge(now) is { } known ? known.Believed : bot.Contact.IsOpen ? bot.Contact.Place : null;

    /// <summary>The nearest friend who treats itself and that nobody guards yet.</summary>
    private BotHandle? FindFriend(BotHandle bot, Vec3 here, Vec3 threat)
    {
        BotHandle? best = null;
        float nearest = float.MaxValue;
        float toThreat = here.DistanceTo(threat);
        foreach (BotHandle other in bots.Values)
        {
            if (other.Id == bot.Id || other.Group != bot.Group || !other.IsAlive() || !other.IsHealing())
            {
                continue;
            }

            float distance = here.DistanceTo(BotHandle.ToCore(other.Position()));
            if (distance < nearest && GuardRules.Suits(distance, toThreat, bot.Health(), Settings)
                && GuardRules.AreTogether(bot.PlayerId(), bot.LeaderBody(), other.PlayerId(), other.LeaderBody(), bot.IsWith(other))
                && !_states.Values.Any(state => state.Active && state.Friend?.Id == other.Id))
            {
                (best, nearest) = (other, distance);
            }
        }

        return best is null || bot.IsHealing() || bot.IsReloading() ? null : best;
    }

    private CustomNavigationPoint? FindPost(BotHandle bot, Vec3 here, Vec3 friend, Vec3 threat)
    {
        _ranked.Clear();
        covers.Near(friend, Settings.PostWithin, _near);
        foreach (int place in _near)
        {
            if (covers.HasEdge(place) && GuardRules.Score(here, friend, threat, covers.PositionOf(place), Settings) is { } score)
            {
                _ranked.Add((score, place));
            }
        }

        _ranked.Sort((left, right) => left.Score.CompareTo(right.Score));
        foreach ((_, int place) in _ranked.Take(PlacesTested))
        {
            if (covers.For(bot, place) is { } point && HasView(BotHandle.ToUnity(covers.PositionOf(place)), threat))
            {
                return point;
            }
        }

        return null;
    }

    private static bool HasView(Vector3 place, Vec3 threat) =>
        !Walls.Block(place + (Vector3.up * EyeHeight), BotHandle.ToUnity(threat) + (Vector3.up * ChestHeight));

    private sealed class State
    {
        public bool Active;
        public bool Travels;
        public BotHandle? Friend;
        public CustomNavigationPoint? Post;
        public Vec3 Threat;
        public float Began;
        public float LastTreatment;
        public float NextGlance;
        public int Side;
        public float NextTry;
    }
}
