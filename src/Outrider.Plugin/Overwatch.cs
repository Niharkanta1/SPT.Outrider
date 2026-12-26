using Outrider.Core;

namespace Outrider.Plugin;

/// <summary>
/// Combat module. The game's bots already aim, shoot, hold and use cover; this adds only what they leave out.
/// Their senses, aiming and medicine keep running while Outrider holds them.
/// </summary>
internal sealed class Overwatch : IBotModule
{
    private readonly ICombatBehaviour[] _behaviours;
    private readonly Dictionary<int, State> _states = [];

    public Overwatch(Navigator navigator, Characters characters, CoverMap covers, bool peeks)
    {
        Characters = characters;
        Search = new SearchBehaviour(navigator);
        Shelter = new ShelterBehaviour(navigator, covers);

        // Most urgent first.
        _behaviours = peeks ? [Shelter, Search, Peek] : [Shelter, Search];
    }

    public ModuleId Id => ModuleId.Overwatch;

    public Characters Characters { get; }

    public SearchBehaviour Search { get; }

    public ShelterBehaviour Shelter { get; }

    public TendBehaviour Tend { get; } = new();

    public PeekBehaviour Peek { get; } = new();

    public ActivityRequest? Propose(BotHandle bot, in BotSnapshot snapshot)
    {
        if (!_states.TryGetValue(bot.Id, out State? state))
        {
            _states.Add(bot.Id, state = new State());
            Characters.Create(bot, snapshot.Time);
        }

        Characters.SeeDanger(bot, snapshot.UnderFire, snapshot.Time);

        if (state.Active is { } active)
        {
            // Without a request the engine ends the lease, and Stop gets this reason.
            state.Ended ??= active.Interruption(bot, snapshot);
            return state.Ended is null ? Request(state.Reason) : null;
        }

        state.Wanted = null;
        if (snapshot.Protected || (!snapshot.HasEnemy && snapshot.UnderFire))
        {
            return null;
        }

        if (!snapshot.HasEnemy)
        {
            if (Tend.Wants(bot, snapshot) is not { } wounds)
            {
                return null;
            }

            state.Wanted = Tend;
            state.Reason = wounds;
            return Request(wounds);
        }

        foreach (ICombatBehaviour behaviour in _behaviours)
        {
            if (behaviour.Wants(bot, snapshot) is { } reason)
            {
                state.Wanted = behaviour;
                state.Reason = reason;
                return Request(reason);
            }
        }

        return null;
    }

    public void Start(BotHandle bot, float now)
    {
        State state = _states[bot.Id];
        state.Active = state.Wanted!;
        state.Ended = null;
        state.Active.Start(bot, now);
    }

    public string? Tick(BotHandle bot, float now)
    {
        State state = _states[bot.Id];
        return state.Ended ??= state.Active!.Tick(bot, now);
    }

    public void Stop(BotHandle bot, string reason, float now)
    {
        State state = _states[bot.Id];
        ICombatBehaviour? active = state.Active;
        state.Active = null;
        active?.Stop(bot, state.Ended ?? reason, now);
    }

    public void Update(float now)
    {
    }

    public void BotRemoved(BotHandle bot, bool died, float now)
    {
        _states.Remove(bot.Id);
        Characters.Remove(bot);
        foreach (ICombatBehaviour behaviour in _behaviours)
        {
            behaviour.Forget(bot, died ? "died" : "removed", now);
        }

        Tend.Forget(bot, died ? "died" : "removed", now);
    }

    public void RaidEnded(float now)
    {
        Search.EndAll(now);
        Shelter.EndAll(now);
    }

    private static ActivityRequest Request(string reason) => new(ModuleId.Overwatch, Activity.Combat, reason);

    private sealed class State
    {
        public ICombatBehaviour? Wanted;
        public ICombatBehaviour? Active;
        public string Reason = "";
        public string? Ended;
    }
}
