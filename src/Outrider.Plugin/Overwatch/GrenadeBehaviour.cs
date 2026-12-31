using Outrider.Core;
using UnityEngine;
using UnityEngine.AI;

namespace Outrider.Plugin;

/// <summary>
/// Throws a grenade at an enemy behind cover, or between itself and the enemy to run away behind it. Curve, turn and throw are the
/// game's own; Outrider chooses the moment and the place.
/// </summary>
internal sealed class GrenadeBehaviour(Navigator navigator, IReadOnlyDictionary<int, BotHandle> bots) : ICombatBehaviour
{
    private const float CheckInterval = 0.4f;
    private const float ReadyFor = 0.6f;
    private const float HeadHeight = 1.5f;
    private const float SampleRadius = 2;
    private const int Directions = 7;
    private readonly Dictionary<int, State> _states = [];
    private readonly Dictionary<IntPtr, float> _groups = [];

    public Dictionary<GrenadeUse, int> Started { get; } = [];

    public int Thrown { get; private set; }

    /// <summary>Times a wall stood in the way of every curve.</summary>
    public int NoWay { get; private set; }

    /// <summary>Times a friend was too close to the place.</summary>
    public int Friends { get; private set; }

    public Dictionary<string, int> Ends { get; } = [];

    /// <summary>Another behaviour has the bot, but a grenade suits better now.</summary>
    public bool IsNeeded(BotHandle bot, in BotSnapshot snapshot) => snapshot.HasEnemy && Wants(bot, snapshot) is not null;

    public string? Wants(BotHandle bot, in BotSnapshot snapshot)
    {
        if (!snapshot.HasEnemy || snapshot.EnemyVisible)
        {
            return null;
        }

        if (!_states.TryGetValue(bot.Id, out State? state))
        {
            _states.Add(bot.Id, state = new State());
        }

        // Asked again in the same evaluation after another behaviour gave way.
        if (state.Use != GrenadeUse.None && snapshot.Time <= state.ReadyUntil)
        {
            return Reason(state.Use);
        }

        state.Use = GrenadeUse.None;
        if (snapshot.Time < state.NextTry)
        {
            return null;
        }

        state.NextTry = snapshot.Time + CheckInterval;
        if (_groups.TryGetValue(bot.GroupPointer, out float free) && snapshot.Time < free
            || !bot.HasFragGrenade() || !bot.IsWeaponReady() || bot.IsHealing() || bot.IsReloading() || bot.SinceHit() < 1
            || bot.ReadGuess(snapshot.Time) is not { } known)
        {
            return null;
        }

        float distance = snapshot.Position.DistanceTo(known.Believed);
        if (distance is < GrenadeRules.Nearest or > GrenadeRules.Farthest)
        {
            return null;
        }

        Vector3 enemy = BotHandle.ToUnity(known.Believed);
        bool hidden = Walls.Block(bot.HeadPoint(), enemy + (Vector3.up * HeadHeight));
        var chance = new GrenadeChance(distance, known.SinceGroup, hidden, bot.Health(), bot.IsLowOnAmmo() || bot.IsBleeding(), bot.Personality.Aggression);
        GrenadeUse use = GrenadeRules.Choose(chance, UnityEngine.Random.value);
        if (use == GrenadeUse.None)
        {
            state.NextTry = snapshot.Time + (hidden ? GrenadeRules.PauseAfterNo : CheckInterval);
            return null;
        }

        Vector3 target = OnGround(BotHandle.ToUnity(GrenadeRules.Target(use, snapshot.Position, known.Believed)));
        state.NextTry = snapshot.Time + GrenadeRules.PauseAfterNo;
        if (Vector3.Distance(target, bot.Position()) < GrenadeRules.Nearest - 1)
        {
            return null;
        }

        if (IsFriendNear(bot, target))
        {
            Friends++;
            return null;
        }

        if (!bot.AimGrenade(target))
        {
            NoWay++;
            return null;
        }

        state.Use = use;
        state.Target = target;
        state.ReadyUntil = snapshot.Time + ReadyFor;
        return Reason(use);
    }

    public void Start(BotHandle bot, float now)
    {
        State state = _states[bot.Id];
        state.Active = true;
        state.Running = state.Use;
        state.Use = GrenadeUse.None;
        state.Began = now;
        state.ThrownAt = null;
        state.WasThrowing = false;
        state.Runs = false;
        Started[state.Running] = Started.GetValueOrDefault(state.Running) + 1;
        _groups[bot.GroupPointer] = now + GrenadeRules.GroupPause;
        bot.StopRunning();
        bot.Halt();
        bot.StandUp();
    }

    public string? Interruption(BotHandle bot, in BotSnapshot snapshot)
    {
        State state = _states[bot.Id];

        // With the grenade in its hand it cannot shoot anyway.
        if (state.WasThrowing && state.ThrownAt is null)
        {
            return null;
        }

        return snapshot.EnemyVisible && !state.Runs ? "saw the target"
            : !snapshot.HasEnemy && state.ThrownAt is null ? "target gone"
            : bot.SinceHit() < 0.3f && !state.Runs ? "hit"
            : null;
    }

    public string? Tick(BotHandle bot, float now)
    {
        State state = _states[bot.Id];
        if (state.ThrownAt is not { } thrown)
        {
            bool throws = bot.IsThrowing();
            if (state.WasThrowing && !throws)
            {
                Thrown++;
                state.ThrownAt = now;
                state.Runs = state.Running == GrenadeUse.Escape && RunAway(bot, state.Target, now);
                return null;
            }

            state.WasThrowing |= throws;
            if (now - state.Began > GrenadeRules.LongestThrow)
            {
                return "did not throw";
            }

            if (!throws)
            {
                bot.ThrowGrenade();
            }

            return null;
        }

        if (state.Runs)
        {
            bot.LookAhead();
            JourneyResult trip = navigator.Follow(bot, now).Result;
            return trip == JourneyResult.Arrived ? "got away" : trip != JourneyResult.Pending || now - thrown > GrenadeRules.LongestRun ? "ran" : null;
        }

        bot.LookAtTarget();
        return now - thrown > GrenadeRules.WaitsAfter ? "waited for the effect" : null;
    }

    public void Stop(BotHandle bot, string reason, float now)
    {
        State state = _states[bot.Id];
        if (state.Runs)
        {
            navigator.Cancel(bot);
            bot.StopRunning();
        }

        Close(state, reason);
        state.NextTry = now + (state.ThrownAt is null ? GrenadeRules.PauseAfterNo * 2 : GrenadeRules.Pause);
    }

    public void Forget(BotHandle bot, string reason, float now)
    {
        if (_states.Remove(bot.Id, out State? state))
        {
            Close(state, reason);
        }
    }

    private static string Reason(GrenadeUse use) => use == GrenadeUse.Escape ? "grenade to get away" : "grenade on the enemy";

    private static Vector3 OnGround(Vector3 place) =>
        NavMesh.SamplePosition(place, out NavMeshHit ground, SampleRadius, NavMesh.AllAreas) ? ground.position : place;

    /// <summary>Away from the grenade, best to where the enemy cannot see the bot.</summary>
    private bool RunAway(BotHandle bot, Vector3 grenade, float now)
    {
        Vector3 here = bot.Position();
        Vector3 away = here - grenade;
        away.y = 0;
        away.Normalize();
        Vector3 enemy = (bot.Guess()?.Place ?? grenade) + (Vector3.up * HeadHeight);
        Vector3? open = null;
        for (int i = 0; i < Directions; i++)
        {
            // Straight away first, then more and more to the sides.
            float turn = (i + 1) / 2 * 25 * (i % 2 == 0 ? 1 : -1);
            Vector3 place = here + (Quaternion.Euler(0, turn, 0) * away * GrenadeRules.RunsAway);
            if (!NavMesh.SamplePosition(place, out NavMeshHit ground, SampleRadius, NavMesh.AllAreas) || !navigator.CanWalk(here, ground.position, GrenadeRules.RunsAway * 1.6f))
            {
                continue;
            }

            if (Walls.Block(enemy, ground.position + Vector3.up))
            {
                open = ground.position;
                break;
            }

            open ??= ground.position;
        }

        if (open is not { } goal)
        {
            return false;
        }

        navigator.Go(bot, goal, now, run: true);
        return true;
    }

    private bool IsFriendNear(BotHandle bot, Vector3 target)
    {
        foreach (BotHandle other in bots.Values)
        {
            if (other != bot && other.IsAlive() && (bot.IsWith(other) || !bot.CountsAsEnemy(other)) && Vector3.Distance(other.Position(), target) < GrenadeRules.FriendsAway)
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
        public GrenadeUse Use;
        public GrenadeUse Running;
        public Vector3 Target;
        public float ReadyUntil;
        public float NextTry;
        public bool Active;
        public bool WasThrowing;
        public bool Runs;
        public float Began;
        public float? ThrownAt;
    }
}
