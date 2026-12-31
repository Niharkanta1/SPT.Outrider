using EFT;
using EFT.Interactive;
using EFT.SynchronizableObjects;
using Outrider.Core;
using UnityEngine;
using UnityEngine.AI;

namespace Outrider.Plugin;

/// <summary>
/// Gives calm bots a reason to be somewhere. PMC groups loot, do tasks and hunt; snipers watch from high places; scavs mostly guard
/// the place where they appeared. Fights, wounds and near noises always come first; old and distant noises do not.
/// </summary>
internal sealed class Errand(PluginSettings settings, Navigator navigator, AICoversData? map, CoverMap covers, Departures departures, Action<string> note) : IBotModule
{
    private const float SettleTime = 10;
    private const float SettleSpread = 30;

    /// <summary>PMCs come from the edge of the map. They look round briefly, then head for the busy places without long stops.</summary>
    private const float PmcSettleTime = 3;
    private const float PmcSettleSpread = 7;
    private const float InwardsFor = 600;
    private const float BusyFrom = 0.5f;
    private const float InwardLoot = 25;
    private const float InwardLootSpread = 25;
    private const float SampleRadius = 3;
    private const float LookTime = 3.5f;
    private const float StrollRadius = 8;
    private const float HuntRadius = 20;
    private const float ShortBreak = 3;
    private const float KeepPlaceFor = 300;
    private const float TryAgain = 15;

    /// <summary>All exits are closed: look again after this long.</summary>
    private const float NextExitLook = 30;

    /// <summary>Seconds that the game may loot around a place before the bot gets its next goal.</summary>
    private const float LootAtLeast = 60;
    private const float LootSpread = 80;
    private const float DutyAtLeast = 90;
    private const float DutySpread = 150;
    private const float FarthestMove = 200;
    private const float CalmAfterHit = 20;

    /// <summary>Seconds that a PMC may stand around when the game finds nothing more to loot.</summary>
    private const float IdleLimit = 6;

    /// <summary>The game has filled its loot by then, and all bosses of the start are there.</summary>
    private const float ReadLootAt = 8;
    private const float WatchInterval = 10;
    private const float ZoneInterval = 2;
    private const float AirdropLasts = 900;

    /// <summary>An airdrop is about as big as this many cells; decides how long a bot kneels at it.</summary>
    private const int CrateCells = 60;
    private const int SearchersPerCrate = 2;
    private const float LeaveTogether = 40;
    private const float VisitWithin = 450;
    private readonly Dictionary<int, State> _states = [];
    private readonly Dictionary<string, ErrandPlace> _ids = [];
    private readonly Dictionary<ErrandPlace, AILootPointsCluster> _clusters = [];
    private readonly Dictionary<IntPtr, (Vector3 Place, bool Known)> _airdrops = [];
    private readonly List<(ErrandPlace Place, float Until)> _shortLived = [];

    /// <summary>Airdrops and when they came to lie.</summary>
    private readonly List<(ErrandPlace Place, float Since)> _landed = [];
    private readonly PostSettings _post = new(settings.ScavLeash.Value);
    private readonly GoalShares _goals = settings.ReadGoals();
    private readonly DutyShares _duties = settings.ReadDuties();
    private readonly LootTime _lootTime = new(settings.LootTime.Value);
    private readonly Dictionary<ErrandPlace, LootableContainer> _crates = [];
    private readonly VisitClock _visits = new(() => UnityEngine.Random.value);
    private ErrandPlanner? _planner;
    private bool _lootRead;
    private float _nextWatch;
    private float _nextZones;
    private readonly List<ErrandPlace> _zones = [];

    public ModuleId Id => ModuleId.Errand;

    public IReadOnlyList<ErrandPlace> Places => _planner?.Places ?? [];

    public PostSettings Post => _post;

    public int Trips { get; private set; }

    public int Reached { get; private set; }

    /// <summary>Times a bot went on with a trip that something had interrupted.</summary>
    public int GoesOn { get; private set; }

    /// <summary>What stopped bots on their way.</summary>
    public Dictionary<string, int> Stops { get; } = [];

    public int Unreachable { get; private set; }

    public int ReturnsToPost { get; private set; }

    /// <summary>Farthest that a scav was seen from its post while calm.</summary>
    public float FarthestCalmScav { get; private set; }

    /// <summary>Times a bot would have set out while the game had put it to sleep far from every player.</summary>
    public int Asleep { get; private set; }

    /// <summary>Trips begun and finished, by what the bot was out for.</summary>
    public Dictionary<string, (int Begun, int Reached)> Purposes { get; } = [];

    /// <summary>Old noises that bots stopped waiting for, and distant ones that did not stop a bot on its way.</summary>
    public (int Old, int Distant) Noises { get; private set; }

    public Departures Departures => departures;

    /// <summary>PMCs and player scavs that came shortly before everybody goes home.</summary>
    public int LateOnes { get; private set; }

    /// <summary>Times a bot went home although it remembered an enemy.</summary>
    public int BrokeOff { get; private set; }

    /// <summary>Times a member of a group went after its leader.</summary>
    public int CatchUps { get; private set; }

    /// <summary>Times a member stayed with its leader, because the game had led it away again at once.</summary>
    public int Stays { get; private set; }

    /// <summary>Times a leader waited on its way for members far behind, and the seconds it took.</summary>
    public int Waits { get; private set; }

    public float WaitSeconds { get; private set; }

    /// <summary>Waits that ended because everybody was close again.</summary>
    public int WaitsWorked { get; private set; }

    /// <summary>Metres between calm members of PMC groups and their leader.</summary>
    public SampleStats Gaps { get; } = new();

    /// <summary>Seconds after which PMC groups first stood at a busy place.</summary>
    public SampleStats BusyAfter { get; } = new();

    /// <summary>Airdrops that came down, and how bots' visits to their containers ended.</summary>
    public int Airdrops { get; private set; }

    /// <summary>Groups and single PMCs that set out for an airdrop because they saw it come down.</summary>
    public int SentToAirdrops { get; private set; }

    public Dictionary<string, int> CrateEnds { get; } = [];

    /// <summary>How the last search of a container ended, per bot.</summary>
    public Dictionary<int, string> LastCrate { get; } = [];

    /// <summary>Hot zones on this map, built-in ones and those of the user.</summary>
    public int HotSpotsUsed { get; private set; }

    /// <summary>PMCs that were at each hot zone, for whatever reason. Many get there fighting, so that their trip never ends.</summary>
    public Dictionary<string, HashSet<int>> ZoneGuests { get; } = [];

    public int VisitsSent { get; private set; }

    /// <summary>Times a PMC set out again early, because nothing was left to loot.</summary>
    public int CutShort { get; private set; }

    /// <summary>Call while the raid loads: it searches the whole map.</summary>
    public void Prepare(IReadOnlyList<HotSpot> hotSpots)
    {
        _planner = new ErrandPlanner(PlaceFinder.Find(_ids, covers), new ErrandSettings(), () => UnityEngine.Random.value);
        int unusable = hotSpots.Count(spot => !AddHotSpot(spot));
        if (hotSpots.Count > 0)
        {
            note($"Errand: {hotSpots.Count} hot zones, {unusable} of them where bots cannot walk");
        }

        note($"Errand found {Count(PlaceKind.Task)} task places, {Count(PlaceKind.Zone)} bot zones and {Count(PlaceKind.Overlook)} high places.");
    }

    /// <returns>False when bots cannot walk there.</returns>
    public bool AddHotSpot(HotSpot spot)
    {
        if (_planner is null || HotSpots.Ground(spot) is not { } ground)
        {
            return false;
        }

        var zone = new ErrandPlace(Places.Count, spot.Name, BotHandle.ToCore(ground)) { Kind = PlaceKind.Favourite, Weight = spot.Weight, Hot = true };
        _planner.Add(zone);
        _zones.Add(zone);
        HotSpotsUsed++;
        return true;
    }

    /// <summary>Marks where this machine's player has something to do. Reads tasks only, never where the player is.</summary>
    public void UseTasksOf(Player player)
    {
        PlaceFinder.TaskNeeds needs = PlaceFinder.ReadTasks(player);
        var marked = new HashSet<string>();
        foreach (string id in needs.Places)
        {
            if (_ids.TryGetValue(id, out ErrandPlace? place))
            {
                place.Kind = PlaceKind.PlayerTask;
                marked.Add(place.Name);
            }
        }

        foreach ((string name, Vec3 position) in PlaceFinder.FindTaskItems(needs.Items))
        {
            _planner!.Add(new ErrandPlace(_planner.Places.Count, name, position) { Kind = PlaceKind.PlayerTask });
            marked.Add(name);
        }

        note($"Errand: your open tasks name {needs.Places.Count} places and {needs.Items.Count} items, {marked.Count} of them on this map: {string.Join(", ", marked)}");
    }

    /// <summary>PMCs know where a boss lives, not where he is.</summary>
    public void BossArrived(BotHandle boss)
    {
        Vector3 home = ToUnity(boss.Home);
        if (_planner is not null && Places.All(place => place.Kind != PlaceKind.Boss || place.Position.DistanceTo(boss.Home) > 40)
            && NavMesh.SamplePosition(home, out NavMeshHit ground, SampleRadius, NavMesh.AllAreas))
        {
            _planner.Add(new ErrandPlace(Places.Count, $"home of {boss.BotType}", BotHandle.ToCore(ground.position)) { Kind = PlaceKind.Boss });
        }
    }

    /// <summary>Sets off at once, to this place or back to its post.</summary>
    public void SendNow(BotHandle bot, ErrandPlace? place, float now, Goal goal = Goal.Quest)
    {
        if (!_states.TryGetValue(bot.Id, out State? state))
        {
            _states.Add(bot.Id, state = new State(bot));
        }

        LeavePlace(state, now);
        state.Place = place;
        state.Goal = place?.Kind == PlaceKind.Exit ? Goal.Leave : goal;
        state.Duty = Duty.Guard;
        state.DutyUntil = now + KeepPlaceFor;
        state.PlaceUntil = now + KeepPlaceFor;
        state.NextTry = now;
    }

    public ActivityRequest? Propose(BotHandle bot, in BotSnapshot snapshot)
    {
        if (snapshot.Protected || bot.Staged || bot.Group is not (BotGroup.Pmc or BotGroup.Scav) || departures.Left.ContainsKey(bot.Id))
        {
            return null;
        }

        State state = StateOf(bot, snapshot);
        bool leaving = bot.Wanders && IsLeaving(bot, state, snapshot.Time);
        bool breaksOff = leaving && snapshot.HasEnemy && BreaksOff(bot, snapshot);
        if (state.Active)
        {
            if (leaving && !state.Following && state.Place is not { Kind: PlaceKind.Exit } && !bot.HasLeader() && departures.AnyOpen(state.ClosedExits))
            {
                state.Ended ??= "time to go home";
            }

            if (state.Following && LeaderOf(bot) is null)
            {
                return null;
            }

            bool goesOn = !snapshot.HasEnemy || (breaksOff && (state.Following ? state.FollowsHome : state.Goal == Goal.Leave));
            return state.Ended is null && goesOn && !snapshot.UnderFire ? Request(state) : null;
        }

        bot.GoesHome = leaving;
        state.BreaksOff = breaksOff && !SearchRules.IsBusy(snapshot.NativeDecision);
        state.Calm = (!snapshot.HasEnemy || state.BreaksOff) && !snapshot.UnderFire;
        if (!state.Calm)
        {
            state.NoiseSince = null;
            return null;
        }

        WatchNoise(bot, state, snapshot);
        bool sent = NativeLayers.IsSent(snapshot.NativeLayer) && bot.Wanders && bot.HasLeader();
        if (!(NativeLayers.IsPatrol(snapshot.NativeLayer) || sent || state.BreaksOff) || snapshot.Time < bot.CareUntil || (snapshot.Time < bot.LootsUntil && !leaving))
        {
            return null;
        }

        return bot.Wanders ? ProposeForPmc(bot, state, snapshot) : ProposeForScav(bot, state, snapshot);
    }

    public void Start(BotHandle bot, float now)
    {
        State state = _states[bot.Id];
        state.Active = true;
        state.Ended = null;
        state.There = false;
        BrokeOff += state.BreaksOff ? 1 : 0;
        if (state.Following)
        {
            CatchUps++;
            bot.Hurries = true;
            state.NextWay = 0;
            state.StaysUntil = null;
            return;
        }

        bot.Hurries = state.Hurried && state.Place is not null;
        if (state.Place is { } place)
        {
            Begin(state);
            navigator.Travel(bot, ToUnity(place.Position), now);
        }
        else
        {
            ReturnsToPost++;
            navigator.Travel(bot, NextPost(bot), now);
        }

        state.Walking = true;
        state.WaitingSince = null;
    }

    public string? Tick(BotHandle bot, float now)
    {
        State state = _states[bot.Id];
        (float Distance, bool Danger)? noise = bot.ReadNoise();
        state.NoiseNear = noise is { } heard && Matters(bot, state, heard, now);
        if (noise is not null && !state.NoiseNear)
        {
            bot.ForgetNoise();
            Noises = Noises with { Distant = Noises.Distant + 1 };
        }

        if (state.Following)
        {
            return state.Ended = Follow(bot, state, now);
        }

        if (state.Walking)
        {
            if (WaitsForMembers(bot, state, now))
            {
                return null;
            }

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

            return Settle(state, bot, now);
        }

        if (state.Crate is { } crate)
        {
            if (crate.Tick(now) is not { } end)
            {
                return null;
            }

            EndCrate(state, end);
            LeavePlace(state, now);
            return state.Ended = "errand done";
        }

        if (state.Place is { Kind: PlaceKind.Exit } exit && now >= state.StayUntil)
        {
            if (departures.SwitchAt(exit) is not null)
            {
                // The way to the exit itself begins with the next proposal.
                ErrandPlace opened = departures.SwitchOn(bot, exit, now);
                LeavePlace(state, now);
                state.Place = opened;
                state.Goal = Goal.Leave;
                return state.Ended = "switched on an exit";
            }

            if (!departures.IsOpen(exit) && departures.WaitsForSwitch(bot, exit, now))
            {
                state.StayUntil = now + 1;
                return null;
            }

            if (!departures.IsOpen(exit))
            {
                return state.Ended = NoWay(state, bot);
            }

            if (!departures.MayVanish(bot, exit))
            {
                state.StayUntil = now + 1;
                return null;
            }

            LeaveRaid(bot, state, exit);
            return state.Ended = "left the raid";
        }

        if (state.Place is null ? now >= state.DutyUntil : now >= state.StayUntil)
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
            bool watches = state.Place is { Kind: PlaceKind.Overlook };
            state.NextLook = now + (LookTime * (watches ? 2 : 1)) + UnityEngine.Random.value;
            bot.LookTo(Quaternion.Euler(0, UnityEngine.Random.Range(watches ? -60f : -110f, watches ? 60f : 110f), 0) * bot.LookDirection());
        }

        return null;
    }

    public void Stop(BotHandle bot, string reason, float now)
    {
        State state = _states[bot.Id];
        if (state.Crate is { } crate)
        {
            crate.Cancel();
            EndCrate(state, reason);
        }

        if (state.Crouched)
        {
            state.Crouched = false;
            bot.StandUp();
        }

        if (state is { Walking: true, There: false, Following: false, Place: not null })
        {
            Stops[reason] = Stops.GetValueOrDefault(reason) + 1;
        }

        state.Active = false;
        state.Walking = false;
        state.Following = false;
        state.NoiseNear = false;
        bot.Hurries = false;
        state.PlaceUntil = now + KeepPlaceFor;
        state.Looting = reason == "loot here";
        state.IdleSince = null;
        state.NextTry = now + reason switch
        {
            // The game loots there by itself.
            "loot here" when state.Inwards => InwardLoot + (UnityEngine.Random.value * InwardLootSpread),
            "loot here" => LootAtLeast + (UnityEngine.Random.value * LootSpread),
            "no way there" => Math.Min(5 * state.Failures * state.Failures, 120),
            _ => ShortBreak,
        };
    }

    public void Update(float now)
    {
        departures.Update(now);
        if (now >= _nextZones)
        {
            _nextZones = now + ZoneInterval;
            WatchZones(now);
        }

        if (_planner is null || now < _nextWatch)
        {
            return;
        }

        _nextWatch = now + WatchInterval;
        if (!_lootRead && now >= ReadLootAt)
        {
            _lootRead = true;
            ReadLoot();
        }

        foreach ((ErrandPlace place, AILootPointsCluster cluster) in _clusters)
        {
            place.Gone = cluster.Looted;
        }

        foreach ((ErrandPlace place, float until) in _shortLived)
        {
            place.Gone |= now > until;
        }

        WatchAirdrops(now);
        SendToAirdrops(now);
        SendVisitors(now);
    }

    public void BotRemoved(BotHandle bot, bool died, float now)
    {
        if (_states.Remove(bot.Id, out State? state))
        {
            if (died && state.Place is { Kind: PlaceKind.Exit } exit)
            {
                departures.Tell(bot, exit.Name, "died on the way", now);
            }

            // The bot is gone, so its search must not be touched any more.
            state.Crate = null;
            LeavePlace(state, now);
        }
    }

    public void RaidEnded(float now)
    {
    }

    private bool IsLeaving(BotHandle bot, State state, float now) => state.Place is { Kind: PlaceKind.Exit }
        || (!(state.Place is { Kind: PlaceKind.Airdrop, Gone: false } && !departures.IsLastCall(now)) && state.ClosedExits.Count < ExitRules.MostTries && now >= state.NextExit && departures.IsTime(bot, state.Arrived, now));

    /// <summary>A bot that goes home does not wait for an enemy that it lost.</summary>
    private static bool BreaksOff(BotHandle bot, in BotSnapshot snapshot)
    {
        if (snapshot.EnemyVisible || snapshot.UnderFire || bot.ReadKnowledge(snapshot.Time) is not { } known)
        {
            return false;
        }

        float seen = known.SinceOwn >= 0 ? Math.Min(known.SinceOwn, known.SinceGroup) : known.SinceGroup;
        return ExitRules.BreaksOff(false, false, seen, bot.SinceHit(), snapshot.Position.DistanceTo(known.Believed));
    }

    private ActivityRequest? ProposeForPmc(BotHandle bot, State state, in BotSnapshot snapshot)
    {
        state.IdleSince = snapshot.NativeDecision == "holdPosition" ? state.IdleSince ?? snapshot.Time : null;
        if (snapshot.Time < state.NextTry && state.Looting && snapshot.Time - state.IdleSince >= IdleLimit)
        {
            state.Looting = false;
            state.NextTry = snapshot.Time;
            CutShort++;
        }

        state.Inwards &= snapshot.Time - state.Arrived < InwardsFor;
        if (bot.HasLeader() && LeaderOf(bot) is { } leader)
        {
            float gap = Vector3.Distance(bot.Position(), leader.Position());
            Gaps.Add(gap);
            if (snapshot.Time >= state.NextTry && FollowRules.ShouldFollow(false, gap) && !IsAsleep(bot, state, snapshot.Time))
            {
                state.Following = true;
                state.FollowsHome = bot.GoesHome;
                return Request(state);
            }
        }

        // Who wants to go home no longer waits for a break or for the game's own looting.
        bool exitChosen = state.Place is { Kind: PlaceKind.Exit };
        bool leaving = bot.GoesHome;
        if (_planner is null || (snapshot.Time < state.NextTry && (exitChosen || !leaving)) || bot.HasLeader())
        {
            return null;
        }

        if (!leaving && !state.Inwards && snapshot.NativeDecision is ("goToLootPointNode" or "deadBody"))
        {
            return null;
        }

        if (IsAsleep(bot, state, snapshot.Time))
        {
            return null;
        }

        if (state.Place is not null && snapshot.Time > state.PlaceUntil)
        {
            LeavePlace(state, snapshot.Time);
        }

        if (leaving && !exitChosen)
        {
            if (departures.Choose(bot, snapshot.Position, state.ClosedExits, snapshot.Time) is { } exit)
            {
                LeavePlace(state, snapshot.Time);
                state.Place = exit;
                state.Goal = Goal.Leave;
                state.Waited = 0;
                departures.Began++;
            }
            else
            {
                state.NextExit = snapshot.Time + NextExitLook;
            }
        }

        if (state.BreaksOff && state.Place is not { Kind: PlaceKind.Exit })
        {
            return null;
        }

        if (state.Place is null)
        {
            Goal goal = state.LootNext || state.Late ? Goal.Loot
                : GoalRules.Draw(_goals, bot.GroupSize() > 1, bot.HasSniperRifle() && !state.Inwards, (UnityEngine.Random.value, UnityEngine.Random.value));
            state.LootNext = false;
            if (_planner.Choose(bot.Id, snapshot.Position, snapshot.Time, goal, state.Inwards) is not { } choice)
            {
                state.NextTry = snapshot.Time + TryAgain;
                return null;
            }

            (state.Place, state.Goal) = choice;
            state.Waited = 0;
        }

        state.PlaceUntil = snapshot.Time + KeepPlaceFor;
        return Request(state);
    }

    private ActivityRequest? ProposeForScav(BotHandle bot, State state, in BotSnapshot snapshot)
    {
        float distance = snapshot.Position.DistanceTo(bot.Home);
        FarthestCalmScav = Math.Max(FarthestCalmScav, distance);
        if (snapshot.Time < state.NextTry)
        {
            return null;
        }

        if (state.Place is not null && snapshot.Time > state.PlaceUntil)
        {
            LeavePlace(state, snapshot.Time);
        }

        if (state.Place is null && _post.Leash > 0 && snapshot.Time >= state.DutyUntil)
        {
            state.DutyUntil = snapshot.Time + DutyAtLeast + (UnityEngine.Random.value * DutySpread);
            state.Duty = GoalRules.Draw(_duties, UnityEngine.Random.value);
            if (state.Duty == Duty.Move)
            {
                Vec3 from = snapshot.Position;
                state.Place = IsAsleep(bot, state, snapshot.Time) || bot.HasLeader() ? null : _planner?.Choose(bot.Id, from, snapshot.Time,
                    place => place.Kind is PlaceKind.Loot or PlaceKind.Zone or PlaceKind.Task && place.Position.DistanceTo(from) <= FarthestMove ? 1 : 0);
                state.Goal = Goal.Quest;
                state.Duty = state.Place is null ? Duty.Guard : Duty.Move;
            }

            Tally(state, state.Duty == Duty.Move ? 0 : 1, 0);
        }

        if (state.Place is not null)
        {
            return Request(state);
        }

        return _post.TooFar(distance) || (_post.Leash > 0 && state.Duty == Duty.Guard) ? Request(state) : null;
    }

    private bool IsAsleep(BotHandle bot, State state, float now)
    {
        if (!bot.IsAsleep())
        {
            return false;
        }

        Asleep++;
        state.NextTry = now + TryAgain;
        return true;
    }

    /// <summary>The game lets bots stand still for minutes after a noise. Ours listen for a while, then get on with it.</summary>
    private void WatchNoise(BotHandle bot, State state, in BotSnapshot snapshot)
    {
        if (!NativeLayers.IsNoise(snapshot.NativeLayer))
        {
            if (state.NoiseSince is not null)
            {
                state.ListenedAt = snapshot.Time;
            }

            state.NoiseSince = null;
            state.Listened = false;
            return;
        }

        state.NoiseSince ??= snapshot.Time;
        bool matters = bot.ReadNoise() is not { } noise || Matters(bot, state, noise, snapshot.Time);
        bool goesOn = !matters && (state.Hurried || (bot.HasLeader() && LeaderOf(bot) is { } leader && FollowRules.ShouldFollow(false, Vector3.Distance(bot.Position(), leader.Position()))));
        float patience = NoiseRules.Patience(bot.Personality, !bot.Wanders, state.Listened, matters) * (state.Hurried ? NoiseRules.HurriedPatience : 1);
        if (snapshot.Time - state.NoiseSince >= (goesOn ? 0 : bot.Wanders ? NoiseRules.Settled(patience, state.NoiseSince.Value - state.ListenedAt) : patience)
            && bot.SinceHit() > CalmAfterHit && !bot.IsHealing() && snapshot.NativeDecision != "heal" && bot.ForgetNoise())
        {
            Noises = Noises with { Old = Noises.Old + 1 };
            state.NoiseSince = snapshot.Time;
            state.Listened = true;
            state.ListenedAt = snapshot.Time;
        }
    }

    private static bool Matters(BotHandle bot, State state, (float Distance, bool Danger) noise, float now) => state.Hurried || state.Following
        ? NoiseRules.MattersInHurry(bot.Personality, noise.Distance, now - state.ListenedAt) : NoiseRules.Matters(bot.Personality, noise.Distance, noise.Danger);

    /// <summary>The bot it follows, while that one lives.</summary>
    private BotHandle? LeaderOf(BotHandle bot)
    {
        if (bot.LeaderBody() is not { } body)
        {
            return null;
        }

        foreach (State other in _states.Values)
        {
            if (other.Bot != bot && other.Bot.HasBody(body) && other.Bot.IsAlive())
            {
                return other.Bot;
            }
        }

        return null;
    }

    /// <summary>A leader on a trip stops for a member that fell far behind, for example to treat its wounds.</summary>
    private bool WaitsForMembers(BotHandle bot, State state, float now)
    {
        if (state.Place is not { } place || state.There || now < state.NextWay)
        {
            return state.WaitingSince is not null;
        }

        state.NextWay = now + FollowRules.Interval;
        float gap = 0;
        bool treats = false;
        foreach (State other in _states.Values)
        {
            if (other.Bot != bot && other.Bot.IsAlive() && other.Bot.LeaderBody() is { } body && bot.HasBody(body))
            {
                float distance = Vector3.Distance(bot.Position(), other.Bot.Position());
                gap = Math.Max(gap, distance);
                treats |= distance > FollowRules.FallsBehind && now < other.Bot.CareUntil;
            }
        }

        if (state.WaitingSince is { } since)
        {
            state.Waited += now - since;
            WaitSeconds += now - since;
        }

        bool waits = WaitRules.ShouldWait(state.WaitingSince is not null, gap, treats, state.Waited, place.Kind == PlaceKind.Exit);
        if (waits && state.WaitingSince is null)
        {
            Waits++;
            navigator.Cancel(bot);
            bot.Halt();
        }
        else if (!waits && state.WaitingSince is not null)
        {
            WaitsWorked += WaitRules.ShouldWait(true, gap, treats, 0) ? 0 : 1;
            navigator.Travel(bot, ToUnity(place.Position), now);
        }

        state.WaitingSince = waits ? now : null;
        return waits;
    }

    /// <returns>Why it is over, or null.</returns>
    private string? Follow(BotHandle bot, State state, float now)
    {
        JourneyResult trip = state.Walking ? navigator.Follow(bot, now).Result : JourneyResult.Pending;
        if (state.Walking)
        {
            bot.LookAhead();
        }

        if (trip is not (JourneyResult.Pending or JourneyResult.Arrived))
        {
            return NoWay(state, bot);
        }

        state.Walking &= trip == JourneyResult.Pending;
        if (now < state.NextWay)
        {
            return null;
        }

        state.NextWay = now + FollowRules.Interval;
        if (LeaderOf(bot) is not { } leader)
        {
            return "leader is gone";
        }

        Vector3 there = leader.Position();
        if (!FollowRules.ShouldFollow(true, Vector3.Distance(bot.Position(), there)))
        {
            return StayWith(bot, state, now) ? null : "with its leader";
        }

        if (state.Crouched)
        {
            state.Crouched = false;
            bot.StandUp();
        }

        if (!state.Walking || FollowRules.NeedsNewWay(Vector3.Distance(state.Way, there)))
        {
            state.Way = NavMesh.SamplePosition(there + Around(4), out NavMeshHit ground, SampleRadius, NavMesh.AllAreas) ? ground.position : there;
            state.Walking = true;
            navigator.Travel(bot, state.Way, now, leader);
        }

        return null;
    }

    /// <returns>False when the game may have the member back.</returns>
    private bool StayWith(BotHandle bot, State state, float now)
    {
        if (state.StaysUntil is null)
        {
            state.Returns = FollowRules.WasLedAway(now - state.ReturnedAt) ? state.Returns + 1 : 0;
            state.StaysUntil = now + FollowRules.Stay(state.Returns);
            Stays += state.Returns > 0 ? 1 : 0;
        }

        if (now >= state.StaysUntil)
        {
            state.ReturnedAt = now;
            return false;
        }

        if (state.Walking || !state.Crouched)
        {
            navigator.Cancel(bot);
            bot.Halt();
            bot.SetHeight(0);
            state.Walking = false;
            state.Crouched = true;
        }

        if (now >= state.NextLook)
        {
            state.NextLook = now + LookTime + UnityEngine.Random.value;
            bot.LookTo(Quaternion.Euler(0, UnityEngine.Random.Range(-110f, 110f), 0) * bot.LookDirection());
        }

        return true;
    }

    private void ReadLoot()
    {
        foreach ((ErrandPlace place, AILootPointsCluster cluster) in PlaceFinder.FindLoot(map, Places.Count))
        {
            _planner!.Add(place);
            _clusters.Add(place, cluster);
        }

        note($"Errand found {_clusters.Count} places with loot, {_clusters.Keys.Count(place => place.Hot)} of them rich, value {Values()}; {Count(PlaceKind.Boss)} homes of bosses.");
    }

    private string Values() => _clusters.Count == 0 ? "unknown"
        : FormattableString.Invariant($"{_clusters.Values.Min(cluster => cluster.EvaluatedCostRuntime):F0} to {_clusters.Values.Max(cluster => cluster.EvaluatedCostRuntime):F0}");

    /// <summary>A fight often breaks out right at a hot zone. Whoever got there has been there, also when the trip did not end in peace.</summary>
    private void WatchZones(float now)
    {
        if (_zones.Count == 0)
        {
            return;
        }

        foreach (State state in _states.Values)
        {
            if (!state.Bot.Wanders || !state.Bot.IsAlive())
            {
                continue;
            }

            Vec3 body = BotHandle.ToCore(state.Bot.Position());
            foreach (ErrandPlace zone in _zones)
            {
                if (!HotZones.IsAt(body, zone.Position))
                {
                    continue;
                }

                if (!ZoneGuests.TryGetValue(zone.Name, out HashSet<int>? guests))
                {
                    ZoneGuests.Add(zone.Name, guests = []);
                }

                guests.Add(state.Bot.Id);
                bool stopped = state.Place == zone && !state.Active;
                if (stopped && !state.Visited)
                {
                    state.Visited = true;
                    Reached++;
                    Tally(state, 0, 1);
                    _planner!.Arrived(zone);
                }

                if (state.Inwards && (stopped || !state.Calm))
                {
                    state.Inwards = false;
                    BusyAfter.Add(now - state.Arrived);
                }
            }
        }
    }

    /// <summary>Everybody on the map can see an airdrop come down. It counts once it lies still.</summary>
    private void WatchAirdrops(float now)
    {
        if (Comfort.Common.Singleton<GameWorld>.Instance.SynchronizableObjectLogicProcessor is not { } objects)
        {
            return;
        }

        Look(objects._activeSynchronizableObjects);
        Look(objects._staticSynchronizableObjects);

        void Look(Il2CppSystem.Collections.Generic.List<SynchronizableObject>? list)
        {
            for (int i = 0; i < (list?.Count ?? 0); i++)
            {
                SynchronizableObject thing = list![i];
                if (thing == null || thing.Type != SynchronizableObjectType.AirDrop)
                {
                    continue;
                }

                Vector3 here = thing.transform.position;
                bool seen = _airdrops.TryGetValue(thing.Pointer, out var before);
                bool lies = seen && Vector3.Distance(before.Place, here) < 0.5f;
                if (lies && !before.Known && NavMesh.SamplePosition(here, out NavMeshHit ground, 6, NavMesh.AllAreas))
                {
                    var place = new ErrandPlace(Places.Count, "airdrop", BotHandle.ToCore(ground.position)) { Kind = PlaceKind.Airdrop };
                    _planner!.Add(place);
                    Airdrops++;
                    if (thing.GetComponentInChildren(Il2CppInterop.Runtime.Il2CppType.Of<LootableContainer>(), true)?.TryCast<LootableContainer>() is { } crate)
                    {
                        _crates.Add(place, crate);
                    }

                    _shortLived.Add((place, now + AirdropLasts));
                    _landed.Add((place, now));
                    note(FormattableString.Invariant($"Errand: an airdrop lies at {here.x:F0}, {here.z:F0}; its container was {(_crates.ContainsKey(place) ? "" : "not ")}found"));
                }

                _airdrops[thing.Pointer] = (here, lies);
            }
        }
    }

    /// <summary>The nearest free PMCs go to an airdrop at once, whatever they were out for. Members follow their leader.</summary>
    private void SendToAirdrops(float now)
    {
        foreach ((ErrandPlace place, float since) in _landed)
        {
            int wanted = departures.IsLastCall(now) || place.Failures >= AirdropRules.Groups ? 0 : AirdropRules.Wanted(now - since, place.Heading, place.Visits, place.Gone);
            if (wanted == 0)
            {
                continue;
            }

            State[] free = _states.Values
                .Where(state => state is { Calm: true, Place: not { Kind: PlaceKind.Exit or PlaceKind.Airdrop }, Following: false, Crate: null } && state.Bot.Wanders && state.Bot.IsAlive()
                    && state.Bot.Mind.Lease is null or { Owner: ModuleId.Errand } && !state.Bot.HasLeader() && !state.Bot.IsAsleep() && now >= state.Bot.CareUntil && now >= state.Bot.LootsUntil)
                .Select(state => (State: state, Distance: BotHandle.ToCore(state.Bot.Position()).DistanceTo(place.Position)))
                .Where(entry => entry.Distance <= AirdropRules.Within)
                .OrderBy(entry => entry.Distance).Take(wanted).Select(entry => entry.State).ToArray();
            foreach (State state in free)
            {
                SendNow(state.Bot, place, now, Goal.Hunt);
                place.Heading++;
                SentToAirdrops++;
                if (state.Active)
                {
                    Redirect(state, place, now);
                }
            }

            if (free.Length > 0)
            {
                note($"Errand: {string.Join(", ", free.Select(state => $"{state.Bot.Id} {state.Bot.BotType}"))} set out for the airdrop");
            }
        }
    }

    /// <summary>A bot that is held now changes its goal in its next step.</summary>
    private void Redirect(State state, ErrandPlace goal, float now)
    {
        Begin(state);
        state.There = false;
        state.Walking = true;
        state.WaitingSince = null;
        if (state.Crouched)
        {
            state.Crouched = false;
            state.Bot.StandUp();
        }

        navigator.Travel(state.Bot, ToUnity(goal.Position), now);
    }

    /// <summary>One or two bots go to a place of the player's tasks from time to time, whether the player is there or not.</summary>
    private void SendVisitors(float now)
    {
        if (!_visits.IsDue(now) || Places.Where(place => place.Kind == PlaceKind.PlayerTask && place.Failures < 3).ToArray() is not { Length: > 0 } wanted)
        {
            return;
        }

        ErrandPlace goal = wanted[UnityEngine.Random.Range(0, wanted.Length)];
        BotGroup kind = _visits.WantsScavs() ? BotGroup.Scav : BotGroup.Pmc;
        State[] free = _states.Values
            .Where(state => state is { Calm: true, Place: null } && state.Bot.IsAlive() && state.Bot.Mind.Lease is null or { Owner: ModuleId.Errand }
                && !state.Bot.HasLeader() && !state.Bot.IsAsleep())
            .Select(state => (State: state, Distance: BotHandle.ToCore(state.Bot.Position()).DistanceTo(goal.Position)))
            .Where(entry => entry.Distance is > 30 and < VisitWithin)
            .OrderBy(entry => entry.State.Bot.Group == kind ? 0 : 1).ThenBy(entry => entry.Distance)
            .Take(_visits.Size()).Select(entry => entry.State).ToArray();
        foreach (State state in free)
        {
            SendNow(state.Bot, goal, now);
            goal.Heading++;
            VisitsSent++;
            if (state.Active)
            {
                Redirect(state, goal, now);
            }
        }

        _visits.Tried(now, free.Length > 0);
        note($"Errand: {free.Length} bots sent to your task place {goal.Name}: {string.Join(", ", free.Select(state => $"{state.Bot.Id} {state.Bot.BotType}"))}");
    }

    private static ActivityRequest Request(State state) => state.Following ? new(ModuleId.Errand, state.FollowsHome ? Activity.Extraction : Activity.Objective, "follow its leader", !state.NoiseNear)
        : new(ModuleId.Errand, state.Goal == Goal.Leave && state.Place is not null ? Activity.Extraction : Activity.Objective, state.Place is { } place ? $"{state.Goal}: go to {place.Name}" : "guard its post", state.Hurried && state.Place is not null && !state.NoiseNear);

    private State StateOf(BotHandle bot, in BotSnapshot snapshot)
    {
        if (!_states.TryGetValue(bot.Id, out State? state))
        {
            bool pmc = bot.Group == BotGroup.Pmc;
            float settle = pmc ? PmcSettleTime + (UnityEngine.Random.value * PmcSettleSpread) : SettleTime + (UnityEngine.Random.value * SettleSpread);
            bool late = departures.IsLate(snapshot.Time);
            LateOnes += late && bot.Wanders ? 1 : 0;
            state = new State(bot) { Arrived = snapshot.Time, NextTry = snapshot.Time + settle, Inwards = pmc && !late, Late = late };
            _states.Add(bot.Id, state);
        }

        return state;
    }

    /// <returns>Why the errand is over, or null when the bot stays.</returns>
    private string? Settle(State state, BotHandle bot, float now)
    {
        state.Failures = 0;
        if (!state.There)
        {
            state.There = true;
            if (state.Place is { } place)
            {
                Reached++;
                Tally(state, 0, 1);
                _planner!.Arrived(place);
                if (state.Inwards && _planner.Heat(place.Position) >= BusyFrom)
                {
                    state.Inwards = false;
                    BusyAfter.Add(now - state.Arrived);
                }

                state.Visited = true;
                state.StayUntil = now + GoalRules.Stay(state.Goal, place, UnityEngine.Random.value) * (state.Inwards && place.Kind == PlaceKind.PlayerTask ? 0.3f : 1);
                if (!bot.Wanders && state.Duty == Duty.Move)
                {
                    bot.Home = place.Position;
                }

                if (place.Kind == PlaceKind.Exit)
                {
                    departures.Tell(bot, place.Name, "is there", now);
                    if (departures.SwitchAt(place) is { } button)
                    {
                        state.StayUntil = now + ExitRules.SwitchTime;
                        bot.LookTo(button - bot.Position());
                    }
                    else
                    {
                        state.StayUntil = now + departures.Wait(place);
                        state.Crouched = true;
                        bot.SetHeight(0.3f);
                    }
                }

                if (place.Kind == PlaceKind.Airdrop && _crates.TryGetValue(place, out LootableContainer? crate))
                {
                    BeginCrate(bot, state, crate, now);
                }

                if (state.Goal == Goal.Loot && bot.Wanders)
                {
                    if (_clusters.TryGetValue(place, out AILootPointsCluster? cluster))
                    {
                        bot.LootAround(cluster);
                    }

                    LeavePlace(state, now);
                    return state.Ended = "loot here";
                }

                if (place.Kind == PlaceKind.Overlook)
                {
                    state.LootNext = true;
                    state.Crouched = true;
                    bot.SetHeight(0.3f);
                }
            }
        }

        state.NextLook = now + (state.Place is { Kind: PlaceKind.Exit } ? ExitRules.SwitchTime + 1 : 1);
        state.NextStroll = state.Crate is not null || state.Place is { Kind: PlaceKind.Overlook or PlaceKind.Exit } ? float.MaxValue : now + (state.Place is null ? 25 : 10) + (UnityEngine.Random.value * 25);
        return null;
    }

    /// <summary>Kneels and searches a container that the game's bots ignore.</summary>
    public void BeginCrate(BotHandle bot, LootableContainer crate, float now)
    {
        if (_states.TryGetValue(bot.Id, out State? state))
        {
            BeginCrate(bot, state, crate, now);
        }
    }

    private void BeginCrate(BotHandle bot, State state, LootableContainer crate, float now)
    {
        state.Crate = new CrateWork(bot, crate, now + _lootTime.AtBody(CrateCells));
        state.Crouched = true;
        bot.SetHeight(0);
        bot.LookTo(crate.transform.position - bot.Position());
    }

    private void EndCrate(State state, string end)
    {
        state.Crate = null;
        LastCrate[state.Bot.Id] = end;
        CrateEnds[end] = CrateEnds.GetValueOrDefault(end) + 1;
        if (state.Place is { Kind: PlaceKind.Airdrop } place)
        {
            place.Gone |= end is "took nothing" or "nothing to search" || place.Visits >= SearchersPerCrate;
        }
    }

    /// <summary>Calm members of the group who are close go too.</summary>
    private void LeaveRaid(BotHandle bot, State state, ErrandPlace exit)
    {
        departures.Leave(bot, exit);
        foreach (State other in _states.Values)
        {
            if (other != state && other.Calm && other.Bot.IsAlive() && bot.IsWith(other.Bot) && Vector3.Distance(bot.Position(), other.Bot.Position()) <= LeaveTogether
                && departures.MayVanish(other.Bot, exit))
            {
                departures.Leave(other.Bot, exit);
            }
        }
    }

    /// <summary>A few steps, so that nobody stands like a statue.</summary>
    private void Stroll(State state, BotHandle bot, float now)
    {
        state.NextStroll = now + 15;
        Vector3 goal = state.Place is { } place ? ToUnity(place.Position) + Around(state.Goal == Goal.Hunt ? HuntRadius : StrollRadius) : NextPost(bot);
        if (NavMesh.SamplePosition(goal, out NavMeshHit ground, SampleRadius, NavMesh.AllAreas))
        {
            navigator.Travel(bot, ground.position, now);
            state.Walking = true;
        }
    }

    private string NoWay(State state, BotHandle bot)
    {
        Unreachable++;
        state.Failures++;
        if (state.Place is { } place)
        {
            _planner!.Unreachable(place, bot.Id);
            if (place.Kind == PlaceKind.Exit)
            {
                state.ClosedExits.Add(place.Id);
            }

            state.Place = null;
            state.Visited = false;
            state.Begun = false;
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
            state.Begun = false;
        }
    }

    /// <summary>A bot that goes on after a fight or a stop is still on the same trip.</summary>
    private void Begin(State state)
    {
        if (state.Begun)
        {
            GoesOn++;
            return;
        }

        state.Begun = true;
        Trips++;
        Tally(state, 1, 0);
    }

    private void Tally(State state, int begun, int reached)
    {
        string name = state.Bot is { Group: BotGroup.Scav, Wanders: true } ? $"player scav, {state.Goal}"
            : state.Bot.Group == BotGroup.Scav ? $"scav, {(state.Place?.Kind == PlaceKind.PlayerTask ? "your task place" : state.Duty)}"
            : state.Place?.Kind == PlaceKind.PlayerTask ? "PMC, your task place" : $"PMC, {state.Goal}, {state.Place?.Kind}";
        (int allBegun, int allReached) = Purposes.GetValueOrDefault(name);
        Purposes[name] = (allBegun + begun, allReached + reached);
    }

    private int Count(PlaceKind kind) => Places.Count(place => place.Kind == kind);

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

    private static Vector3 ToUnity(Vec3 point) => BotHandle.ToUnity(point);

    private sealed class State(BotHandle bot)
    {
        public BotHandle Bot { get; } = bot;

        public float Arrived { get; init; }

        /// <summary>A PMC that has not been at a busy place yet.</summary>
        public bool Inwards;

        /// <summary>It goes after the leader of its group.</summary>
        public bool Following;

        /// <summary>Until then it stays with its leader; null before it has come back.</summary>
        public float? StaysUntil;
        public float ReturnedAt = float.MinValue;
        public int Returns;
        public Vector3 Way;
        public float NextWay;

        /// <summary>A leader waits for its members: when that was last counted.</summary>
        public float? WaitingSince;

        /// <summary>Seconds it has waited on this trip.</summary>
        public float Waited;

        /// <summary>The noise it hears now is close enough to stop for.</summary>
        public bool NoiseNear;

        /// <summary>Exits that it could not reach, or that closed.</summary>
        public HashSet<int> ClosedExits { get; } = [];
        public CrateWork? Crate;
        public Goal Goal;
        public Duty Duty;
        public float DutyUntil;
        public bool LootNext;

        /// <summary>The game is looting here, until the next goal.</summary>
        public bool Looting;
        public float? IdleSince;
        public bool Calm;
        public bool Crouched;

        /// <summary>Since when the game has kept the bot busy with a noise.</summary>
        public float? NoiseSince;

        /// <summary>It has just waited out one noise.</summary>
        public bool Listened;

        /// <summary>When it last stopped for a noise.</summary>
        public float ListenedAt = float.NegativeInfinity;
        public int Failures;
        public bool Visited;

        /// <summary>The trip to its place is counted.</summary>
        public bool Begun;

        /// <summary>Came shortly before everybody goes home: loots something close by, then leaves too.</summary>
        public bool Late;

        /// <summary>Goes home although it remembers an enemy.</summary>
        public bool BreaksOff;

        /// <summary>It follows a leader who goes home. Fixed for one trip, because a lease keeps its activity.</summary>
        public bool FollowsHome;
        public float NextExit;

        /// <summary>On its way to the busy places after it came, to an airdrop, or on its way home.</summary>
        public bool Hurried => Inwards || Late || Place is { Kind: PlaceKind.Exit or PlaceKind.Airdrop };

        /// <summary>Null while a scav guards its post.</summary>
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
