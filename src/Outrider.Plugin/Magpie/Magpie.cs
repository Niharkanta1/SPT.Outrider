using EFT;
using Outrider.Core;
using UnityEngine;

namespace Outrider.Plugin;

/// <summary>
/// Sends bots to the bodies of those they killed, and to others they see, when the game leaves them. The game's own code searches the body and
/// moves the items, so that inventories stay correct, also for Fika players. All other looting stays with the game.
/// </summary>
internal sealed class Magpie(Navigator navigator, LootPace pace) : IBotModule
{
    private const float ScanInterval = 1;
    private const float LookInterval = 3;
    public const string OwnKill = "loot its kill";
    public const string FoundBody = "check a body";

    /// <summary>The engine's reason when the game's own calm behaviour, which also searches bodies, wants the bot.</summary>
    private const string GameTakesOver = "native Utility peace";
    private static readonly LootSettings Settings = new();
    private readonly Dictionary<int, State> _states = [];
    private readonly HashSet<IntPtr> _known = [];
    private readonly BodyWatch _bodyWatch = new();
    private float _nextScan;

    public ModuleId Id => ModuleId.Magpie;

    /// <summary>Kills by bots that Outrider may control.</summary>
    public int Kills { get; private set; }

    public LootPace Pace => pace;

    /// <summary>Times a bot was freed from a body whose search did not end.</summary>
    public int Freed { get; private set; }

    /// <summary>Bodies of others that bots saw and decided about, and those they went to.</summary>
    public (int Seen, int Wanted) Found { get; private set; }

    public int Started { get; private set; }

    public int Finished { get; private set; }

    public Dictionary<string, int> Ends { get; } = [];

    /// <summary>How the last visit of each bot ended.</summary>
    public Dictionary<int, string> LastEnd { get; } = [];

    public ActivityRequest? Propose(BotHandle bot, in BotSnapshot snapshot)
    {
        if (snapshot.Protected)
        {
            return null;
        }

        if (!_states.TryGetValue(bot.Id, out State? state))
        {
            _states.Add(bot.Id, state = new State { PlayerId = bot.PlayerId() });
        }

        if (snapshot.NativeDecision == "deadBody" && bot.BodyAtWork() is var body and not 0 && _bodyWatch.IsEnough(bot.Id, body, snapshot.Time))
        {
            bot.LeaveBody();
            Freed++;
        }

        if (snapshot.HasEnemy || snapshot.UnderFire)
        {
            state.CalmSince = null;
            return null;
        }

        state.CalmSince ??= snapshot.Time;
        state.Personality = bot.Personality;
        ScanBodies(bot, snapshot.Time);
        if (state.Active)
        {
            return state.Ended is null ? Request(state) : null;
        }

        if (bot.GoesHome || snapshot.Time < bot.CareUntil)
        {
            return null;
        }

        LookForBody(bot, state, snapshot);
        if (state.Kill is not { } kill || snapshot.Time < state.NextTry)
        {
            return null;
        }

        state.NextTry = snapshot.Time + ScanInterval;
        if (LootRules.IsBusy(snapshot.NativeDecision))
        {
            // The game loots by itself. Whatever it takes, this kill is dealt with.
            state.Kill = snapshot.NativeDecision == "deadBody" ? null : state.Kill;
            return null;
        }

        var view = new KillView(snapshot.Time - state.KilledAt, snapshot.Time - state.CalmSince.Value,
            Vector3.Distance(bot.Position(), kill.Position), bot.Health(), bot.CanSearch(kill), state.Tries);
        if (view.Age > Settings.Memory)
        {
            state.Kill = null;
            return null;
        }

        return LootRules.ShouldGo(view, state.Wait, Settings) ? Request(state) : null;
    }

    public void Start(BotHandle bot, float now)
    {
        State state = _states[bot.Id];
        Started++;
        state.Tries++;
        state.Active = true;
        state.Ended = null;
        state.Searching = false;
        state.Deadline = now + Settings.LongestWalk;
        navigator.Go(bot, state.Kill!.Position, now);
    }

    public string? Tick(BotHandle bot, float now)
    {
        State state = _states[bot.Id];
        if (now >= state.Deadline)
        {
            return state.Ended = state.Searching ? "searched too long" : "walked too long";
        }

        if (!state.Searching)
        {
            JourneyResult trip = navigator.Follow(bot, now).Result;
            if (trip == JourneyResult.Pending)
            {
                bot.LookAhead();
                return null;
            }

            if (trip != JourneyResult.Arrived)
            {
                state.Tries = Settings.MostTries;
                return state.Ended = "no way there";
            }

            if (!bot.CanSearch(state.Kill!))
            {
                return state.Ended = "somebody else is there";
            }

            state.Searching = true;
            state.Deadline = now + Settings.LongestSearch;
            bot.BeginSearch(state.Kill!);
            return null;
        }

        return bot.ContinueSearch() ? null : state.Ended = "looted";
    }

    public void Stop(BotHandle bot, string reason, float now)
    {
        State state = _states[bot.Id];
        string end = state.Ended ?? reason;
        Ends[end] = Ends.GetValueOrDefault(end) + 1;
        LastEnd[bot.Id] = end;
        bool handedOver = state.Searching && end == GameTakesOver;
        if (state.Searching && !handedOver)
        {
            bot.EndSearch(end == "looted");
        }

        // The game goes on with the same search, in the same state.
        if (end == "looted" || handedOver)
        {
            Finished++;
            state.Kill = null;
        }

        state.Active = false;
        state.Searching = false;
        state.NextTry = now + Settings.RetryAfter;
    }

    public void Update(float now)
    {
    }

    public void BotRemoved(BotHandle bot, bool died, float now) => _states.Remove(bot.Id);

    public void RaidEnded(float now)
    {
    }

    private static ActivityRequest Request(State state) => new(ModuleId.Magpie, Activity.Looting, state.IsFound ? FoundBody : OwnKill);

    /// <summary>A calm bot that comes past a body decides once whether it cares.</summary>
    private void LookForBody(BotHandle bot, State state, in BotSnapshot snapshot)
    {
        if (state.Kill is not null || snapshot.Time < state.NextLook || !NativeLayers.IsPatrol(snapshot.NativeLayer) || bot.Bodies() is not { } bodies)
        {
            return;
        }

        state.NextLook = snapshot.Time + LookInterval;
        Vector3 here = bot.Position();
        for (int i = 0; i < bodies.Count; i++)
        {
            DeadBody body = bodies[i];
            if (body is null || Vector3.Distance(here, body.Position) > Settings.SeesBodyWithin || state.Judged.Contains(body.Pointer)
                || !Muster.IsInSight(here, body.Position) || !bot.CanSearch(body))
            {
                continue;
            }

            state.Judged.Add(body.Pointer);
            bool wanted = LootRules.WantsToCheck(state.Personality, bot.Group == BotGroup.Scav, UnityEngine.Random.value);
            Found = (Found.Seen + 1, Found.Wanted + (wanted ? 1 : 0));
            if (wanted)
            {
                Remember(state, body, snapshot.Time, found: true);
                return;
            }
        }
    }

    private static void Remember(State state, DeadBody body, float now, bool found)
    {
        state.Kill = body;
        state.IsFound = found;
        state.KilledAt = now;
        state.Tries = 0;
        state.Wait = LootRules.Wait(state.Personality, UnityEngine.Random.value);
    }

    /// <summary>Looks for new bodies once a second, in the game's own list, and remembers who did it.</summary>
    private void ScanBodies(BotHandle bot, float now)
    {
        if (now < _nextScan || bot.Bodies() is not { } bodies)
        {
            return;
        }

        _nextScan = now + ScanInterval;
        for (int i = 0; i < bodies.Count; i++)
        {
            DeadBody body = bodies[i];
            if (body is null || !_known.Add(body.Pointer) || body.Player is not { } dead || dead == null || dead.LastAggressor is not { } killer)
            {
                continue;
            }

            foreach (State state in _states.Values)
            {
                if (state.PlayerId == killer.Id)
                {
                    Kills++;
                    state.Judged.Add(body.Pointer);
                    if (!state.Active)
                    {
                        Remember(state, body, now, found: false);
                    }
                }
            }
        }
    }

    private sealed class State
    {
        /// <summary>The game's number for the bot as a player.</summary>
        public int PlayerId;
        public Personality Personality = new(PersonalityProfile.Tactical, 50, 50, 50, 50);
        public DeadBody? Kill;

        /// <summary>Somebody else killed this one.</summary>
        public bool IsFound;
        public HashSet<IntPtr> Judged { get; } = [];
        public float NextLook;
        public float KilledAt;
        public float? CalmSince;
        public float Wait;
        public int Tries;
        public float NextTry;
        public bool Active;
        public bool Searching;
        public float Deadline;
        public string? Ended;
    }
}
