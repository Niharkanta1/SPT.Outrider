using Outrider.Core;
using UnityEngine;
using UnityEngine.AI;

namespace Outrider.Plugin;

/// <summary>
/// Gives calm bots a reason to be somewhere. PMC groups travel between places of the map; scavs stay near the place where they appeared.
/// Acts only while the game's own patrol would run, so fights, sounds, looting and healing always come first.
/// </summary>
internal sealed class Errand(PluginSettings settings, Navigator navigator, Action<string> note) : IBotModule
{
    private const float SettleTime = 25;
    private const float SettleSpread = 60;
    private const float SampleRadius = 3;
    private const float LookTime = 3.5f;
    private const float StrollRadius = 8;
    private const float RestAtLeast = 20;
    private const float RestSpread = 60;
    private const float KeepPlaceFor = 300;
    private const float TryAgain = 15;
    private readonly Dictionary<int, State> _states = [];
    private readonly Dictionary<string, ErrandPlace> _ids = [];
    private readonly PostSettings _post = new(settings.ScavLeash.Value);
    private ErrandPlanner? _planner;

    public ModuleId Id => ModuleId.Errand;

    public IReadOnlyList<ErrandPlace> Places => _planner?.Places ?? [];

    public PostSettings Post => _post;

    public int Trips { get; private set; }

    public int Reached { get; private set; }

    public int Unreachable { get; private set; }

    public int ReturnsToPost { get; private set; }

    /// <summary>Farthest that a scav was seen from its post while calm.</summary>
    public float FarthestCalmScav { get; private set; }

    /// <summary>Times a bot would have set out while the game had put it to sleep far from every player.</summary>
    public int Asleep { get; private set; }

    /// <summary>Call while the raid loads: it searches the whole map.</summary>
    public void Prepare()
    {
        _planner = new ErrandPlanner(PlaceFinder.Find(_ids), new ErrandSettings(), () => UnityEngine.Random.value);
        note($"Errand found {_planner.Places.Count(place => place.Kind == PlaceKind.Task)} task places and {_planner.Places.Count(place => place.Kind == PlaceKind.Zone)} bot zones.");
    }

    /// <summary>Marks where this machine's player has something to do. Reads tasks only, never where the player is.</summary>
    public void UseTasksOf(EFT.Player player)
    {
        HashSet<string> wanted = PlaceFinder.TaskIds(player);
        var marked = new HashSet<string>();
        foreach (string id in wanted)
        {
            if (_ids.TryGetValue(id, out ErrandPlace? place))
            {
                place.Kind = PlaceKind.PlayerTask;
                marked.Add(place.Name);
            }
        }

        note($"Errand: your open tasks name {wanted.Count} places, {marked.Count} of them on this map: {string.Join(", ", marked)}");
    }

    /// <summary>For the scripted test: sets off at once, to this place or back to its post.</summary>
    public void SendNow(BotHandle bot, ErrandPlace? place, float now)
    {
        if (!_states.TryGetValue(bot.Id, out State? state))
        {
            _states.Add(bot.Id, state = new State());
        }

        LeavePlace(state, now);
        state.Place = place;
        state.PlaceUntil = now + KeepPlaceFor;
        state.NextTry = now;
    }

    public ActivityRequest? Propose(BotHandle bot, in BotSnapshot snapshot)
    {
        if (snapshot.Protected)
        {
            return null;
        }

        State state = StateOf(bot, snapshot);
        if (state.Active)
        {
            return state.Ended is null && !snapshot.HasEnemy && !snapshot.UnderFire ? Request(state) : null;
        }

        if (snapshot.HasEnemy || snapshot.UnderFire || !NativeLayers.IsPatrol(snapshot.NativeLayer))
        {
            return null;
        }

        if (bot.Group == BotGroup.Scav)
        {
            float distance = snapshot.Position.DistanceTo(bot.Home);
            FarthestCalmScav = Math.Max(FarthestCalmScav, distance);
            state.Guards |= _post.TooFar(distance);
            return state.Guards && snapshot.Time >= state.NextTry ? Request(state) : null;
        }

        if (bot.Group != BotGroup.Pmc || _planner is null || snapshot.Time < state.NextTry || bot.HasLeader()
            || snapshot.NativeDecision is "goToLootPointNode" or "deadBody")
        {
            return null;
        }

        if (bot.IsAsleep())
        {
            Asleep++;
            state.NextTry = snapshot.Time + TryAgain;
            return null;
        }

        if (state.Place is not null && snapshot.Time > state.PlaceUntil)
        {
            LeavePlace(state, snapshot.Time);
        }

        state.Place ??= _planner.Choose(bot.Id, snapshot.Position, snapshot.Time);
        if (state.Place is null)
        {
            state.NextTry = snapshot.Time + TryAgain;
            return null;
        }

        state.PlaceUntil = snapshot.Time + KeepPlaceFor;
        return Request(state);
    }

    public void Start(BotHandle bot, float now)
    {
        State state = _states[bot.Id];
        state.Active = true;
        state.Ended = null;
        state.There = false;
        if (state.Guards)
        {
            ReturnsToPost++;
            navigator.Go(bot, NextPost(bot), now);
        }
        else
        {
            Trips++;
            navigator.Go(bot, ToUnity(state.Place!.Position), now);
        }

        state.Walking = true;
    }

    public string? Tick(BotHandle bot, float now)
    {
        State state = _states[bot.Id];
        if (state.Walking)
        {
            JourneyResult trip = navigator.Follow(bot, now).Result;
            if (trip == JourneyResult.Pending)
            {
                bot.LookAhead();
                return null;
            }

            state.Walking = false;
            if (trip != JourneyResult.Arrived && !state.There)
            {
                return state.Ended = NoWay(state, bot);
            }

            Settle(state, now);
            return null;
        }

        if (now >= state.StayUntil && !state.Guards)
        {
            LeavePlace(state, now);
            return state.Ended = "errand done";
        }

        if (now >= state.NextStroll)
        {
            Stroll(state, bot, now);
        }
        else if (now >= state.NextLook)
        {
            state.NextLook = now + LookTime + UnityEngine.Random.value;
            bot.LookTo(Quaternion.Euler(0, UnityEngine.Random.Range(-110f, 110f), 0) * bot.LookDirection());
        }

        return null;
    }

    public void Stop(BotHandle bot, string reason, float now)
    {
        State state = _states[bot.Id];
        state.Active = false;
        state.Walking = false;
        state.PlaceUntil = now + KeepPlaceFor;
        state.NextTry = now + reason switch
        {
            // The game gets the bot for a while, so that it also loots and rests in its own way.
            "errand done" => RestAtLeast + (UnityEngine.Random.value * RestSpread),
            "no way there" => Math.Min(5 * state.Failures * state.Failures, 120),
            _ => 3,
        };
    }

    public void Update(float now)
    {
    }

    public void BotRemoved(BotHandle bot, bool died, float now)
    {
        if (_states.Remove(bot.Id, out State? state))
        {
            LeavePlace(state, now);
        }
    }

    public void RaidEnded(float now)
    {
    }

    private static ActivityRequest Request(State state) =>
        new(ModuleId.Errand, Activity.Objective, state.Guards ? "back to its post" : $"go to {state.Place!.Name}");

    private State StateOf(BotHandle bot, in BotSnapshot snapshot)
    {
        if (!_states.TryGetValue(bot.Id, out State? state))
        {
            state = new State { NextTry = snapshot.Time + SettleTime + (UnityEngine.Random.value * SettleSpread) };
            _states.Add(bot.Id, state);
        }

        return state;
    }

    private void Settle(State state, float now)
    {
        state.Failures = 0;
        if (!state.There)
        {
            state.There = true;
            float stay = 20 + (UnityEngine.Random.value * 40);
            if (state.Place is { } place && !state.Guards)
            {
                Reached++;
                _planner!.Arrived(place);
                state.Visited = true;
                stay = place.Kind == PlaceKind.PlayerTask ? stay * 3 : stay;
            }

            state.StayUntil = now + stay;
        }

        state.NextLook = now + 1;
        state.NextStroll = now + (state.Guards ? 25 : 10) + (UnityEngine.Random.value * 25);
    }

    /// <summary>A few steps, so that nobody stands like a statue.</summary>
    private void Stroll(State state, BotHandle bot, float now)
    {
        state.NextStroll = now + 15;
        Vector3 goal = state.Guards ? NextPost(bot) : ToUnity(state.Place!.Position) + Around(StrollRadius);
        if (NavMesh.SamplePosition(goal, out NavMeshHit ground, SampleRadius, NavMesh.AllAreas))
        {
            navigator.Go(bot, ground.position, now);
            state.Walking = true;
        }
    }

    private string NoWay(State state, BotHandle bot)
    {
        Unreachable++;
        state.Failures++;
        if (state.Place is { } place && !state.Guards)
        {
            _planner!.Unreachable(place, bot.Id);
            state.Place = null;
            state.Visited = false;
        }

        return "no way there";
    }

    private void LeavePlace(State state, float now)
    {
        if (state.Place is { } place)
        {
            _planner?.Done(place, now, state.Visited);
            state.Place = null;
            state.Visited = false;
        }
    }

    private Vector3 NextPost(BotHandle bot)
    {
        Vector3 home = ToUnity(bot.Home);
        return NavMesh.SamplePosition(home + Around(_post.GuardRadius), out NavMeshHit ground, SampleRadius, NavMesh.AllAreas) ? ground.position : home;
    }

    private static Vector3 Around(float radius)
    {
        float angle = UnityEngine.Random.value * Mathf.PI * 2;
        float distance = radius * (0.3f + (0.7f * UnityEngine.Random.value));
        return new Vector3(Mathf.Cos(angle) * distance, 0, Mathf.Sin(angle) * distance);
    }

    private static Vector3 ToUnity(Vec3 point) => new(point.X, point.Y, point.Z);

    private sealed class State
    {
        public int Failures;
        public bool Visited;
        public bool Guards;
        public ErrandPlace? Place;
        public float PlaceUntil;
        public bool Active;
        public bool Walking;
        public bool There;
        public string? Ended;
        public float NextTry;
        public float StayUntil;
        public float NextLook;
        public float NextStroll;
    }
}
