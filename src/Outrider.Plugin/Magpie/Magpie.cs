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

    /// <summary>Distant bots are asked only every few seconds.</summary>
    private const float HoldFor = 6;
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

    /// <summary>Times a bot left a body because it was shot at.</summary>
    public int Dropped { get; private set; }

    /// <summary>Bodies of others that bots saw and decided about, and those they went to.</summary>
    public (int Seen, int Wanted) Others { get; private set; }

    /// <summary>PMCs killed by PMCs and player scavs, trips of the killers to them, and searches to the end.</summary>
    public (int Kills, int Visits, int Searched) Prizes { get; private set; }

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
            if (snapshot.UnderFire && snapshot.NativeDecision == "deadBody")
            {
                // The game goes on searching until the bot knows who shoots.
                bot.LeaveBody();
                Dropped++;
            }

            state.CalmSince = null;
            return null;
        }

        state.CalmSince ??= snapshot.Time;
        state.Personality = bot.Personality;
        state.IsPmc = bot.Wanders;
        ScanBodies(bot, snapshot.Time);
        if (state.Active)
        {
            return state.Ended is null ? Request(state) : null;
        }

        if (bot.GoesHome || snapshot.Time < bot.CareUntil)
        {
            return null;
        }

        // The game loots by itself. Whatever it takes, that body is dealt with; others still wait.
        if (snapshot.NativeDecision == "deadBody" && bot.BodyAtWork() is var searched and not 0)
        {
            state.Bodies.RemoveAll(entry => entry.Body.Pointer == searched);
        }

        LookForBody(bot, state, snapshot);
        if (state.Bodies.Count == 0 || snapshot.Time < state.NextTry)
        {
            return null;
        }

        state.NextTry = snapshot.Time + ScanInterval;
        float now = snapshot.Time;
        state.Bodies.RemoveAll(entry => now - entry.Since > LootRules.Memory(entry.Prize, Settings) || entry.Tries >= Settings.MostTries);
        float calm = snapshot.Time - state.CalmSince.Value;
        (Found Body, KillView View)? best = null;
        foreach (Found entry in state.Bodies)
        {
            var view = new KillView(now - entry.Since, calm, Vector3.Distance(bot.Position(), entry.Body.Position), bot.Health(), bot.CanSearch(entry.Body), entry.Tries, entry.Prize);
            if (LootRules.IsPossible(view, Settings) && (best is not { } other || (entry.Prize, -view.Distance).CompareTo((other.Body.Prize, -other.View.Distance)) > 0))
            {
                best = (entry, view);
            }
        }

        if (best is not { } choice)
        {
            return null;
        }

        if (LootRules.HoldsErrand(choice.View, choice.Body.Wait, Settings))
        {
            bot.LootsUntil = snapshot.Time + HoldFor;
        }

        if (LootRules.IsBusy(snapshot.NativeDecision) || !LootRules.ShouldGo(choice.View, choice.Body.Wait, Settings))
        {
            return null;
        }

        state.Kill = choice.Body;
        return Request(state);
    }

    public void Start(BotHandle bot, float now)
    {
        State state = _states[bot.Id];
        Started++;
        state.Kill!.Tries++;
        Prizes = state.Kill.Prize ? Prizes with { Visits = Prizes.Visits + 1 } : Prizes;
        state.Active = true;
        state.Ended = null;
        state.Searching = false;
        state.Deadline = now + Settings.LongestWalk;
        navigator.Travel(bot, state.Kill.Body.Position, now);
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
                state.Kill!.Tries = Settings.MostTries;
                return state.Ended = "no way there";
            }

            if (!bot.CanSearch(state.Kill!.Body))
            {
                return state.Ended = "somebody else is there";
            }

            state.Searching = true;
            state.Deadline = now + Settings.LongestSearch;
            bot.BeginSearch(state.Kill!.Body);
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
            Prizes = state.Kill is { Prize: true } ? Prizes with { Searched = Prizes.Searched + 1 } : Prizes;
            state.Bodies.Remove(state.Kill!);
        }

        state.Active = false;
        state.Searching = false;
        state.NextTry = now + (state.Kill is { Prize: true } ? Settings.PrizeRetryAfter : Settings.RetryAfter);
        state.Kill = null;
    }

    public void Update(float now)
    {
    }

    public void BotRemoved(BotHandle bot, bool died, float now) => _states.Remove(bot.Id);

    public void RaidEnded(float now)
    {
    }

    /// <summary>The noise of its own fight, or the game's looting elsewhere, does not call a bot away from a PMC it killed. An enemy or a shot at it does.</summary>
    private static ActivityRequest Request(State state) =>
        new(ModuleId.Magpie, Activity.Looting, state.Kill is { ByOther: true } ? FoundBody : OwnKill, state.Kill is { Prize: true });

    /// <summary>A calm bot that comes past a body decides once whether it cares.</summary>
    private void LookForBody(BotHandle bot, State state, in BotSnapshot snapshot)
    {
        if (state.Bodies.Count > 0 || snapshot.Time < state.NextLook || !NativeLayers.IsPatrol(snapshot.NativeLayer) || bot.Bodies() is not { } bodies)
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
            Others = (Others.Seen + 1, Others.Wanted + (wanted ? 1 : 0));
            if (wanted)
            {
                state.Bodies.Add(new Found(body, snapshot.Time, LootRules.Wait(state.Personality, UnityEngine.Random.value), byOther: true, prize: false));
                return;
            }
        }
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
                    bool prize = state.IsPmc && dead.Side != EPlayerSide.Savage;
                    Prizes = prize ? Prizes with { Kills = Prizes.Kills + 1 } : Prizes;
                    state.Bodies.Add(new Found(body, now, LootRules.WaitAtKill(state.Personality, UnityEngine.Random.value), byOther: false, prize));
                }
            }
        }
    }

    /// <param name="byOther">Somebody else killed this one.</param>
    /// <param name="prize">A PMC that the bot killed itself.</param>
    private sealed class Found(DeadBody body, float since, float wait, bool byOther, bool prize)
    {
        public DeadBody Body { get; } = body;

        public float Since { get; } = since;

        /// <summary>Calm seconds before it goes there.</summary>
        public float Wait { get; } = wait;

        public bool ByOther { get; } = byOther;

        public bool Prize { get; } = prize;

        public int Tries { get; set; }
    }

    private sealed class State
    {
        /// <summary>The game's number for the bot as a player.</summary>
        public int PlayerId;
        public Personality Personality = new(PersonalityProfile.Tactical, 50, 50, 50, 50);
        public bool IsPmc;

        /// <summary>Bodies it wants to search.</summary>
        public List<Found> Bodies { get; } = [];

        /// <summary>The one it goes to now.</summary>
        public Found? Kill;
        public HashSet<IntPtr> Judged { get; } = [];
        public float NextLook;
        public float? CalmSince;
        public float NextTry;
        public bool Active;
        public bool Searching;
        public float Deadline;
        public string? Ended;
    }
}
