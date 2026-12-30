using EFT;
using EFT.Ballistics;
using Outrider.Core;

namespace Outrider.Plugin;

/// <summary>
/// Hits of a bot do no damage to its friends. Enemies, players and the shooter itself are hit as always, so a bot can still
/// die of its own grenade.
/// </summary>
internal sealed class FriendlyFire
{
    /// <summary>Hits that did no damage; every pellet and fragment counts.</summary>
    public int Spared { get; private set; }

    /// <summary>Rare: only for a hit of one bot by another.</summary>
    public bool Spares(Player victim, DamageInfo damage, IEnumerable<BotHandle> bots)
    {
        if (!victim.IsAI || damage.Player?.iPlayer is not { IsAI: true } shooter || shooter.Id == victim.Id)
        {
            return false;
        }

        BotHandle? from = null;
        BotHandle? to = null;
        foreach (BotHandle bot in bots)
        {
            from = bot.HasBody(shooter.Id) ? bot : from;
            to = bot.HasBody(victim.Id) ? bot : to;
        }

        if (from is null || to is null)
        {
            return false;
        }

        bool squad = GuardRules.AreTogether(shooter.Id, from.LeaderBody(), victim.Id, to.LeaderBody(), from.IsWith(to));
        bool enemies = from.IsAfter(to) || to.IsAfter(from) || from.CountsAsEnemy(to) || to.CountsAsEnemy(from);
        if (!FriendRules.AreFriends(squad, from.BotType == to.BotType, enemies))
        {
            return false;
        }

        Spared++;
        return true;
    }
}
