using EFT;
using Outrider.Core;
using UnityEngine;

namespace Outrider.Plugin;

/// <summary>
/// Tells bots that somebody shoots at them. They drop what they do and take cover, as after a hit, and remember roughly where the
/// shots came from, so that they search or watch that place afterwards. Friends close by only learn the place.
/// </summary>
internal sealed class ShotAlarm(Action<string> note)
{
    private const float ChestHeight = 1.1f;
    private const float NoteAgain = 20;
    private const int MostWaiting = 64;
    private readonly List<(Player Shooter, Vector3 Gun, Vector3 Direction, float Reach)> _shots = [];
    private readonly Dictionary<int, float> _noted = [];

    /// <summary>Times a bot without an enemy noticed that it was shot at.</summary>
    public int Noticed { get; private set; }

    public int Bots => _noted.Count;

    /// <summary>Times a friend learned the place.</summary>
    public int Warned { get; private set; }

    /// <summary>Called in the middle of the game's own work, so it only takes a note.</summary>
    public void Add(Player shooter, Vector3 gun, Vector3 direction, float reach)
    {
        if (_shots.Count < MostWaiting)
        {
            _shots.Add((shooter, gun, direction, reach));
        }
    }

    /// <summary>About ten times a second.</summary>
    public void Update(IReadOnlyCollection<BotHandle> bots, float now)
    {
        if (_shots.Count == 0)
        {
            return;
        }

        foreach ((Player shooter, Vector3 gun, Vector3 direction, float reach) in _shots)
        {
            if (shooter == null)
            {
                continue;
            }

            foreach (BotHandle bot in bots)
            {
                if (bot.IsAlive() && !bot.Asleep && Vector3.Distance(gun, bot.Position()) <= WoundRules.ShotsWithin)
                {
                    bot.ShotsNearAt = now;
                }

                if (!CanLearn(bot) || !AlarmRules.IsAimedAt(BotHandle.ToCore(gun), BotHandle.ToCore(direction), reach, BotHandle.ToCore(bot.Position() + (Vector3.up * ChestHeight))) || !bot.IsEnemyOf(shooter))
                {
                    continue;
                }

                float distance = Vector3.Distance(gun, bot.Position());
                Vector2 off = UnityEngine.Random.insideUnitCircle * (distance * AlarmRules.Error);
                var place = BotHandle.ToCore(shooter.Position + new Vector3(off.x, 0, off.y));
                bot.TakeFire(shooter);
                bot.Contact.Suspect(shooter.Id, !shooter.IsAI, place, now);
                Noticed++;
                if (!_noted.TryGetValue(bot.Id, out float last) || now - last >= NoteAgain)
                {
                    _noted[bot.Id] = now;
                    note(FormattableString.Invariant($"Bot {bot.Id} noticed shots of player {shooter.Id} from {distance:F0} m."));
                }

                Warn(bots, bot, shooter, place, now);
            }
        }

        _shots.Clear();
    }

    private void Warn(IReadOnlyCollection<BotHandle> bots, BotHandle bot, Player shooter, Vec3 place, float now)
    {
        foreach (BotHandle friend in bots)
        {
            if (friend != bot && CanLearn(friend) && Vector3.Distance(friend.Position(), bot.Position()) <= AlarmRules.FriendsWithin
                && GuardRules.AreTogether(bot.PlayerId(), bot.LeaderBody(), friend.PlayerId(), friend.LeaderBody(), bot.IsWith(friend))
                && friend.Contact.Suspect(shooter.Id, !shooter.IsAI, place, now))
            {
                Warned++;
            }
        }
    }

    /// <summary>Bosses and their guards keep the game's own ways, and who has an enemy fights already.</summary>
    private static bool CanLearn(BotHandle bot) => bot.Group is BotGroup.Pmc or BotGroup.Scav && bot.IsAlive() && !bot.Asleep && !bot.HasEnemy();
}
