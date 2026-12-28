using EFT;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Outrider.Core;

namespace Outrider.Plugin;

/// <summary>Sets how often PMCs and scavs, and PMC squads of the same side, are enemies in this raid. The table belongs to the raid's map data on this machine.</summary>
internal sealed class Hostility
{
    private static readonly WildSpawnType[] Pmcs = [WildSpawnType.pmcBEAR, WildSpawnType.pmcUSEC];
    private static readonly WildSpawnType[] Scavs = [WildSpawnType.assault, WildSpawnType.assaultGroup];
    private readonly List<Action> _undo = [];
    private readonly HashSet<(IntPtr Group, int Player)> _told = [];

    /// <summary>Entries of the game's table that were changed.</summary>
    public int Changed => _undo.Count;

    /// <summary>Null while SPT's own values stay.</summary>
    public HostilityDice? Dice { get; private set; }

    /// <summary>PMC squads of the same side. The game never makes them enemies by itself.</summary>
    public SquadDice? Squads { get; private set; }

    public string? Problem { get; private set; }

    public void Apply(BotLocationModifier? map, HostilityPlan plan)
    {
        Dice = new HostilityDice(plan, () => UnityEngine.Random.value);
        Squads = new SquadDice(() => UnityEngine.Random.value);
        var table = map?.AdditionalHostilitySettings;
        for (int i = 0; i < (table?.Length ?? 0); i++)
        {
            AdditionalHostilitySettings entry = table![i];
            if (entry is null)
            {
                continue;
            }

            if (Pmcs.Contains(entry.BotRole))
            {
                Set(entry, Scavs);
            }
            else if (Scavs.Contains(entry.BotRole))
            {
                Set(entry, Pmcs);
            }
        }
    }

    /// <summary>
    /// Tells every group about its enemies. Measured: the game's own chance for a type never makes an enemy, so the dice are Outrider's.
    /// The game keeps judging everybody all the time, and asks its list of single enemies before the table.
    /// </summary>
    public void Judge(IEnumerable<BotHandle> bots)
    {
        if (Dice is null || Problem is not null)
        {
            return;
        }

        try
        {
            var pmcs = new List<(BotHandle Bot, IntPtr Group, int Player)>();
            var scavs = new List<(BotHandle Bot, IntPtr Group, int Player)>();
            foreach (BotHandle bot in bots)
            {
                bool pmc = bot.Group == BotGroup.Pmc;
                if ((pmc || (bot.Group == BotGroup.Scav && !bot.Protected)) && bot.GroupPointer is var group && group != IntPtr.Zero)
                {
                    (pmc ? pmcs : scavs).Add((bot, group, bot.PlayerId()));
                }
            }

            foreach (var pmc in pmcs)
            {
                foreach (var scav in scavs)
                {
                    Tell(true, pmc, scav);
                    Tell(false, scav, pmc);
                }
            }

            JudgeSquads(pmcs);
        }
        catch (Exception error)
        {
            // Only this setting is lost, not the placement of bots.
            Problem = error.Message.Split('\n')[0];
        }
    }

    private void JudgeSquads(List<(BotHandle Bot, IntPtr Group, int Player)> pmcs)
    {
        foreach (var squad in pmcs.GroupBy(pmc => pmc.Group))
        {
            Squads!.See(squad.Key, squad.Count());
        }

        foreach (var one in pmcs)
        {
            foreach (var other in pmcs)
            {
                if (one.Group != other.Group && one.Bot.BotType == other.Bot.BotType && Squads!.AreEnemies(one.Group, other.Group) && _told.Add((one.Group, other.Player)))
                {
                    one.Bot.MakeEnemy(other.Player);
                }
            }
        }
    }

    private void Tell(bool pmc, (BotHandle Bot, IntPtr Group, int Player) one, (BotHandle Bot, IntPtr Group, int Player) other)
    {
        if (Dice!.Attacks(pmc, one.Group, other.Group) && _told.Add((one.Group, other.Player)))
        {
            one.Bot.MakeEnemy(other.Player);
        }
    }

    /// <summary>The game may keep the map data for the next raid.</summary>
    public void Restore()
    {
        foreach (Action undo in _undo)
        {
            undo();
        }

        _undo.Clear();
    }

    /// <summary>Takes these types out of the game's table, so that only the dice decide.</summary>
    private void Set(AdditionalHostilitySettings entry, WildSpawnType[] targets)
    {
        var (always, chanced, warn, neutral, friends) = (entry.AlwaysEnemies, entry.ChancedEnemies, entry.Warn, entry.Neutral, entry.AlwaysFriends);
        _undo.Add(() => (entry.AlwaysEnemies, entry.ChancedEnemies, entry.Warn, entry.Neutral, entry.AlwaysFriends) = (always, chanced, warn, neutral, friends));
        entry.AlwaysEnemies = With(always, targets, false);
        entry.Neutral = With(neutral, targets, true);
        entry.Warn = With(warn, targets, false);
        entry.AlwaysFriends = With(friends, targets, false);
        var kept = new List<AdditionalHostilitySettings.ChancedEnemy>();
        for (int i = 0; i < (chanced?.Length ?? 0); i++)
        {
            if (chanced![i] is { } other && !targets.Contains(other.Role))
            {
                kept.Add(other);
            }
        }

        entry.ChancedEnemies = new Il2CppReferenceArray<AdditionalHostilitySettings.ChancedEnemy>(kept.ToArray());
    }

    private static Il2CppStructArray<WildSpawnType> With(Il2CppStructArray<WildSpawnType>? list, WildSpawnType[] targets, bool wanted)
    {
        IEnumerable<WildSpawnType> rest = (list is null ? [] : list.ToArray()).Except(targets);
        return new Il2CppStructArray<WildSpawnType>((wanted ? rest.Concat(targets) : rest).ToArray());
    }
}
