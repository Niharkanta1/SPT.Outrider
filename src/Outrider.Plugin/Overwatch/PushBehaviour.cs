using Outrider.Core;
using UnityEngine;

namespace Outrider.Plugin;

/// <summary>
/// The enemy reloads, heals, is badly hurt or stands alone against three: the bot runs from cover to cover towards the place where
/// it believes the enemy to be. It uses only trouble that it saw a moment ago or could hear.
/// </summary>
internal sealed class PushBehaviour(Navigator navigator, CoverMap covers, FirstShot shots, IReadOnlyDictionary<int, BotHandle> bots) : ICombatBehaviour
{
    private const float CheckInterval = 0.5f;
    private const float GangWithin = 60;
    private const int PlacesTried = 8;
    private static readonly PushSettings Settings = new();
    private readonly Dictionary<int, State> _states = [];
    private readonly List<int> _near = [];
    private readonly List<(float Score, int Place)> _ranked = [];

    public int Started { get; private set; }

    /// <summary>Saw the enemy on the way, or got close.</summary>
    public int Good { get; private set; }

    /// <summary>What the bots used.</summary>
    public Dictionary<string, int> Chances { get; } = [];

    /// <summary>Chances that bots left alone because of their character.</summary>
    public int Declined { get; private set; }

    public Dictionary<string, int> Ends { get; } = [];

    public string? Wants(BotHandle bot, in BotSnapshot snapshot)
    {
        if (snapshot.EnemyVisible || snapshot.UnderFire || SearchRules.IsBusy(snapshot.NativeDecision))
        {
            return null;
        }

        if (!_states.TryGetValue(bot.Id, out State? state))
        {
            _states.Add(bot.Id, state = new State());
        }

        if (snapshot.Time < state.NextTry)
        {
            return null;
        }

        state.NextTry = snapshot.Time + CheckInterval;
        if (bot.ReadKnowledge(snapshot.Time) is not { } known)
        {
            return null;
        }

        float distance = snapshot.Position.DistanceTo(known.Believed);
        if (!PushRules.Suits(distance, bot.Health(), known.SinceOwn, Settings) || known.Believed.DistanceTo(bot.Home) > bot.SearchLimit
            || bot.IsReloading() || bot.IsHealing() || !bot.CanRun())
        {
            return null;
        }

        (bool reloading, bool healing, float health) = bot.ReadEnemyTrouble();
        bool saw = known.SinceOwn <= Settings.SeesTroubleFor;
        bool notices = saw || distance <= Settings.HearsWithin;
        Advantage chance = PushRules.Find(new EnemyTrouble(notices && reloading, notices && healing, saw ? health : 1, CountAttackers(bot, known.Enemy)), Settings);
        if (chance == Advantage.None)
        {
            return null;
        }

        if (!PushRules.Dares(bot.Personality, UnityEngine.Random.value))
        {
            Declined++;
            state.NextTry = snapshot.Time + Settings.Pause;
            return null;
        }

        if (FindCover(bot, snapshot.Position, known.Believed) is not { } place)
        {
            state.NextTry = snapshot.Time + (4 * CheckInterval);
            return null;
        }

        state.Place = place;
        state.Target = known.Enemy;
        state.Enemy = known.Believed;
        state.Chance = chance;
        return "push";
    }

    public void Start(BotHandle bot, float now)
    {
        State state = _states[bot.Id];
        Started++;
        Chances[state.Chance.ToString()] = Chances.GetValueOrDefault(state.Chance.ToString()) + 1;
        state.Active = true;
        state.Began = now;
        state.Hops = 0;
        bot.StandUp();
        Hop(bot, state, now);
        if (UnityEngine.Random.value * 100 < bot.Squad?.Talk)
        {
            bot.Speak(EPhraseTrigger.Going);
        }
    }

    public string? Interruption(BotHandle bot, in BotSnapshot snapshot)
    {
        State state = _states[bot.Id];
        return shots.Take(bot, state.GunUp, snapshot.Time) ? null
            : snapshot.EnemyVisible ? "saw the target"
            : bot.SinceHit() < snapshot.Time - state.Began ? "hit"
            : !snapshot.HasEnemy ? "target gone"
            : bot.TargetId() != state.Target ? "another target"
            : null;
    }

    public string? Tick(BotHandle bot, float now)
    {
        State state = _states[bot.Id];
        if (shots.Take(bot, state.GunUp, now))
        {
            return shots.Tick(bot, now) ? null : "saw the target";
        }

        if (now - state.Began >= Settings.LongestTime)
        {
            return "took too long";
        }

        if (state.LookUntil is { } until)
        {
            bot.LookTo(BotHandle.ToUnity(state.Enemy) - bot.Position());
            if (now < until)
            {
                return null;
            }

            if (state.Hops >= Settings.MostHops || FindCover(bot, BotHandle.ToCore(bot.Position()), state.Enemy) is not { } next)
            {
                return "in position";
            }

            state.Place = next;
            Hop(bot, state, now);
            return null;
        }

        JourneyResult trip = navigator.Follow(bot, now).Result;
        if (trip == JourneyResult.Pending)
        {
            state.GunUp = shots.WatchTheWay(bot, navigator, state.Enemy, state.GunUp, now);
            return null;
        }

        if (trip != JourneyResult.Arrived)
        {
            return "no way there";
        }

        bot.StopRunning();
        state.LookUntil = now + Settings.LookTime;
        state.GunUp = true;
        return null;
    }

    public void Stop(BotHandle bot, string reason, float now)
    {
        State state = _states[bot.Id];
        shots.Stop(bot);
        End(state, reason);
        state.NextTry = now + Settings.Pause;
        bot.StopRunning();
        bot.LookAtTarget();
    }

    public void Forget(BotHandle bot, string reason, float now)
    {
        shots.Forget(bot);
        if (_states.Remove(bot.Id, out State? state) && state.Active)
        {
            End(state, reason);
        }
    }

    private void Hop(BotHandle bot, State state, float now)
    {
        state.Hops++;
        state.LookUntil = null;
        state.GunUp = false;
        bot.TakeCoverPoint(state.Place!);
        navigator.Go(bot, state.Place!.Position, now, run: true);
    }

    private void End(State state, string reason)
    {
        state.Active = false;
        state.Place = null;
        Ends[reason] = Ends.GetValueOrDefault(reason) + 1;
        Good += reason is "in position" or "saw the target" ? 1 : 0;
    }

    private CustomNavigationPoint? FindCover(BotHandle bot, Vec3 from, Vec3 enemy)
    {
        _ranked.Clear();
        covers.Near(from, Settings.LongestHop, _near);
        foreach (int place in _near)
        {
            if (PushRules.Score(from, enemy, covers.PositionOf(place), Settings) is { } score)
            {
                _ranked.Add((score, place));
            }
        }

        _ranked.Sort((left, right) => left.Score.CompareTo(right.Score));
        foreach ((_, int place) in _ranked.Take(PlacesTried))
        {
            if (covers.For(bot, place) is { } point)
            {
                return point;
            }
        }

        return null;
    }

    private int CountAttackers(BotHandle bot, int enemy)
    {
        int count = 1;
        foreach (BotHandle other in bots.Values)
        {
            count += other.Id != bot.Id && other.Group == bot.Group && other.IsAlive() && bot.IsWith(other) && other.TargetId() == enemy
                && Vector3.Distance(bot.Position(), other.Position()) <= GangWithin ? 1 : 0;
        }

        return count;
    }

    private sealed class State
    {
        public bool Active;
        public int Target;
        public Vec3 Enemy;
        public Advantage Chance;
        public CustomNavigationPoint? Place;
        public float Began;
        public int Hops;
        public float? LookUntil;

        /// <summary>It walks with the gun on the enemy's place instead of running.</summary>
        public bool GunUp;
        public float NextTry;
    }
}
