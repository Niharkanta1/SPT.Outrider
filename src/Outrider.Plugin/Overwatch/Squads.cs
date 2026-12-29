using Outrider.Core;

namespace Outrider.Plugin;

/// <summary>Gives every group of two or more a common character, and takes courage from a group that lost half its people.</summary>
internal sealed class Squads(SquadChoice choice, IReadOnlyDictionary<string, FightTeam> casting, Action<string> note)
{
    private const float Interval = 5;
    private readonly Dictionary<IntPtr, State> _squads = [];
    private readonly Dictionary<IntPtr, List<BotHandle>> _groups = [];
    private float _next;

    public SortedDictionary<SquadStyle, (int Groups, int Members)> Styles { get; } = [];

    /// <summary>Groups that lost half their people.</summary>
    public int Broken { get; private set; }

    public void Update(IEnumerable<BotHandle> bots, float now)
    {
        if ((choice == SquadChoice.Off && casting.Count == 0) || now < _next)
        {
            return;
        }

        _next = now + Interval;
        foreach (List<BotHandle> members in _groups.Values)
        {
            members.Clear();
        }

        foreach (BotHandle bot in bots)
        {
            if (bot.Group is BotGroup.Pmc or BotGroup.Scav && !bot.Protected && bot.IsAlive() && bot.GroupPointer is var group && group != IntPtr.Zero)
            {
                if (!_groups.TryGetValue(group, out List<BotHandle>? members))
                {
                    _groups.Add(group, members = []);
                }

                members.Add(bot);
            }
        }

        foreach ((IntPtr group, List<BotHandle> members) in _groups)
        {
            Look(group, members);
        }
    }

    private void Look(IntPtr group, List<BotHandle> members)
    {
        // The game may use a group again for the next staged fight.
        FightTeam? team = members.Count > 0 && casting.TryGetValue(members[0].ProfileId, out FightTeam? cast) ? cast : null;
        if (!_squads.TryGetValue(group, out State? state) || (team is not null && state.Team != team))
        {
            if (members.Count < 2 || (team is null ? Squad.Draw(choice, members[0].Group, members.Max(bot => bot.Level()), UnityEngine.Random.value) : Squad.Of(team.Style)) is not { } squad)
            {
                return;
            }

            _squads[group] = state = new State(squad, team);
            Styles[squad.Style] = (Styles.GetValueOrDefault(squad.Style).Groups + 1, Styles.GetValueOrDefault(squad.Style).Members);
            note($"Squad: {members[0].Group} bots {string.Join(", ", members.Select(bot => bot.Id))} are {squad.Style}");
        }

        foreach (BotHandle bot in members)
        {
            if (bot.Squad is null)
            {
                bot.Squad = state.Squad;
                bot.Personality = state.Squad.Shape(bot.Personality);
                Styles[state.Squad.Style] = Styles[state.Squad.Style] with { Members = Styles[state.Squad.Style].Members + 1 };
            }
        }

        // Members who left through an exit count as lost too. The rest is just as alone.
        state.Most = Math.Max(state.Most, members.Count);
        if (!state.Broken && members.Count > 0 && Squad.IsBroken(state.Most, members.Count))
        {
            state.Broken = true;
            Broken++;
            foreach (BotHandle bot in members)
            {
                bot.Personality = state.Squad.AfterLosses(bot.Personality);
            }
        }
    }

    private sealed class State(Squad squad, FightTeam? team)
    {
        public FightTeam? Team { get; } = team;

        public Squad Squad { get; } = squad;

        public int Most;
        public bool Broken;
    }
}
