using Outrider.Core;
using UnityEngine;

namespace Outrider.Plugin;

/// <summary>
/// Stops ordinary scavs that nobody can meet soon: the game's own pause for their AI, and their body is switched off.
/// They wake at the same place long before a player or a PMC is there.
/// </summary>
internal sealed class Sleepers(IReadOnlyDictionary<int, BotHandle> bots, IReadOnlyList<Vector3> players, Action<BotHandle, string> release)
{
    private const float Interval = 1;
    private const float CalmFor = 30;
    private const float NotBefore = 45;

    /// <summary>Switching a body costs time, so the work is spread. Waking has no limit.</summary>
    private const int MostPerCheck = 2;
    private readonly List<Vector3> _travellers = [];
    private float _next;

    public int Times { get; private set; }

    /// <summary>Seconds slept, of all bots together.</summary>
    public float Seconds { get; private set; }

    public int Count { get; private set; }

    public int Most { get; private set; }

    public void Update(float now)
    {
        if (now < _next || players.Count == 0)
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
            bool sleep = !bot.Wanders && SleepRules.ShouldSleep(bot.Asleep, Nearest(position, players), Nearest(position, _travellers));
            if (bot.Asleep && !sleep)
            {
                bot.WakeUp();
            }
            else if (!bot.Asleep && sleep && now >= NotBefore && changed < MostPerCheck && bot.IsCalmFor(CalmFor))
            {
                changed++;
                Times++;
                release(bot, "sleeps");
                bot.FallAsleep();
            }

            asleep += bot.Asleep ? 1 : 0;
        }

        Count = asleep;
        Most = Math.Max(Most, asleep);
        Seconds += asleep * Interval;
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
