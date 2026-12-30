using Comfort.Common;
using EFT;
using Outrider.Core;
using UnityEngine;

namespace Outrider.Plugin;

/// <summary>
/// Lets bots hear the steps of players, and look there. Calm bots react as to any noise of the game: they learn a rough place, not who it is.
/// Bots that lost sight of their enemy go there (<see cref="SearchBehaviour"/>).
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

    /// <summary>Times a bot with an enemy out of sight heard steps.</summary>
    public int HeardInFight { get; private set; }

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
                Tell(bots, player, place, speed, (place - before) / passed, now);
            }
        }
    }

    private void Tell(IEnumerable<BotHandle> bots, Player player, Vector3 place, float speed, Vector3 walk, float now)
    {
        Vec3 steps = BotHandle.ToCore(place);
        foreach (BotHandle bot in bots)
        {
            if (!bot.IsAlive() || bot.Asleep || bot.IsHealing())
            {
                continue;
            }

            Vector3 body = bot.Position();
            Vec3 at = BotHandle.ToCore(body);
            if (at.DistanceTo(steps) > FootstepRules.Farthest)
            {
                continue;
            }

            bool fights = bot.HasEnemy();
            if (fights && bot.SeesEnemy())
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

            if (_told.TryGetValue(bot.Id, out float told) && now - told < (fights ? FootstepRules.AgainInFight : FootstepRules.Again))
            {
                continue;
            }

            _told[bot.Id] = now;
            float distance = Vector3.Distance(body, place);
            Vector2 off = UnityEngine.Random.insideUnitCircle * (distance * Error);
            Vector3 rough = place + new Vector3(off.x, 0, off.y);
            if (fights)
            {
                bot.Heard = new HeardSteps(player.Id, BotHandle.ToCore(rough), now, BotHandle.ToCore(walk));
                HeardInFight++;
                continue;
            }

            bot.Suspect(rough, Power);
            if (bot.Group == BotGroup.Scav)
            {
                // Once the game's own reaction is over, the bot goes there or keeps watch.
                bot.Contact.Suspect(player.Id, true, BotHandle.ToCore(rough), now);
            }

            Heard++;
            Distances.Add(distance);
        }
    }
}
