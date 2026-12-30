using EFT;
using EFT.Ballistics;
using EFT.HealthSystem;
using Outrider.Core;

namespace Outrider.Plugin;

/// <summary>
/// Bosses and skilled PMCs often aim for the head when they see it. Only the part of the body changes; aim time and spread stay as they are.
/// Also counts where bots hit, which shows whether it works.
/// </summary>
internal sealed class HeadAim(int percent)
{
    private const float Interval = 0.1f;
    private readonly Dictionary<int, (float Until, bool Head)> _choices = [];
    private float _next;

    /// <summary>Choices made, and how many were for the head.</summary>
    public (int All, int Head) Choices { get; private set; }

    /// <summary>Looks at bots that want the head, and how often their aim was on it.</summary>
    public (int All, int Head) Aims { get; private set; }

    /// <summary>Hits by kind of shooter, and how many were on the head.</summary>
    public SortedDictionary<string, (int All, int Head)> Hits { get; } = [];

    public void Update(IEnumerable<BotHandle> bots, float now)
    {
        if (now < _next || percent <= 0)
        {
            return;
        }

        _next = now + Interval;
        foreach (BotHandle bot in bots)
        {
            float chance = HeadRules.Chance(bot.Group, bot.Rank, percent);
            if (chance <= 0 || !bot.IsAlive() || !bot.SeesEnemy())
            {
                bot.WantsHead = false;
                continue;
            }

            if (!_choices.TryGetValue(bot.Id, out var choice) || now >= choice.Until)
            {
                choice = (now + HeadRules.ChoiceTime, UnityEngine.Random.value < chance);
                _choices[bot.Id] = choice;
                Choices = (Choices.All + 1, Choices.Head + (choice.Head ? 1 : 0));
            }

            // The last look had the same choice, so the game has aimed with it.
            if (bot.WantsHead && choice.Head && bot.AimsBesideHead() is { } beside)
            {
                Aims = (Aims.All + 1, Aims.Head + (beside <= HeadRules.HeadSize ? 1 : 0));
            }

            bot.WantsHead = choice.Head;
        }
    }

    public void CountHit(Player victim, DamageInfo damage, EBodyPart part, IEnumerable<BotHandle> bots)
    {
        if (damage.Player?.iPlayer is not { IsAI: true } shooter || shooter.Id == victim.Id || damage.DamageType != EDamageType.Bullet)
        {
            return;
        }

        foreach (BotHandle bot in bots)
        {
            if (bot.HasBody(shooter.Id))
            {
                string kind = (bot.Rank == SkillLevel.Deadly ? "elite" : bot.Group == BotGroup.Pmc ? $"PMC {bot.Rank}" : bot.Group.ToString()) + (victim.IsAI ? "" : " at players");
                (int all, int head) = Hits.GetValueOrDefault(kind);
                Hits[kind] = (all + 1, head + (part == EBodyPart.Head ? 1 : 0));
                return;
            }
        }
    }
}
