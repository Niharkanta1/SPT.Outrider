using Comfort.Common;
using EFT;
using Outrider.Core;
using UnityEngine;

namespace Outrider.Plugin;

/// <summary>
/// Lets calm bots hear the steps of players, and look there. What they do about it is the game's own reaction to a noise:
/// they learn a rough place, not who it is.
/// </summary>
internal sealed class StepWatch
{
    /// <summary>The place that a bot suspects is wrong by up to this part of the distance.</summary>
    private const float Error = 0.15f;
    private const float Power = 20;
    private readonly Dictionary<int, Vector3> _places = [];
    private readonly Dictionary<int, float> _told = [];
    private float _last;

    /// <summary>Times a bot was told of steps.</summary>
    public int Heard { get; private set; }

    /// <summary>Different bots that heard steps.</summary>
    public int Bots => _told.Count;

    public SampleStats Distances { get; } = new();

    /// <summary>About ten times a second.</summary>
    public void Update(IEnumerable<BotHandle> bots, float now)
    {
        float passed = now - _last;
        if (passed < FootstepRules.Interval || !Singleton<GameWorld>.Instantiated)
        {
            return;
        }

        _last = now;
        var players = Singleton<GameWorld>.Instance.AllAlivePlayersList;
        for (int i = 0; i < players.Count; i++)
        {
            Player player = players[i];
            if (player == null || player.IsAI)
            {
                continue;
            }

            Vector3 place = player.Position;
            bool known = _places.TryGetValue(player.Id, out Vector3 before);
            _places[player.Id] = place;
            float speed = known ? Vector3.Distance(before, place) / passed : 0;
            if (FootstepRules.Reach(speed) > 0)
            {
                Tell(bots, player, place, speed, now);
            }
        }
    }

    private void Tell(IEnumerable<BotHandle> bots, Player player, Vector3 place, float speed, float now)
    {
        Vec3 steps = BotHandle.ToCore(place);
        foreach (BotHandle bot in bots)
        {
            if (!bot.IsAlive() || bot.Asleep || bot.HasEnemy() || bot.IsHealing())
            {
                continue;
            }

            Vector3 body = bot.Position();
            Vec3 at = BotHandle.ToCore(body);
            if (at.DistanceTo(steps) > FootstepRules.Farthest)
            {
                continue;
            }

            float ears = bot.HearingValue();
            if (!FootstepRules.Hears(at, steps, speed, ears, wall: false)
                || (!Muster.IsInSight(body, place) && !FootstepRules.Hears(at, steps, speed, ears, wall: true))
                || !bot.IsEnemyOf(player))
            {
                continue;
            }

            if (!bot.IsMoving())
            {
                bot.LookTo(place - body);
            }

            if (_told.TryGetValue(bot.Id, out float told) && now - told < FootstepRules.Again)
            {
                continue;
            }

            _told[bot.Id] = now;
            float distance = Vector3.Distance(body, place);
            Vector2 off = UnityEngine.Random.insideUnitCircle * (distance * Error);
            bot.Suspect(place + new Vector3(off.x, 0, off.y), Power);
            Heard++;
            Distances.Add(distance);
        }
    }
}
