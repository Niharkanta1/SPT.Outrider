using System.Diagnostics;
using Outrider.Core;
using UnityEngine;

namespace Outrider.Plugin;

/// <summary>
/// Stops ordinary scavs that nobody can meet soon: the game's own pause for their AI, and their body is switched off.
/// They wake at the same place long before a player or a PMC is there.
/// </summary>
internal sealed class Sleepers(IReadOnlyDictionary<int, BotHandle> bots, IReadOnlyList<Vector3> players, Func<IReadOnlyList<(Vec3 From, Vec3 Direction)>> aims, Func<bool> isWatching, Action<BotHandle, string> release)
{
    private const float Interval = 1;
    private const float AimInterval = 0.2f;
    private const float CalmFor = 30;
    private const float NotBefore = 45;

    /// <summary>Switching a body costs time, so the work is spread. Waking has no limit.</summary>
    private const int MostPerCheck = 1;
    private readonly List<Vector3> _travellers = [];
    private readonly Dictionary<int, float> _awakeUntil = [];
    private float _next;
    private float _nextAim;
    private float _nextWatch;
    private bool _allowed = true;

    public int Times { get; private set; }

    /// <summary>Bots that woke because a player aimed at them from afar.</summary>
    public int AimedAt { get; private set; }

    /// <summary>Seconds slept, of all bots together.</summary>
    public float Seconds { get; private set; }

    public int Count { get; private set; }

    /// <summary>Longest time that switching one body off or on took, in milliseconds.</summary>
    public (double Off, double On) Slowest { get; private set; }

    /// <summary>The first use of these game functions takes tens of milliseconds, so it belongs into the loading time.</summary>
    public static void WarmUp()
    {
        var body = new GameObject("Outrider warm-up");
        body.AddComponent<Animator>().keepAnimatorStateOnDisable = true;
        _ = body.GetComponentsInChildren<Animator>(true).Length;
        body.SetActive(false);
        body.SetActive(true);
        UnityEngine.Object.Destroy(body);
    }

    public int Most { get; private set; }

    public void Update(float now)
    {
        if (now >= _nextWatch)
        {
            _nextWatch = now + AimInterval;
            _allowed = SleepRules.MaySleep(players.Count, isWatching());
            if (!_allowed && Count > 0)
            {
                WakeAll();
            }
        }

        if (!_allowed)
        {
            return;
        }

        WakeAimedAt(now);
        if (now < _next)
        {
            return;
        }

        _next = now + Interval;
        _travellers.Clear();
        foreach (BotHandle bot in bots.Values)
        {
            if (bot.IsAlive() && bot.Wanders)
            {
                _travellers.Add(bot.Position());
            }
        }

        int changed = 0;
        int asleep = 0;
        foreach (BotHandle bot in bots.Values)
        {
            if (bot.Group != BotGroup.Scav || bot.Protected || !bot.IsAlive())
            {
                continue;
            }

            Vector3 position = bot.Position();
            // The game cannot make a corpse from a body that is switched off.
            bool sleep = !bot.Wanders && !bot.IsBleeding() && SleepRules.ShouldSleep(bot.Asleep, Nearest(position, players), Nearest(position, _travellers));
            if (bot.Asleep && !sleep)
            {
                Wake(bot);
            }
            else if (!bot.Asleep && sleep && now >= NotBefore && now >= _awakeUntil.GetValueOrDefault(bot.Id) && changed < MostPerCheck && bot.IsCalmFor(CalmFor))
            {
                changed++;
                Times++;
                release(bot, "sleeps");
                long start = Stopwatch.GetTimestamp();
                bot.FallAsleep();
                Slowest = Slowest with { Off = Math.Max(Slowest.Off, Stopwatch.GetElapsedTime(start).TotalMilliseconds) };
            }

            asleep += bot.Asleep ? 1 : 0;
        }

        Count = asleep;
        Most = Math.Max(Most, asleep);
        Seconds += asleep * Interval;
    }

    private void WakeAimedAt(float now)
    {
        if (Count == 0 || now < _nextAim)
        {
            return;
        }

        _nextAim = now + AimInterval;
        foreach ((Vec3 from, Vec3 direction) in aims())
        {
            foreach (BotHandle bot in bots.Values)
            {
                if (bot.Asleep && bot.IsAlive() && SleepRules.IsAimedAt(from, direction, BotHandle.ToCore(bot.Position())))
                {
                    _awakeUntil[bot.Id] = now + SleepRules.AwakeAfterAim;
                    AimedAt++;
                    Wake(bot);
                }
            }
        }
    }

    public void WakeAll()
    {
        foreach (BotHandle bot in bots.Values)
        {
            if (bot.Asleep && bot.IsAlive())
            {
                bot.WakeUp();
            }
        }

        Count = 0;
    }

    private void Wake(BotHandle bot)
    {
        long start = Stopwatch.GetTimestamp();
        bot.WakeUp();
        Slowest = Slowest with { On = Math.Max(Slowest.On, Stopwatch.GetElapsedTime(start).TotalMilliseconds) };
    }

    private static float Nearest(Vector3 from, IReadOnlyList<Vector3> others)
    {
        float nearest = float.MaxValue;
        for (int i = 0; i < others.Count; i++)
        {
            nearest = Math.Min(nearest, Vector3.Distance(from, others[i]));
        }

        return nearest;
    }
}
