using Outrider.Core;
using Outrider.Core.Recording;
using UnityEngine;
using UnityEngine.AI;

namespace Outrider.Plugin;

/// <summary>
/// The enemy is out of sight round a corner. The bot holds the angle or walks round with its gun on the place where the enemy should be,
/// and shoots just before it could see it. When it sees the enemy it shoots at once, then the game's own combat goes on.
/// Uses only what the bot knows or heard.
/// </summary>
internal sealed class AngleBehaviour(Navigator navigator, FirstShot shots, IReadOnlyDictionary<int, BotHandle> bots) : ICombatBehaviour
{
    private const float CheckInterval = 0.3f;
    private const float HeadHeight = 1.5f;
    private const float NextStep = 0.8f;
    private const float AimedWithin = 7;
    private const float SampleRadius = 2;
    private const float Moved = 3;
    private const float NewWayAfter = 1;
    private const float FriendWithin = 0.7f;
    private const int MostSamples = 40;
    private const float LeanFor = 0.6f;
    private const float LeanCheck = 0.1f;
    private const float LeanReach = 0.45f;
    private readonly Dictionary<int, State> _states = [];
    private readonly NavMeshPath _path = new();

    public int Started { get; private set; }

    public int Held { get; private set; }

    /// <summary>Times left to the game, because there was neither a way nor a place to aim at.</summary>
    public int NoWay { get; private set; }

    /// <summary>Times a bot leaned round the corner while it walked.</summary>
    public int Leaned { get; private set; }

    /// <summary>Bursts at a place where the bot saw nobody yet.</summary>
    public int Bursts { get; private set; }

    public Dictionary<string, int> Ends { get; } = [];

    /// <summary>Another behaviour has the bot, but this one suits better now.</summary>
    public bool IsNeeded(BotHandle bot, in BotSnapshot snapshot) =>
        snapshot.HasEnemy && !snapshot.EnemyVisible && !snapshot.UnderFire
        && Wants(bot, snapshot) is not null;

    public string? Wants(BotHandle bot, in BotSnapshot snapshot)
    {
        if (snapshot.EnemyVisible || snapshot.UnderFire)
        {
            return null;
        }

        if (!_states.TryGetValue(bot.Id, out State? state))
        {
            _states.Add(bot.Id, state = new State());
        }

        if (snapshot.Time < state.NextTry || snapshot.Time < state.PausedUntil)
        {
            return null;
        }

        state.NextTry = snapshot.Time + CheckInterval;
        if (Read(bot, snapshot) is not { } known)
        {
            return null;
        }

        state.Enemy = known.Enemy;
        state.Place = known.Believed;
        state.NewsAt = snapshot.Time - known.SinceGroup;
        Vector3 place = OnGround(BotHandle.ToUnity(known.Believed));
        state.CanWalk = navigator.CanWalk(bot.Position(), place, AngleRules.LongestWay);
        state.Corner = FindCorner(bot, place);
        if (!state.CanWalk && state.Corner is null)
        {
            NoWay++;
            state.PausedUntil = snapshot.Time + AngleRules.PauseWithoutWay;
            return null;
        }

        // Asked again in the same evaluation after another behaviour gave way.
        state.NextTry = snapshot.Time;
        return "work the corner";
    }

    public void Start(BotHandle bot, float now)
    {
        State state = _states[bot.Id];
        Started++;
        state.Active = true;
        state.Began = now;
        state.Bursts = 0;
        state.BurstUntil = 0;
        state.NextBurst = 0;
        state.HoldsUntil = null;
        state.Side = 0;
        state.NextLean = 0;
        state.Before = bot.Position();
        bot.StopRunning();
        bot.StandUp();
        bool hears = bot.Heard is { } heard && now - heard.Time <= PursuitRules.HearsNow;
        if (state.Corner is not null && (!state.CanWalk || AngleRules.Holds(hears, bot.Personality.Aggression, UnityEngine.Random.value)))
        {
            Held++;
            state.HoldsUntil = now + AngleRules.HoldsFor;
            bot.Halt();
            return;
        }

        SetOff(bot, state, now);
    }

    public string? Interruption(BotHandle bot, in BotSnapshot snapshot) =>
        shots.Take(bot, true, snapshot.Time) ? null
        : snapshot.EnemyVisible ? "saw the target"
        : bot.SinceHit() < 0.3f ? "hit"
        : !snapshot.HasEnemy ? "target gone"
        : bot.TargetId() != _states[bot.Id].Enemy ? "another target"
        : null;

    public string? Tick(BotHandle bot, float now)
    {
        State state = _states[bot.Id];
        if (shots.Take(bot, true, now))
        {
            // The lean stays, because upright again would hide the enemy or show the whole body.
            return shots.Tick(bot, now) ? null : "saw the target";
        }

        if (now - state.Began >= AngleRules.Longest)
        {
            return "took too long";
        }

        if (bot.IsReloading())
        {
            return "reload";
        }

        Learn(bot, state, now);
        Vector3 position = bot.Position();
        Vector3 eyes = bot.HeadPoint();
        Vector3 step = position - state.Before;
        state.Before = position;
        step.y = 0;
        Vector3 aim;
        bool opens;
        float? toCorner = null;
        if (state.HoldsUntil is { } until)
        {
            if (now >= until)
            {
                if (!state.CanWalk)
                {
                    return "nobody came";
                }

                state.HoldsUntil = null;
                SetOff(bot, state, now);
                return null;
            }

            Vector3 corner = state.Corner!.Value;
            aim = corner + (Vector3.up * HeadHeight);
            opens = true;
            toCorner = BotHandle.ToCore(corner).DistanceTo(state.Place);
        }
        else
        {
            JourneyResult trip = navigator.Follow(bot, now).Result;
            if (trip != JourneyResult.Pending)
            {
                return trip == JourneyResult.Arrived ? "nobody there" : "no way there";
            }

            aim = BotHandle.ToUnity(state.Place) + (Vector3.up * HeadHeight);
            bool blocked = Walls.Block(eyes, aim);
            Lean(bot, state, step, eyes, aim, blocked, now);
            opens = !blocked || (step.sqrMagnitude > 0.0004f && !Walls.Block(eyes + (step.normalized * NextStep), aim));
        }

        bot.LookAt(aim);
        Shoot(bot, state, eyes, aim, opens, toCorner, now);
        return null;
    }

    public void Stop(BotHandle bot, string reason, float now)
    {
        State state = _states[bot.Id];
        shots.Stop(bot);
        if (state.BurstUntil > 0 && reason != "saw the target")
        {
            bot.ReleaseTrigger();
        }

        if (state.Side != 0)
        {
            // Upright again would show the whole body. The game ends its own lean after a moment.
            bot.Lean(0);
            if (reason == "saw the target")
            {
                bot.LeanBriefly(state.Side);
            }

            state.Side = 0;
        }

        Close(state, reason);
        state.PausedUntil = now + (reason is "saw the target" or "hit" or "another target" ? 1 : AngleRules.Pause);
        bot.LookAtTarget();
    }

    public void Forget(BotHandle bot, string reason, float now)
    {
        shots.Forget(bot);
        if (_states.Remove(bot.Id, out State? state))
        {
            Close(state, reason);
        }
    }

    private static KnowledgeRecord? Read(BotHandle bot, in BotSnapshot snapshot)
    {
        if (!AngleRules.Masters(bot.Group, bot.Rank) || bot.ReadGuess(snapshot.Time) is not { } raw)
        {
            return null;
        }

        KnowledgeRecord known = PursuitRules.Merge(raw, bot.Heard, snapshot.Time);
        return AngleRules.Suits(known, snapshot.Position, snapshot.NativeDecision) && !bot.IsHealing() && !bot.IsReloading() && bot.IsWeaponReady() ? known : null;
    }

    private static void Learn(BotHandle bot, State state, float now)
    {
        if (now < state.NextLearn || bot.ReadGuess(now) is not { } raw)
        {
            return;
        }

        state.NextLearn = now + CheckInterval;
        KnowledgeRecord known = PursuitRules.Merge(raw, bot.Heard, now);
        state.NewsAt = now - known.SinceGroup;
        bool heardNow = bot.Heard is { } steps && now - steps.Time <= PursuitRules.HearsNow && known.Believed == steps.Place;
        state.Place = heardNow ? AngleRules.Predict(known.Believed, bot.Heard!.Value.Walk) : known.Believed;
    }

    /// <summary>Leans while a wall is in the way, and a moment longer, so that it does not swing back in the opening.</summary>
    private void Lean(BotHandle bot, State state, Vector3 step, Vector3 eyes, Vector3 aim, bool blocked, float now)
    {
        if (now < state.NextLean || !blocked)
        {
            return;
        }

        state.NextLean = now + LeanCheck;
        Vector3 line = aim - eyes;
        Vector3 aside = new Vector3(line.z, 0, -line.x).normalized * LeanReach;
        int side = AngleRules.Lean(BotHandle.ToCore(step), BotHandle.ToCore(line), blocked, !Walls.Block(eyes - aside, aim), !Walls.Block(eyes + aside, aim));
        if (side == state.Side)
        {
            return;
        }

        Leaned += state.Side == 0 ? 1 : 0;
        state.Side = side;
        state.NextLean = now + LeanFor;
        bot.Lean(side);
    }

    private void SetOff(BotHandle bot, State state, float now)
    {
        navigator.Go(bot, OnGround(BotHandle.ToUnity(state.Place)), now);
        state.Goal = state.Place;
        state.NextWay = now + NewWayAfter;
    }

    private static Vector3 OnGround(Vector3 place) =>
        NavMesh.SamplePosition(place, out NavMeshHit ground, SampleRadius, NavMesh.AllAreas) ? ground.position : place;

    private void Shoot(BotHandle bot, State state, Vector3 eyes, Vector3 aim, bool opens, float? toCorner, float now)
    {
        if (state.HoldsUntil is null && now >= state.NextWay && state.Goal.DistanceTo(state.Place) > Moved)
        {
            SetOff(bot, state, now);
        }

        if (now >= state.BurstUntil)
        {
            if (state.BurstUntil > 0)
            {
                state.BurstUntil = 0;
                state.NextBurst = now + AngleRules.BurstPause;
                bot.ReleaseTrigger();
            }

            if (now < state.NextBurst || !AngleRules.FiresAhead(opens, now - state.NewsAt, toCorner, state.Bursts)
                || Vector3.Angle(bot.LookDirection(), aim - eyes) > AimedWithin || bot.MagazineShare() < AngleRules.LeastMagazine || IsFriendBetween(bots, bot, eyes, aim))
            {
                return;
            }

            state.BurstUntil = now + AngleRules.BurstTime;
            state.Bursts++;
            Bursts++;
        }

        if (IsFriendBetween(bots, bot, eyes, aim))
        {
            bot.ReleaseTrigger();
            return;
        }

        bot.PullTrigger();
    }

    /// <summary>The first place on the enemy's way to the bot that the bot can see. A way that ends early still shows where the enemy may appear.</summary>
    private Vector3? FindCorner(BotHandle bot, Vector3 enemy)
    {
        if (!NavMesh.CalculatePath(enemy, bot.Position(), NavMesh.AllAreas, _path) || _path.status == NavMeshPathStatus.PathInvalid)
        {
            return null;
        }

        Vector3 eyes = bot.HeadPoint();
        var corners = _path.corners;
        int samples = 0;
        for (int i = 1; i < corners.Length; i++)
        {
            Vector3 from = corners[i - 1];
            float length = Vector3.Distance(from, corners[i]);
            for (float along = 0; along < length; along++)
            {
                if (++samples > MostSamples)
                {
                    return null;
                }

                Vector3 point = Vector3.Lerp(from, corners[i], along / length);
                if (!Walls.Block(eyes, point + (Vector3.up * HeadHeight)))
                {
                    // Where the bot stands itself is no corner.
                    return Vector3.Distance(point, bot.Position()) > FriendWithin * 3 ? new Vector3?(point) : null;
                }
            }
        }

        return null;
    }

    internal static bool IsFriendBetween(IReadOnlyDictionary<int, BotHandle> bots, BotHandle bot, Vector3 eyes, Vector3 aim)
    {
        Vector3 line = aim - eyes;
        float length = line.magnitude;
        line /= Math.Max(length, 0.01f);
        foreach (BotHandle other in bots.Values)
        {
            if (other == bot || !other.IsAlive() || !(bot.IsWith(other) || other.BotType == bot.BotType))
            {
                continue;
            }

            Vector3 to = other.Position() + (Vector3.up * 1.2f) - eyes;
            float along = Vector3.Dot(to, line);
            if (along > 0 && along < length + 5 && (to - (line * along)).magnitude < FriendWithin)
            {
                return true;
            }
        }

        return false;
    }

    private void Close(State state, string reason)
    {
        if (state.Active)
        {
            state.Active = false;
            Ends[reason] = Ends.GetValueOrDefault(reason) + 1;
        }
    }

    private sealed class State
    {
        public bool Active;
        public int Enemy;
        public Vec3 Place;
        public Vec3 Goal;
        public Vector3? Corner;
        public bool CanWalk;
        public Vector3 Before;
        public float NewsAt;
        public float Began;
        public float? HoldsUntil;
        public float BurstUntil;
        public float NextBurst;
        public int Bursts;
        public float NextLearn;
        public float NextWay;
        public int Side;
        public float NextLean;
        public float NextTry;
        public float PausedUntil;
    }
}
