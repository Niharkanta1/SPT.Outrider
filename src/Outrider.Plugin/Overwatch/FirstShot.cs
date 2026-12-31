using Outrider.Core;
using UnityEngine;

namespace Outrider.Plugin;

/// <summary>
/// The first moment after a bot that pushes or works a corner sees its enemy: it stops, aims and shoots at once, and then goes on
/// with the game's own shooting. Shared by the behaviours that bring a bot to its enemy.
/// </summary>
internal sealed class FirstShot(IReadOnlyDictionary<int, BotHandle> bots)
{
    private const float LookEvery = 0.2f;
    private const float HeadHeight = 1.5f;
    private readonly Dictionary<int, State> _states = [];
    private readonly Dictionary<int, float> _nextLook = [];

    public int Begun { get; private set; }

    /// <summary>Seconds from the first clear sight to the first pull of the trigger.</summary>
    public SampleStats Took { get; } = new();

    public bool Runs(BotHandle bot) => _states.ContainsKey(bot.Id);

    /// <summary>Call in every tick.</summary>
    /// <param name="aimed">The gun was on the place already.</param>
    /// <returns>True while it has the bot. Then nothing else may move it or turn it.</returns>
    public bool Take(BotHandle bot, bool aimed, float now)
    {
        if (_states.ContainsKey(bot.Id))
        {
            return true;
        }

        if (!bot.SeesEnemy() || !bot.HasClearShot() || bot.IsReloading() || bot.IsHealing() || !bot.IsWeaponReady())
        {
            return false;
        }

        Begun++;
        Vector2 miss = UnityEngine.Random.insideUnitCircle;
        _states.Add(bot.Id, new State { Began = now, LastClear = now, ShootsAt = now + FirstShotRules.Delay(bot.ReactionTime, aimed), Miss = miss });
        bot.StopRunning();
        bot.Halt();
        return true;
    }

    /// <returns>False when it is over.</returns>
    public bool Tick(BotHandle bot, float now)
    {
        State state = _states[bot.Id];
        bool clear = bot.HasClearShot();
        if (clear)
        {
            state.LastClear = now;
        }

        if (!bot.HasEnemy() || bot.IsReloading() || now - state.LastClear > FirstShotRules.LostFor || now - state.Began >= FirstShotRules.Longest)
        {
            return false;
        }

        if (state.GameShoots)
        {
            return true;
        }

        if (now - state.ShootsAt >= FirstShotRules.OwnAim || bot.ShotPoint() is not { } point)
        {
            // Keeps the finger where it is: the game's action takes it over.
            state.GameShoots = true;
            bot.BeginShooting();
            return true;
        }

        Vector3 eyes = bot.HeadPoint();
        Vector3 line = point - eyes;
        float distance = line.magnitude;
        Vector3 aside = new Vector3(line.z, 0, -line.x).normalized;
        Vector3 aim = point + (((aside * state.Miss.x) + (Vector3.up * state.Miss.y)) * FirstShotRules.Miss(bot.Rank, distance));
        bot.LookAt(aim);
        if (!clear || now < state.ShootsAt || Vector3.Angle(bot.LookDirection(), aim - eyes) > FirstShotRules.AimedWithin(distance))
        {
            return true;
        }

        if (AngleBehaviour.IsFriendBetween(bots, bot, eyes, aim))
        {
            bot.ReleaseTrigger();
            return true;
        }

        bot.PullTrigger();
        if (!state.Fired)
        {
            state.Fired = true;
            Took.Add(now - state.Began);
        }

        return true;
    }

    /// <summary>Call whenever the behaviour ends.</summary>
    public void Stop(BotHandle bot)
    {
        if (_states.Remove(bot.Id))
        {
            bot.EndShooting();
        }
    }

    /// <summary>The bot died or left. Its body may be gone.</summary>
    public void Forget(BotHandle bot)
    {
        _states.Remove(bot.Id);
        _nextLook.Remove(bot.Id);
    }

    /// <summary>
    /// On the way to an enemy: once the view to its place opens, the bot stops running and walks on with the gun on it.
    /// Before that it looks ahead.
    /// </summary>
    /// <param name="up">The gun is up already.</param>
    /// <returns>Whether the gun is up.</returns>
    public bool WatchTheWay(BotHandle bot, Navigator navigator, Vec3 enemy, bool up, float now)
    {
        Vector3 place = (bot.ReadGuess(now) is { } known ? BotHandle.ToUnity(known.Believed) : BotHandle.ToUnity(enemy)) + (Vector3.up * HeadHeight);
        if (!up && now >= _nextLook.GetValueOrDefault(bot.Id))
        {
            _nextLook[bot.Id] = now + LookEvery;
            Vector3 eyes = bot.HeadPoint();
            up = Vector3.Distance(eyes, place) <= FirstShotRules.GunUpWithin && !Walls.Block(eyes, place);
            if (up)
            {
                navigator.Walk(bot);
            }
        }

        if (up)
        {
            bot.LookAt(place);
        }
        else
        {
            bot.LookAhead();
        }

        return up;
    }

    private sealed class State
    {
        public float Began;
        public float ShootsAt;
        public float LastClear;
        public Vector2 Miss;
        public bool GameShoots;
        public bool Fired;
    }
}
