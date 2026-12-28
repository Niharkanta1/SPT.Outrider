using Outrider.Core;

namespace Outrider.Plugin;

/// <summary>
/// Combat module. The game's bots already aim, shoot, hold and use cover; this adds only what they leave out.
/// Their senses, aiming and medicine keep running while Outrider holds them.
/// </summary>
internal sealed class Overwatch : IBotModule
{
    private const float MemoryCheck = 1;
    private readonly ICombatBehaviour[] _behaviours;
    private readonly ICombatBehaviour[] _calm;
    private readonly Func<int, bool> _isAlive;
    private readonly Dictionary<int, State> _states = [];

    public Overwatch(Navigator navigator, Characters characters, Squads squads, CoverMap covers, IReadOnlyDictionary<int, BotHandle> bots, bool peeks, bool flanks, bool pushes, Func<int, bool> isAlive)
    {
        _isAlive = isAlive;
        Characters = characters;
        Squads = squads;
        Flank = new FlankBehaviour(navigator, bots);
        Push = new PushBehaviour(navigator, covers, bots);
        Search = new SearchBehaviour(navigator);
        Standoff = new StandoffBehaviour(navigator);
        Shelter = new ShelterBehaviour(navigator, covers);

        // Most urgent first.
        _behaviours = [Shelter, Standoff, Snap, .. pushes ? [Push] : Array.Empty<ICombatBehaviour>(), .. flanks ? [Flank] : Array.Empty<ICombatBehaviour>(), Search, .. peeks ? [Peek] : Array.Empty<ICombatBehaviour>()];
        _calm = [Tend, Search, Watch];
    }

    public ModuleId Id => ModuleId.Overwatch;

    public Characters Characters { get; }

    public Squads Squads { get; }

    public FlankBehaviour Flank { get; }

    public PushBehaviour Push { get; }

    public SearchBehaviour Search { get; }

    public ShelterBehaviour Shelter { get; }

    public StandoffBehaviour Standoff { get; }

    public SnapBehaviour Snap { get; } = new();

    public WatchBehaviour Watch { get; } = new();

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

        Remember(bot, state, snapshot);

        if (state.Active is { } active)
        {
            // Without a request the engine ends the lease, and Stop gets this reason.
            state.Ended ??= active.Interruption(bot, snapshot);
            return state.Ended is null ? Request(state.Reason, active == Tend) : null;
        }

        state.Wanted = null;
        if (snapshot.Protected || (!snapshot.HasEnemy && snapshot.UnderFire))
        {
            return null;
        }

        if (!snapshot.HasEnemy)
        {
            // Wounds first, then an enemy that the game has forgotten.
            return Ask(_calm, bot, state, snapshot);
        }

        return Ask(_behaviours, bot, state, snapshot);
    }

    /// <summary>Notes what the bot knows about its enemy, and drops an enemy that died.</summary>
    private void Remember(BotHandle bot, State state, in BotSnapshot snapshot)
    {
        if (snapshot.HasEnemy || snapshot.UnderFire)
        {
            bot.LastEnemyAt = snapshot.Time;
        }

        if (snapshot.HasEnemy)
        {
            if (bot.ReadKnowledge(snapshot.Time) is { } known)
            {
                bot.Contact.Learn(known);
            }
        }
        else if (bot.Contact.IsOpen && snapshot.Time >= state.NextMemoryCheck)
        {
            state.NextMemoryCheck = snapshot.Time + MemoryCheck;
            if (!_isAlive(bot.Contact.Enemy))
            {
                bot.Contact.Settle();
            }
        }
    }

    private ActivityRequest? Ask(ICombatBehaviour[] behaviours, BotHandle bot, State state, in BotSnapshot snapshot)
    {
        foreach (ICombatBehaviour behaviour in behaviours)
        {
            // Going home comes first: no hunting, and no waiting for an enemy to show up again.
            if (bot.GoesHome && behaviour is (SearchBehaviour or PushBehaviour or FlankBehaviour or PeekBehaviour or WatchBehaviour))
            {
                continue;
            }

            if (behaviour.Wants(bot, snapshot) is { } reason)
            {
                state.Wanted = behaviour;
                state.Reason = reason;
                return Request(reason, behaviour == Tend);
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

        Watch.Forget(bot, died ? "died" : "removed", now);
        Tend.Forget(bot, died ? "died" : "removed", now);
    }

    public void RaidEnded(float now)
    {
        Search.EndAll(now);
        Shelter.EndAll(now);
    }

    private static ActivityRequest Request(string reason, bool patient) => new(ModuleId.Overwatch, Activity.Combat, reason, patient);

    private sealed class State
    {
        public ICombatBehaviour? Wanted;
        public ICombatBehaviour? Active;
        public string Reason = "";
        public string? Ended;
        public float NextMemoryCheck;
    }
}
