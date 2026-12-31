using System.Diagnostics;
using System.Text.Json;
using BepInEx.Logging;
using Comfort.Common;
using EFT;
using EFT.Ballistics;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Outrider.Core;
using Outrider.Core.Recording;
using UnityEngine;

namespace Outrider.Plugin;

/// <summary>
/// Owns everything that lives for one raid: the bots, the modules that are on, and the recording.
/// Runs on the Unity main thread only.
/// </summary>
internal sealed class RaidRuntime(PluginSettings settings, PatchRegistry patches, string gameBuild, ManualLogSource log)
{
    private const float TickInterval = 0.1f;
    private const float SlowInterval = 1;
    private const float PerfInterval = 5;
    private const float WishInterval = 0.25f;
    private const int MaxLoggedErrors = 20;

    /// <summary>Outrider frames longer than this leave a note in the recording.</summary>
    private const float SlowMs = 5;
    private const int MaxSlowNotes = 20;

    /// <summary>Frames of our own that everybody notices are always noted.</summary>
    private const float VerySlowMs = 30;

    /// <summary>Frames longer than this are recorded one by one.</summary>
    private const float StallMs = 50;
    private const float StallWarmUp = 20;
    private static readonly EngineSettings Engine = new();

    private readonly Dictionary<IntPtr, BotHandle> _bots = [];
    private readonly Dictionary<IntPtr, BotHandle> _byAgent = [];
    private readonly Dictionary<int, BotHandle> _byId = [];
    private readonly List<IBotModule> _modules = [];
    private readonly List<BotHandle> _held = [];
    private const float OwnCameraWithin = 10;
    private bool _reported;
    private readonly List<Vector3> _humans = [];
    private readonly List<(Vec3 From, Vec3 Direction)> _aims = [];
    private readonly List<ActivityRequest> _requests = [];
    private readonly HashSet<string> _typesSeen = [];
    private readonly Queue<BotHandle> _layerQueue = new();
    private readonly List<NativeLayer> _layers = [];
    private readonly BotScheduler _scheduler = new();
    private readonly DecisionEngine _engine = new(Engine);
    private RaidStats _stats = new();
    private FrameMeter _meter = new();
    /// <summary>Seconds between two samples of what one bot knows about its target.</summary>
    private const float KnowledgeInterval = 0.5f;
    private Blackbox? _blackbox;
    private IReadOnlyList<HotSpot> _hotZones = [];
    private PathMonitor? _paths;
    private PathGuard? _pathGuard;
    private DoorMap? _doors;
    private DoorWatch? _doorWatch;
    private Navigator _navigator = new(DangerMap.None);
    private CoverMap _covers = new(null, DangerMap.None);
    private DangerMap _dangers = DangerMap.None;
    private int _slowNotes;
    private double _lastOwn;
    private bool _failureHasNoArray;
    private long _searchStarted;
    private (long Requests, long Failures, long Skipped, double Ms) _pathsAtPerf;
    private BotsController? _controller;
    private FightWatch? _fights;
    private LootWatch? _loot;
    private HealRescue? _rescue;
    private VehicleCalm? _vehicle;
    private FightHelp? _help;
    private WoundWatch? _wounds;
    private StepWatch? _steps;
    private HeadAim? _heads;
    private FallGuard? _falls;
    private Practice? _practice;
    private SenseOverlay? _senses;
    private MapCamera? _mapCamera;
    private ShotWatch? _shots;
    private ShotAlarm? _alarm;
    private FriendlyFire? _friends;
    private readonly Dictionary<int, (Vector3 Position, float Time)> _playersRecorded = [];
    private readonly Dictionary<int, int> _leaders = [];
    private bool _exitsRecorded;
    private bool _areasRecorded;
    private bool _profileFailed;
    private float _nextSquads;
    private LootPace? _pace;
    private BotWaves? _waves;
    private ScriptedTest? _script;
    private CostTest? _cost;
    private StagedFights? _staged;
    private Unseen? _unseen;
    private readonly Dictionary<string, FightTeam> _casting = [];
    private Muster? _muster;
    private FreezeWatch? _freeze;
    private Sleepers? _sleepers;
    private Hostility? _hostility;
    private bool _tasksRead;
    private long _stepStarted;
    private (string Name, double Ms) _slowestStep;
    private BotHandle? _thinking;
    private int _gameCollections;
    private int _modCollections;
    private int[] _due = [];
    private ModuleSet _on;
    private bool _inRaid;
    private bool _halted;
    private IntPtr _world;
    private int _nextBotId;
    private int _raidNumber;
    private int _errors;
    private FaultBudget _faults = new();
    private readonly List<string> _turnedOff = [];
    private float _raidStart;
    private float _nextTick;
    private float _nextSlow;
    private float _nextPerf;
    private string _name = "";
    private string _map = "unknown";
    private RaidRole _role;

    public PatchRegistry Patches => patches;

    public void StartRaid(BotsController controller)
    {
        if (_inRaid)
        {
            EndRaid("new raid started");
        }

        FikaRole.Find();
        _role = FikaRole.Read();
        GameWorld? world = Singleton<GameWorld>.Instantiated ? Singleton<GameWorld>.Instance : null;
        _world = world?.Pointer ?? IntPtr.Zero;
        _map = world?.LocationId ?? "unknown";
        _controller = controller;
        _raidNumber++;
        _raidStart = Time.time;
        _nextTick = _nextSlow = _nextPerf = 0;
        _nextBotId = _errors = _slowNotes = 0;
        _halted = false;
        _faults = new FaultBudget();
        _turnedOff.Clear();
        _stats = new RaidStats();
        _meter = new FrameMeter();
        _due = new int[settings.MaxEvaluations.Value];
        _name = $"{DateTime.Now:yyyyMMdd-HHmmss}-raid{_raidNumber}-{string.Concat(_map.Select(c => char.IsLetterOrDigit(c) ? c : '_'))}";
        _on = _role.RunsAi() ? WithoutRivals(settings.ReadModules()) : default;
        if (!patches.Enable(_on))
        {
            log.LogError("[Raid] The brain hook is unavailable, so every module that needs it is off.");
            _on = _on.With(ModuleId.Trailhead, false).With(ModuleId.Overwatch, false).With(ModuleId.Magpie, false).With(ModuleId.Errand, false).With(ModuleId.Developer, false);
        }

        ReadDangers();
        _navigator = new Navigator(_dangers, settings.PmcRun.Value);
        _doors = _on.Has(ModuleId.Blackbox) || _on.Has(ModuleId.Developer) ? new DoorMap() : null;
        _doorWatch = _on.Has(ModuleId.Developer) ? new DoorWatch(_doors!, text => Record(new NoteRecord(Now(), text))) : null;
        long start = Stopwatch.GetTimestamp();
        _covers = _role.RunsAi() ? new CoverMap(controller.CoversData, _dangers) : new CoverMap(null, _dangers);
        log.LogInfo(FormattableString.Invariant($"[Raid] {_covers.Count} cover places read in {Stopwatch.GetElapsedTime(start).TotalMilliseconds:F0} ms."));
        _help = _role.RunsAi() && _on.Has(ModuleId.Overwatch) ? new FightHelp(settings.FairHelp.Value, Record) : null;
        CreateModules();
        try
        {
            if (_on.Has(ModuleId.Overwatch) && WarmUp.Run() is { } warmUp)
            {
                log.LogInfo(FormattableString.Invariant($"[Raid] Warm-up took {warmUp:F0} ms."));
            }
        }
        catch (Exception error)
        {
            // Only a hitch in the first fight depends on it.
            log.LogWarning($"[Raid] Warm-up stopped early: {error.Message}");
        }

        try
        {
            if (_role.RunsAi() && settings.Sleep.Value)
            {
                Sleepers.WarmUp();
            }
        }
        catch (Exception error)
        {
            log.LogWarning($"[Raid] Warm-up for sleeping scavs failed: {error.Message}");
        }

        _pathsAtPerf = default;
        _pathGuard = _on.Has(ModuleId.Trailhead) ? new PathGuard() : null;
        if (_on.Has(ModuleId.Blackbox))
        {
            _blackbox = Blackbox.Open(
                new HeaderRecord(0, HeaderRecord.CurrentFormat, ModInfo.Version, gameBuild, _map, _role, DateTime.UtcNow, _on.ToString(), Engine),
                _name, settings.RecordingSize.Value * 1024L * 1024L, settings.RecordingsKept.Value, log);
            _paths = new PathMonitor(Record, text => Record(new NoteRecord(Now(), text)), _doors!);
        }

        _fights = _on.Has(ModuleId.Blackbox) ? new FightWatch(Record) : null;
        _friends = _role.RunsAi() && _on.Has(ModuleId.Overwatch) && !settings.FriendlyFire.Value ? new FriendlyFire() : null;
        _heads = _role.RunsAi() && _on.Has(ModuleId.Overwatch) ? new HeadAim(settings.HeadShots.Value) : null;
        _alarm = _role.RunsAi() && _on.Has(ModuleId.Overwatch) ? new ShotAlarm(Note) : null;
        _shots = _role.RunsAi() && (_alarm is not null || _on.Has(ModuleId.Blackbox)) ? new ShotWatch(Now, Record, _alarm is null ? null : _alarm.Add, log) : null;
        _loot = _on.Has(ModuleId.Blackbox) ? new LootWatch(Record) : null;
        _rescue = _on.Has(ModuleId.Overwatch) ? new HealRescue(Record) : null;
        _vehicle = _on.Has(ModuleId.Errand) ? new VehicleCalm() : null;
        _wounds = _on.Has(ModuleId.Overwatch) && settings.LeaveLightWounds.Value ? new WoundWatch(Record) : null;
        _steps = _role.RunsAi() && _on.Has(ModuleId.Overwatch) && settings.Difficulty.Value != DifficultyPreset.Vanilla && settings.ExtraHearing.Value > 0 ? new StepWatch() : null;
        _falls = _on.Has(ModuleId.Trailhead) ? new FallGuard(Record) : null;
        _practice = new Practice(settings, _role, log);
        _senses = new SenseOverlay(settings, _role, _byId, log);
        _mapCamera = new MapCamera(_map, () => _covers.Positions, log);
        _playersRecorded.Clear();
        _leaders.Clear();
        _exitsRecorded = false;
        _areasRecorded = false;
        _nextSquads = 0;
        _tasksRead = false;
        PrepareErrand();
        _waves = new BotWaves(() => _controller, text => Record(new NoteRecord(Now(), text)));
        PrepareMuster(controller);
        _sleepers = _role.RunsAi() && settings.Sleep.Value && _on.Has(ModuleId.Muster) ? new Sleepers(_byId, _humans, ReadAims, IsWatching, (bot, reason) => Release(bot, reason, Now())) : null;
        var access = new ScriptAccess(_byId, _waves, _muster, _covers, _dangers, _practice, _modules.OfType<Overwatch>().FirstOrDefault(), _modules.OfType<Magpie>().FirstOrDefault(),
                _modules.OfType<Errand>().FirstOrDefault(), (bot, reason) => Release(bot, reason, Now()), text => Record(new NoteRecord(Now(), text)), settings.ScriptWaves.Value);
        _script = new ScriptedTest(access, log);
        _cost = new CostTest(access, log);
        _unseen = new Unseen(settings, _role, log);
        _staged = new StagedFights(access, _unseen, _casting, settings.FightList.Value, log);
        _freeze = _on.Has(ModuleId.Blackbox) ? new FreezeWatch(_name) : null;
        _inRaid = true;
        log.LogInfo($"[Raid] Started #{_raidNumber} on {_map}. Role: {_role}. AI active: {_role.RunsAi()}. Modules: {_on}.");
    }

    /// <summary>A module steps back when another mod does its work.</summary>
    private ModuleSet WithoutRivals(ModuleSet modules)
    {
        foreach (BepInEx.PluginInfo mod in BepInEx.Unity.IL2CPP.IL2CPPChainloader.Instance.Plugins.Values)
        {
            if ((Rivals.ModuleFor(mod.Metadata.GUID) ?? Rivals.ModuleFor(mod.Metadata.Name)) is { } module && modules.Has(module))
            {
                modules = modules.With(module, false);
                log.LogWarning($"[Raid] {module} is off, because {mod.Metadata.Name} does the same work.");
            }
        }

        return modules;
    }

    public void EndRaid(string reason)
    {
        if (!_inRaid)
        {
            return;
        }

        _inRaid = false;
        _freeze?.Close();
        _freeze = null;
        _senses?.Close();
        _mapCamera?.Close();
        CloseShots();
        float now = Now();
        _script?.RaidEnded();
        _cost?.RaidEnded();
        _staged?.RaidEnded();
        foreach (IBotModule module in _modules.ToArray())
        {
            Guard(module, "raid end", () => module.RaidEnded(now));
        }

        _blackbox?.Close(now, reason);
        if (_role.RunsAi())
        {
            RaidSummary.Write(Summarise(now), log);
        }

        try
        {
            _hostility?.Restore();
        }
        catch (Exception error)
        {
            log.LogWarning($"[Muster] The hostility table was not restored: {error.Message}");
        }

        log.LogInfo($"[Raid] Ended #{_raidNumber}: {reason}. Bots still registered at the end: {_bots.Count}.");
        _bots.Clear();
        _byAgent.Clear();
        _byId.Clear();
        _hotZones = [];
        _held.Clear();
        _humans.Clear();
        _reported = false;
        _typesSeen.Clear();
        _layerQueue.Clear();
        _layers.Clear();
        _modules.Clear();
        _scheduler.Clear();
        _blackbox = null;
        _paths = null;
        _fights = null;
        _loot = null;
        _rescue = null;
        _vehicle = null;
        _help = null;
        _wounds = null;
        _steps = null;
        _heads = null;
        _falls = null;
        _practice = null;
        _senses = null;
        _mapCamera = null;
        _shots = null;
        _alarm = null;
        _pace = null;
        _waves = null;
        _muster = null;
        _sleepers = null;
        _hostility = null;
        _covers = new CoverMap(null, DangerMap.None);
        _dangers = DangerMap.None;
        _script = null;
        _cost = null;
        _staged = null;
        _unseen = null;
        _friends = null;
        _casting.Clear();
        _pathGuard = null;
        _doors = null;
        _doorWatch = null;
        _controller = null;
        _thinking = null;
        patches.ClearHits();
    }

    public void AddBot(BotOwner owner)
    {
        if (!_inRaid || !_role.RunsAi() || _bots.ContainsKey(owner.Pointer))
        {
            return;
        }

        var bot = new BotHandle(owner, ++_nextBotId) { Helped = settings.FairHelp.Value };
        if (bot.Group == BotGroup.Scav && _modules.OfType<Errand>().FirstOrDefault() is { } errand)
        {
            bot.SearchLimit = errand.Post.SearchLimit;
        }

        _bots.Add(owner.Pointer, bot);
        _byId.Add(bot.Id, bot);
        _scheduler.Add(bot.Id, Now(), Engine.MediumInterval);
        _stats.Spawned++;
        _muster?.Arrived(bot, Now());
        if (bot.BotType.StartsWith("boss", StringComparison.Ordinal) && _modules.OfType<Errand>().FirstOrDefault() is { } places)
        {
            Guard(places, "boss home", () => places.BossArrived(bot));
        }

        Record(new SpawnRecord(Now(), bot.Id, bot.BotType, bot.Protected, owner.Id, NameOf(owner.GetPlayer)));
        RecordProfile(bot);
    }

    public void RemoveBot(IntPtr pointer)
    {
        if (!_bots.Remove(pointer, out BotHandle? bot))
        {
            return;
        }

        bool died = bot.IsDead();
        float now = Now();
        _byAgent.Remove(bot.AgentPointer);
        _byId.Remove(bot.Id);
        _scheduler.Remove(bot.Id);
        _held.Remove(bot);
        _fights?.Remove(bot.Id);
        _loot?.Remove(bot.Id);
        _rescue?.Remove(bot.Id);
        _help?.Remove(bot);
        _wounds?.Remove(bot.Id);
        _falls?.Remove(bot.Id);
        _pathGuard?.RemoveBot(bot.Id);
        _navigator.Cancel(bot);
        bot.Mind.SetLease(null);
        foreach (IBotModule module in _modules.ToArray())
        {
            Guard(module, "bot removal", () => module.BotRemoved(bot, died, now));
        }

        Record(new BotEndRecord(now, bot.Id, died ? "died" : "removed", died ? bot.CauseOfDeath() : null));
    }

    /// <returns>True when the native brain should run.</returns>
    public bool OnBrainUpdate(IntPtr agent)
    {
        long start = Stopwatch.GetTimestamp();
        _stats.BrainUpdates++;
        bool runNative = true;
        if (_byAgent.TryGetValue(agent, out BotHandle? bot))
        {
            runNative = _halted || !bot.Held;
            if (bot.Asleep || (bot.Waits && !_halted))
            {
                // The game's own pause does not keep a waiting bot from shooting, and a burst that has begun goes on by itself.
                runNative = false;
                if (bot.Waits)
                {
                    bot.EndShooting();
                }

                _stats.BrainUpdatesHeld++;
            }
            else if (runNative)
            {
                AimForHead(bot);
                bot.NativeUpdates++;
                _thinking = bot;
                if (_freeze is { } watch)
                {
                    watch.Brain = bot.Id;
                }
            }
            else
            {
                _stats.BrainUpdatesHeld++;
                if (bot.Shooting)
                {
                    AimForHead(bot);
                    Shoot(bot);
                }
            }
        }

        _meter.AddOutrider(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        return runNative;
    }

    private void AimForHead(BotHandle bot)
    {
        if (_heads is null)
        {
            return;
        }

        try
        {
            bot.AimForHead();
        }
        catch (Exception error)
        {
            LogError("[Overwatch] Aiming for the head failed; bots choose the part as the game does in this raid.", error);
            _heads = null;
        }
    }

    /// <summary>Runs the game's shooting action in the same place and rhythm as the brain it replaces.</summary>
    private void Shoot(BotHandle bot)
    {
        try
        {
            bot.Shoot();
        }
        catch (Exception error)
        {
            // The game's own action failed. That must not switch Overwatch off for the raid.
            bot.EndShooting();
            if (_stats.NativeErrors++ < MaxLoggedErrors)
            {
                log.LogWarning($"[Runtime] The game's shooting action failed for bot {bot.Id} ({bot.BotType}): {error.Message}");
                Record(new NoteRecord(Now(), $"The game's shooting action failed for bot {bot.Id}: {error.Message.Split('\n')[0]}"));
            }
        }
    }

    /// <summary>Whether that player or bot, by the game's number, still lives.</summary>
    private static bool IsPlayerAlive(int id)
    {
        var living = Singleton<GameWorld>.Instance.AllAlivePlayersList;
        for (int i = 0; i < living.Count; i++)
        {
            if (living[i].Id == id)
            {
                return true;
            }
        }

        return false;
    }

    /// <returns>False while the bot still searches the container.</returns>
    public bool MayTakeLoot(PatrolLootPointsData work)
    {
        try
        {
            return _pace?.MayTake(work) ?? true;
        }
        catch (Exception error)
        {
            LootPaceFailed(error);
            return true;
        }
    }

    /// <returns>False when a bot hit its friend.</returns>
    public bool MayHurt(Player victim, DamageInfo damage, EBodyPart part)
    {
        try
        {
            _heads?.CountHit(victim, damage, part, _byId.Values);
        }
        catch (Exception error)
        {
            LogError("[Overwatch] Counting hits failed; aiming for the head is off for this raid.", error);
            _heads = null;
        }

        if (_friends is null)
        {
            return true;
        }

        try
        {
            patches.Hit(PatchTargets.Damage.Id);
            return !_friends.Spares(victim, damage, _byId.Values);
        }
        catch (Exception error)
        {
            LogError("[Overwatch] Sparing friends failed; bots can hurt each other in this raid.", error);
            _friends = null;
            return true;
        }
    }

    /// <returns>False when a forgotten timer would end the present treatment of the bot.</returns>
    public bool MayStopFirstAid(BotFirstAid ending)
    {
        if (_rescue is null || !_role.RunsAi())
        {
            return true;
        }

        try
        {
            patches.Hit(PatchTargets.StopFirstAid.Id);
            return _rescue.MayStop(ending, _byId.Values);
        }
        catch (Exception error)
        {
            LogError("[Overwatch] Checking the end of first aid failed; watching treatments is off for this raid.", error);
            _rescue = null;
            return true;
        }
    }

    /// <summary>The game wants a bot to hide from the armoured car.</summary>
    public bool FearsVehicle(BotBewareBTR asking)
    {
        if (_vehicle is null || !_role.RunsAi())
        {
            return true;
        }

        try
        {
            patches.Hit(PatchTargets.FearVehicle.Id);
            return _vehicle.ShouldFear(asking, _bots, Now());
        }
        catch (Exception error)
        {
            LogError("[Errand] Judging the armoured car failed; bots hide from it as the game wants in this raid.", error);
            _vehicle = null;
            return true;
        }
    }

    public void OnBodySearch(BotDeadBodyWork work, DeadBody body)
    {
        try
        {
            _pace?.Kneel(work, body);
        }
        catch (Exception error)
        {
            LootPaceFailed(error);
        }
    }

    private void LootPaceFailed(Exception error)
    {
        LogError("[Magpie] Timing the looting failed; bots loot at the game's own speed in this raid.", error);
        _pace = null;
    }

    public void OnBrainsMeasured(double milliseconds)
    {
        _stats.BrainPasses++;
        _thinking = null;
        _meter.AddBrains(milliseconds);
        if (_help is null || !_role.RunsAi() || _halted)
        {
            return;
        }

        try
        {
            _help.AfterBrains();
        }
        catch (Exception error)
        {
            HelpFailed(error);
        }
    }

    /// <returns>False when the search should be skipped.</returns>
    public bool OnNativePathStarting(Vector3 from, Vector3 to)
    {
        if (_pathGuard is not null && !_halted)
        {
            long start = Stopwatch.GetTimestamp();
            PathAnswer answer = _pathGuard.Ask(_thinking?.Id ?? 0, BotHandle.ToCore(from), BotHandle.ToCore(to), Now());
            _meter.AddOutrider(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
            if (answer != PathAnswer.Search)
            {
                _stats.CountSkipped(answer);
                _paths?.Skipped(_thinking?.Id ?? 0);
                return false;
            }
        }

        _searchStarted = Stopwatch.GetTimestamp();
        return true;
    }

    /// <summary>
    /// What the game gets with a skipped search: the same kind of value its own failed searches give.
    /// A search is only ever skipped after a real one failed, so that kind is known by then.
    /// </summary>
    public Il2CppStructArray<Vector3>? NoPath() => _failureHasNoArray ? null : new Il2CppStructArray<Vector3>(0);

    public void OnNativePath(Vector3 from, Vector3 to, Il2CppStructArray<Vector3>? corners, bool found)
    {
        double milliseconds = Stopwatch.GetElapsedTime(_searchStarted).TotalMilliseconds;
        if (_pathGuard is not null)
        {
            if (!found)
            {
                _failureHasNoArray = corners is null;
                _stats.FailureCorners = Math.Max(_stats.FailureCorners, corners?.Length ?? -1);
            }

            _pathGuard.Report(_thinking?.Id ?? 0, BotHandle.ToCore(from), BotHandle.ToCore(to), Now(), found, (float)milliseconds);
        }

        if (_paths is not null)
        {
            _meter.AddOutrider(_paths.Found(from, to, found, Now(), _thinking?.Id ?? 0, milliseconds));
        }
    }

    public void FrameUpdate()
    {
        if (!_inRaid)
        {
            return;
        }

        long start = Stopwatch.GetTimestamp();
        long bytes = GC.GetAllocatedBytesForCurrentThread();
        _stepStarted = start;
        _slowestStep = default;
        if (_freeze is { } watch)
        {
            watch.Frame(Now());
            watch.Inside = "frame update";
        }

        try
        {
            RunFrame(Now());
        }
        catch (Exception error)
        {
            Fail("frame update", error);
        }

        if (_freeze is { } still)
        {
            still.Inside = null;
        }

        // The game tells how long the last frame took, so what we did in this one belongs to the next.
        double hooks = _meter.OutriderNow;
        double own = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        _meter.AddOutrider(own);
        WatchFrame(Now(), Time.unscaledDeltaTime * 1000.0, _lastOwn + hooks);
        _lastOwn = own;
        _script?.Frame(Time.unscaledDeltaTime * 1000.0);
        RunCostTest(test => test.Frame(Time.unscaledDeltaTime * 1000.0));
        _muster?.Frame(Time.unscaledDeltaTime * 1000.0);
        _meter.EndFrame(Now(), Time.unscaledDeltaTime * 1000.0, _bots.Count, GC.GetAllocatedBytesForCurrentThread() - bytes);
    }

    /// <summary>
    /// Logs a limited number of errors and stops Outrider for this raid. The native brains run again
    /// from their next update; movement is cleaned up on the next frame.
    /// </summary>
    public void Fail(string operation, Exception error)
    {
        LogError($"[Runtime] {operation} failed; Outrider stops for this raid.", error);
        _halted = true;
    }

    /// <summary>Closes the path counts of this frame. With Blackbox on, records a long frame with its known causes.</summary>
    /// <param name="ownMs">What Outrider used in the frame that took <paramref name="frameMs"/>.</param>
    private void WatchFrame(float now, double frameMs, double ownMs)
    {
        _pathGuard?.NextFrame();
        if (_paths is null)
        {
            return;
        }

        if (_meter.OutriderNow >= VerySlowMs || (_meter.OutriderNow >= SlowMs && _slowNotes++ < MaxSlowNotes))
        {
            Record(new NoteRecord(now, FormattableString.Invariant($"Outrider itself used {_meter.OutriderNow:F1} ms in one frame; slowest step: {_slowestStep.Name ?? "-"}, {_slowestStep.Ms:F1} ms")));
        }

        int game = Il2CppSystem.GC.CollectionCount(0);
        int mod = GC.CollectionCount(0);
        if (frameMs >= StallMs && now >= StallWarmUp)
        {
            _stats.Stalls++;
            _stats.OwnStalls += ownMs >= frameMs / 2 ? 1 : 0;
            Record(new StallRecord(now, Math.Round(frameMs, 1), Math.Round(_meter.BrainsNow, 1), Math.Round(_paths.FrameMs, 1),
                Math.Round(ownMs, 2), _paths.FrameRequests, _paths.FrameFailures, _paths.FrameBots,
                game - _gameCollections, mod - _modCollections, _paths.FrameSkipped));
        }

        _gameCollections = game;
        _modCollections = mod;
        _paths.EndFrame();
    }

    private float Now() => Time.time - _raidStart;

    private void RunFrame(float now)
    {
        if (now >= _nextSlow && !WorldIsCurrent())
        {
            EndRaid("game world is gone");
            return;
        }

        if (!_role.RunsAi())
        {
            return;
        }

        if (_halted)
        {
            _senses?.Close();
            _mapCamera?.Close();
            _sleepers?.WakeAll();
            _sleepers = null;
            ReleaseAll("Outrider stopped", now);
            return;
        }

        if (settings.Mark.Value.IsDown())
        {
            MarkMoment(now);
        }

        if (settings.MarkHotSpot.Value.IsDown())
        {
            MarkHotSpot();
        }

        if (settings.Script.Value.IsDown() && _role != RaidRole.Headless && _staged is not { Running: true })
        {
            RunScript(script => script.Toggle(now));
        }

        if (settings.BodyCost.Value.IsDown() && _role != RaidRole.Headless && _script is not { Running: true } && _staged is not { Running: true })
        {
            RunCostTest(test => test.Toggle(now));
        }

        if (settings.StagedFights.Value.IsDown() && _role.RunsAi() && _role != RaidRole.Headless && _script is not { Running: true } && _cost is not { Running: true })
        {
            RunStagedFights(fights => fights.Toggle(now));
        }

        if (settings.ToggleSenses.Value.IsDown())
        {
            settings.ShowSenses.Value = !settings.ShowSenses.Value;
        }

        if (settings.Photograph.Value.IsDown() && _role != RaidRole.Headless)
        {
            _mapCamera?.Toggle();
        }

        if (settings.ReleaseAll.Value.IsDown())
        {
            ReleaseAll("released by key", now);
        }

        if (now >= _nextSlow)
        {
            _nextSlow = now + SlowInterval;
            SlowUpdate(now);
            EndStep("once a second");
        }

        if (now >= _nextTick)
        {
            _nextTick = now + TickInterval;
            TickModules(now);
            EndStep("modules");
            WatchDoors(now);
            WatchFights(now);
            EndStep("watching fights");
            WatchHands(now);
            WatchWounds(now);
            HelpInFights(now);
            EndStep("watching wounds");
            WatchSteps(now);
            WatchShots(now);
            EndStep("hearing steps");
            AimForHeads(now);
            EndStep("aiming for heads");
            RunScript(script =>
            {
                script.Update(now);
            });
            RunCostTest(test => test.Update(now));
            RunStagedFights(fights => fights.Update(now));
            _unseen?.Update(_byId.Values);
            EndStep("scripted test");
            PlaceBots(now);
            EndStep("placing bots");
        }

        _navigator.EveryFrame(now);
        EndStep("navigator");
        _paths?.FollowPartialPath(now);
        EndStep("following a partial path");
        ReadOneLayer(now);
        EndStep("listing behaviours");
        int count = _scheduler.Collect(now, _due);
        for (int i = 0; i < count; i++)
        {
            if (_byId.TryGetValue(_due[i], out BotHandle? bot) && bot.AgentPointer != IntPtr.Zero && bot.IsAlive() && !bot.Asleep && !bot.Waits)
            {
                Evaluate(bot, now);
                EndStep("evaluating a bot");
            }
        }

        _senses?.EveryFrame(now);
        EndStep("showing senses");
        _mapCamera?.EveryFrame();
        EndStep("photographing the map");
        if (now >= _nextPerf)
        {
            _nextPerf = now + PerfInterval;
            RecordPerformance(now);
        }
    }

    /// <summary>Remembers the slowest step of this frame, to explain our own slow frames.</summary>
    private void EndStep(string name)
    {
        long now = Stopwatch.GetTimestamp();
        double milliseconds = Stopwatch.GetElapsedTime(_stepStarted, now).TotalMilliseconds;
        _stepStarted = now;
        if (_freeze is { } watch)
        {
            watch.Before = name;
        }

        if (milliseconds > _slowestStep.Ms)
        {
            _slowestStep = (name, milliseconds);
        }
    }

    private void Evaluate(BotHandle bot, float now)
    {
        if (bot.Held && now >= bot.NextWish)
        {
            bot.NextWish = now + WishInterval;
            ReadWish(bot);
        }

        BotSnapshot snapshot = bot.ReadSnapshot(now, _humans);
        if (_blackbox is not null && _typesSeen.Add(bot.BotType))
        {
            _layerQueue.Enqueue(bot);
        }

        WatchLoot(bot, snapshot);
        _requests.Clear();
        for (int i = _modules.Count - 1; i >= 0; i--)
        {
            IBotModule module = _modules[i];
            try
            {
                if (module.Propose(bot, snapshot) is { } request)
                {
                    _requests.Add(request);
                }
            }
            catch (Exception error)
            {
                Fault(module, "proposal", error, bot);
            }
        }

        Lease? before = bot.Mind.Lease;
        Evaluation result = _engine.Evaluate(bot.Mind, snapshot, System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_requests));
        _stats.Evaluations++;
        if (_blackbox is not null)
        {
            Record(new DecisionRecord(now, snapshot, _requests.Count == 0 ? null : _requests.ToArray(), result.Tier, result.Change,
                result.Lease?.Owner, result.Change == LeaseChange.None && result.Lease is null ? null : result.Reason));
        }

        if (_blackbox is not null && snapshot.HasEnemy && now >= bot.NextKnowledge)
        {
            bot.NextKnowledge = now + KnowledgeInterval;
            if (bot.ReadKnowledge(now) is { } knowledge)
            {
                Record(knowledge is { Human: true, Sight: not "Visible" } && snapshot.Position.DistanceTo(knowledge.Real) < 50
                    ? knowledge with { Blocked = Walls.Describe(bot.HeadPoint(), BotHandle.ToUnity(knowledge.Real) + (Vector3.up * 1.4f)) }
                    : knowledge);
                (knowledge.Human ? _stats.AboutHumans : _stats.AboutBots).Add(knowledge);
            }
        }

        if (result.Change is LeaseChange.Release or LeaseChange.Transfer)
        {
            HandBack(bot, before!, result.Reason, now);
        }

        if (result.Change is LeaseChange.Grant or LeaseChange.Transfer)
        {
            Begin(bot, result.Lease!, now);
        }

        _scheduler.SetInterval(bot.Id, Engine.IntervalFor(result.Tier, bot.Held), now);
    }

    /// <summary>
    /// Lists the native behaviours of each bot type, one per frame. The first use of a behaviour class can take
    /// milliseconds, so a boss with many of them would otherwise cause a visible hitch.
    /// </summary>
    private void ReadOneLayer(float now)
    {
        if (!_layerQueue.TryPeek(out BotHandle? bot))
        {
            return;
        }

        if (!bot.IsAlive())
        {
            // The next bot of this type gets another chance.
            _typesSeen.Remove(bot.BotType);
        }
        else if (bot.ReadLayer(_layers.Count) is { } layer)
        {
            _layers.Add(layer);
            return;
        }
        else
        {
            Record(new LayersRecord(now, bot.BotType, _layers.ToArray()));
        }

        _layerQueue.Dequeue();
        _layers.Clear();
    }

    private void Begin(BotHandle bot, Lease lease, float now)
    {
        _stats.Leases++;
        _held.Add(bot);
        bot.Wish = default;
        bot.NextWish = 0;
        IBotModule module = _modules.First(candidate => candidate.Id == lease.Owner);
        try
        {
            module.Start(bot, now);
        }
        catch (Exception error)
        {
            Fault(module, "start", error, bot);
        }
    }

    /// <summary>Cleans up after a lease. The mind has already let go of it.</summary>
    private void HandBack(BotHandle bot, Lease lease, string reason, float now)
    {
        _held.Remove(bot);
        _stats.CountRelease(reason);
        IBotModule? module = _modules.Find(candidate => candidate.Id == lease.Owner);
        if (module is not null)
        {
            Guard(module, "stop", () => module.Stop(bot, reason, now));
        }

        _navigator.Cancel(bot);

        bot.ReturnToNative();
    }

    /// <summary>Ends a lease for a reason the engine did not decide.</summary>
    private void Release(BotHandle bot, string reason, float now)
    {
        if (bot.Mind.Lease is not { } lease)
        {
            return;
        }

        bot.Mind.SetLease(null);
        Record(new LeaseRecord(now, bot.Id, lease.Owner, reason));
        HandBack(bot, lease, reason, now);
        _scheduler.SetInterval(bot.Id, Engine.IntervalFor(bot.Mind.Tier, false), now);
    }

    private void ReleaseAll(string reason, float now)
    {
        foreach (BotHandle bot in _held.ToArray())
        {
            if (bot.IsAlive())
            {
                Release(bot, reason, now);
            }
        }
    }

    private void TickModules(float now)
    {
        for (int i = _held.Count - 1; i >= 0; i--)
        {
            // A failing module can release several bots at once.
            if (i >= _held.Count)
            {
                continue;
            }

            BotHandle bot = _held[i];
            if (!bot.IsAlive() || bot.Mind.Lease is not { } lease)
            {
                continue;
            }

            IBotModule module = _modules.First(candidate => candidate.Id == lease.Owner);
            try
            {
                if (module.Tick(bot, now) is { } finished)
                {
                    Release(bot, finished, now);
                }
            }
            catch (Exception error)
            {
                Fault(module, "tick", error, bot);
                return;
            }
        }

        for (int i = _modules.Count - 1; i >= 0; i--)
        {
            IBotModule module = _modules[i];
            Guard(module, "update", () => module.Update(now));
        }
    }

    private void WatchFights(float now)
    {
        if (_fights is null)
        {
            return;
        }

        try
        {
            foreach (BotHandle bot in _byId.Values)
            {
                if (bot.IsAlive())
                {
                    _fights.See(bot, now);
                }
            }
        }
        catch (Exception error)
        {
            // Only measurements are lost.
            LogError("[Blackbox] Watching fights failed; it is off for this raid.", error);
            _fights = null;
        }
    }

    private void WatchLoot(BotHandle bot, in BotSnapshot snapshot)
    {
        try
        {
            _loot?.See(bot, snapshot);
        }
        catch (Exception error)
        {
            // Only measurements are lost.
            LogError("[Blackbox] Watching loot failed; it is off for this raid.", error);
            _loot = null;
        }
    }

    private void ReadDangers()
    {
        if (!_role.RunsAi())
        {
            return;
        }

        try
        {
            _dangers = Dangers.Read();
            log.LogInfo($"[Raid] {_dangers.Count} minefields and sniper zones on this map.");
        }
        catch (Exception error)
        {
            LogError("[Raid] Minefields are unknown in this raid.", error);
        }
    }

    private void PrepareMuster(BotsController controller)
    {
        if (!_on.Has(ModuleId.Muster) || MapPlan.For(_map, settings.ReadMuster()) is not { } plan)
        {
            return;
        }

        try
        {
            float length = RaidLength();
            var planner = new MusterPlanner(plan, length, () => UnityEngine.Random.value, settings.PlayerScavs.Value);
            _hostility = new Hostility();
            _muster = new Muster(plan, planner, _waves!, _byId, _humans, _hostility, _dangers, HotPlaces, (bot, reason) => Release(bot, reason, Now()), text => Record(new NoteRecord(Now(), text)));
            if (HostilityPlan.For(settings.Hostility.Value, settings.PmcsAttackScavs.Value, settings.ScavsAttackPmcs.Value) is { } hostility)
            {
                _hostility.Apply(controller.BotLocationModifier, hostility);
            }

            string text = FormattableString.Invariant($"Muster: raid of {length:F0} s; at least {plan.LeastPmcs} PMCs and {plan.LeastScavs} scavs, at most {plan.MostBots} bots; hostility {settings.Hostility.Value}, {_hostility.Changed} entries changed");
            Record(new NoteRecord(Now(), text));
            log.LogInfo($"[Muster] {text}");
        }
        catch (Exception error)
        {
            LogError("[Muster] Preparation failed; it is off for this raid.", error);
            _muster = null;
        }
    }

    /// <summary>Hot zones, the richest loot and homes of bosses. Known some seconds after the start.</summary>
    private IReadOnlyList<Vec3> HotPlaces() => _modules.OfType<Errand>().FirstOrDefault() is { Places.Count: > 0 } errand
        ? errand.Places.Where(place => place.IsBusy).Select(place => place.Position).ToArray()
        : HotZones.For(_map, HotSpots.Read(Note).For(_map), settings.HotZoneSource.Value, settings.HotZonePull.Value).Select(spot => new Vec3(spot.X, spot.Y, spot.Z)).ToArray();

    private static float RaidLength() =>
        (float)(Singleton<AbstractGame>.Instantiated && Singleton<AbstractGame>.Instance.GameTimer?.SessionTime is { HasValue: true } time ? time.Value.TotalSeconds : 2400);

    /// <summary>During and after a scripted test only the script brings bots.</summary>
    private void PlaceBots(float now)
    {
        try
        {
            if (_cost is { WasUsed: true } || _staged is { WasUsed: true })
            {
                // These switch the bodies themselves.
            }
            else if (_script is null or { WasUsed: false, Running: false })
            {
                _sleepers?.Update(now);
            }
            else
            {
                _sleepers?.WakeAll();
            }
        }
        catch (Exception error)
        {
            LogError("[Performance] Stopping distant scavs failed; it is off for this raid.", error);
            Sleepers? broken = _sleepers;
            _sleepers = null;
            try
            {
                broken?.WakeAll();
            }
            catch (Exception second)
            {
                LogError("[Performance] Some scavs could not be woken.", second);
            }
        }

        EndStep("distant scavs");
        try
        {
            _waves?.Update(now);
            if (_script is null or { WasUsed: false, Running: false } && _cost is not { WasUsed: true } && _staged is not { WasUsed: true })
            {
                _muster?.Update(now);
            }
        }
        catch (Exception error)
        {
            LogError("[Muster] Placing bots failed; it is off for this raid.", error);
            _muster?.GiveBack();
            _muster = null;
        }
    }

    private void PrepareErrand()
    {
        if (_modules.OfType<Errand>().FirstOrDefault() is not { } errand)
        {
            return;
        }

        long start = Stopwatch.GetTimestamp();
        IReadOnlyList<HotSpot> zones = HotZones.For(_map, HotSpots.Read(Note).For(_map), settings.HotZoneSource.Value, settings.HotZonePull.Value);
        _hotZones = zones;
        foreach (HotSpot zone in zones)
        {
            Record(new PlaceRecord(0, "hot zone", zone.Name, new Vec3(zone.X, zone.Y, zone.Z)));
        }

        Guard(errand, "preparation", () => errand.Prepare(zones));
        log.LogInfo(FormattableString.Invariant($"[Errand] {errand.Places.Count} places found in {Stopwatch.GetElapsedTime(start).TotalMilliseconds:F0} ms."));
    }

    /// <summary>Once per raid, when the player is there. A headless has no player of its own.</summary>
    private void ReadTasks(float now)
    {
        if (_tasksRead || now < 5 || !settings.PlayerTasks.Value || _role == RaidRole.Headless
            || _modules.OfType<Errand>().FirstOrDefault() is not { } errand
            || Singleton<GameWorld>.Instance.MainPlayer is not { } player || player == null)
        {
            return;
        }

        _tasksRead = true;
        try
        {
            errand.UseTasksOf(player);
        }
        catch (Exception error)
        {
            // Bots then treat all places alike.
            LogError("[Errand] Reading your tasks failed.", error);
        }
    }

    /// <summary>Adds the player's place to the file of hot zones, for this raid and all later ones.</summary>
    private void MarkHotSpot()
    {
        if (!_role.RunsAi() || Singleton<GameWorld>.Instance.MainPlayer is not { } player || player == null)
        {
            return;
        }

        try
        {
            HotSpot spot = HotSpots.Add(_map, BotHandle.ToCore(player.Position));
            bool used = _modules.OfType<Errand>().FirstOrDefault()?.AddHotSpot(spot with { Weight = HotZones.Pull(spot, settings.HotZonePull.Value) }) ?? false;
            string text = $"{spot.Name} saved for {_map}{(used ? "" : "; bots cannot walk there")}";
            log.LogMessage($"[Errand] {text}");
            Record(new NoteRecord(Now(), "Errand: " + text));
            EFT.Communications.NotificationManager.DisplayMessageNotification("Outrider: " + text, EFT.Communications.ENotificationDurationType.Default, EFT.Communications.ENotificationIconType.Default, null, true);
        }
        catch (Exception error)
        {
            LogError("[Errand] The hot zone was not saved.", error);
        }
    }

    /// <summary>For the person playing: remembers a moment worth looking at later.</summary>
    private void MarkMoment(float now)
    {
        if (Singleton<GameWorld>.Instance.MainPlayer is not { } player || player == null)
        {
            return;
        }

        Vector3 here = player.Position;
        var near = _byId.Values.Where(bot => bot.IsAlive())
            .Select(bot => (Bot: bot, Distance: Vector3.Distance(bot.Position(), here)))
            .OrderBy(pair => pair.Distance).Take(5)
            .Select(pair => FormattableString.Invariant($"{pair.Bot.Id} {pair.Bot.BotType} {pair.Distance:F0} m {(pair.Bot.Held ? pair.Bot.Mind.Lease!.Reason : pair.Bot.Decision())}"));
        string text = FormattableString.Invariant($"MARK at {here.x:F0}, {here.y:F0}, {here.z:F0}: {string.Join("; ", near)}");
        _stats.Marks.Add((now, text));
        Record(new NoteRecord(now, text));
        log.LogMessage($"[Mark] {text}");
    }

    private void CatchFalls(float now)
    {
        if (_falls is null)
        {
            return;
        }

        try
        {
            foreach (BotHandle bot in _byId.Values)
            {
                if (bot.IsAlive() && !bot.Asleep)
                {
                    _falls.See(bot, now);
                }
            }
        }
        catch (Exception error)
        {
            LogError("[Trailhead] Watching for falling bots failed; it is off for this raid.", error);
            _falls = null;
        }
    }

    private void RunCostTest(Action<CostTest> action)
    {
        if (_cost is null)
        {
            return;
        }

        try
        {
            action(_cost);
        }
        catch (Exception error)
        {
            LogError("[Cost] The body cost test failed; it is off for this raid.", error);
            _cost = null;
            if (_practice is not null)
            {
                _practice.Forced = false;
            }
        }
    }

    private void RunStagedFights(Action<StagedFights> action)
    {
        if (_staged is null)
        {
            return;
        }

        try
        {
            action(_staged);
        }
        catch (Exception error)
        {
            // The player stays unseen and unhurt, because the fighters are still there.
            LogError("[Fights] The staged fights failed; they are off for this raid.", error);
            _staged = null;
            foreach (BotHandle bot in _byId.Values.Where(bot => bot.Waits))
            {
                bot.Waits = false;
            }
        }
    }

    private void RunScript(Action<ScriptedTest> action)
    {
        if (_script is null)
        {
            return;
        }

        try
        {
            action(_script);
        }
        catch (Exception error)
        {
            LogError("[Script] The scripted test failed; it is off for this raid.", error);
            _script = null;
            if (_practice is not null)
            {
                _practice.Forced = false;
            }
        }
    }

    private void WatchHands(float now)
    {
        if (_rescue is null || !_role.RunsAi())
        {
            return;
        }

        try
        {
            foreach (BotHandle bot in _byId.Values)
            {
                if (bot.IsAlive() && !bot.Asleep)
                {
                    _rescue.SeeHands(bot, now);
                }
            }
        }
        catch (Exception error)
        {
            // Pauses set so far end by themselves within a second.
            LogError("[Overwatch] Watching the hands of bots before surgery failed; it is off for this raid.", error);
            _rescue = null;
        }
    }

    private void HelpInFights(float now)
    {
        if (_help is null || !_role.RunsAi() || _halted)
        {
            return;
        }

        try
        {
            _help.Update(_byId.Values, now);
        }
        catch (Exception error)
        {
            HelpFailed(error);
        }
    }

    private void HelpFailed(Exception error)
    {
        LogError("[Overwatch] Helping bots in fights failed; it is off for this raid.", error);
        _help = null;
        foreach (BotHandle bot in _byId.Values)
        {
            bot.Faces = null;
        }
    }

    private void WatchWounds(float now)
    {
        if (_wounds is null)
        {
            return;
        }

        try
        {
            foreach (BotHandle bot in _byId.Values)
            {
                if (bot.IsAlive() && !bot.Asleep)
                {
                    _wounds.See(bot, now);
                }
            }
        }
        catch (Exception error)
        {
            // Pauses set so far end by themselves within seconds.
            LogError("[Overwatch] Postponing first aid failed; it is off for this raid.", error);
            _wounds = null;
        }
    }

    private void AimForHeads(float now)
    {
        try
        {
            _heads?.Update(_byId.Values, now);
        }
        catch (Exception error)
        {
            LogError("[Overwatch] Aiming for the head failed; bots choose the part as the game does in this raid.", error);
            _heads = null;
        }
    }

    private void WatchSteps(float now)
    {
        try
        {
            _steps?.Update(_byId.Values, now);
        }
        catch (Exception error)
        {
            LogError("[Overwatch] Hearing steps failed; only the game's own hearing is left in this raid.", error);
            _steps = null;
        }
    }

    private void WatchShots(float now)
    {
        try
        {
            _alarm?.Update(_byId.Values, now);
        }
        catch (Exception error)
        {
            LogError("[Overwatch] Noticing shots failed; only the game's own sense for it is left in this raid.", error);
            _alarm = null;
            _shots?.StopTelling();
        }
    }

    private void RescueHealing(float now)
    {
        if (_rescue is null || !_role.RunsAi())
        {
            return;
        }

        try
        {
            foreach (BotHandle bot in _byId.Values)
            {
                if (bot.IsAlive())
                {
                    _rescue.See(bot, now);
                }
            }
        }
        catch (Exception error)
        {
            // Bots then heal as the game lets them.
            LogError("[Overwatch] Ending stuck treatments failed; it is off for this raid.", error);
            _rescue = null;
        }
    }

    private void WatchDoors(float now)
    {
        if (_doorWatch is null)
        {
            return;
        }

        foreach (BotHandle bot in _byId.Values)
        {
            if (bot.IsAlive())
            {
                _doorWatch.See(bot, now);
            }
        }
    }

    private void SlowUpdate(float now)
    {
        _paths?.EverySecond();
        _doors?.EverySecond();
        RaidRole current = FikaRole.Read();
        if (current != _role)
        {
            log.LogWarning($"[Raid] Role changed from {_role} to {current}.");
            Record(new NoteRecord(now, $"Role changed from {_role} to {current}"));
            _role = current;
            if (!current.RunsAi())
            {
                _sleepers?.WakeAll();
                _sleepers = null;
                ReleaseAll("role changed", now);
                return;
            }
        }

        if (_modules.OfType<Overwatch>().FirstOrDefault() is { } overwatch)
        {
            Guard(overwatch, "characters", () =>
            {
                overwatch.Characters.Update(_byId.Values, now);
                overwatch.Squads.Update(_byId.Values, now);
            });
        }

        RescueHealing(now);
        CatchFalls(now);
        _practice?.EverySecond();
        ReadTasks(now);
        ReadHumans(now);
        ReportEarly(now);
        RecordForMap(now);
        _shots?.EverySecond();
        int alive = 0;
        foreach (BotHandle bot in _bots.Values)
        {
            if (!bot.IsAlive())
            {
                continue;
            }

            alive++;
            DropLostTarget(bot, now);
            if (bot.Group == BotGroup.Pmc && !bot.Asleep && !bot.HasEnemy())
            {
                float health = bot.Health();
                _stats.CalmPmc = (_stats.CalmPmc.All + 1, _stats.CalmPmc.Healthy + (health >= PartRules.Healed ? 1 : 0), _stats.CalmPmc.Hurt + (health < 0.75f ? 1 : 0));
            }

            if (bot.RefreshAgent(out IntPtr previous))
            {
                FollowNewAgent(bot, previous, now);
            }
        }

        _stats.MaxBots = Math.Max(_stats.MaxBots, alive);
        _stats.MaxUntracked = Math.Max(_stats.MaxUntracked, CountUntracked());
        if (_blackbox?.Error is { } error && !_stats.RecordingFailed)
        {
            _stats.RecordingFailed = true;
            log.LogError($"[Blackbox] Recording stopped: {error.Message}");
        }
    }

    /// <summary>Whatever took the target out of the raid, the bot must not stay stuck on it.</summary>
    private void DropLostTarget(BotHandle bot, float now)
    {
        try
        {
            if (bot.HasLostTarget())
            {
                _stats.LostTargets++;
                Record(new NoteRecord(now, $"Bot {bot.Id} was after somebody who is no longer in the raid"));
                bot.ForgetTarget();
            }
        }
        catch (Exception error)
        {
            if (_stats.NativeErrors++ < MaxLoggedErrors)
            {
                log.LogWarning($"[Runtime] Bot {bot.Id} could not forget its target: {error.Message}");
            }
        }
    }

    private void FollowNewAgent(BotHandle bot, IntPtr previous, float now)
    {
        if (previous != IntPtr.Zero)
        {
            _byAgent.Remove(previous);
            _stats.BrainRebuilds++;
            Record(new BrainRecord(now, bot.Id));
        }

        if (bot.AgentPointer != IntPtr.Zero)
        {
            _byAgent[bot.AgentPointer] = bot;
        }

        if (previous != IntPtr.Zero)
        {
            Release(bot, "the game replaced the brain", now);
        }
    }

    private void ReadWish(BotHandle bot)
    {
        try
        {
            bot.Wish = bot.FindNativeWish();
        }
        catch (Exception error)
        {
            // Native behaviour code can throw by itself. That must not cost the module its bot.
            bot.Wish = default;
            _stats.NativeErrors++;
            if (_stats.NativeErrors <= MaxLoggedErrors)
            {
                log.LogWarning($"[Runtime] Native behaviour check failed for bot {bot.Id} ({bot.BotType}): {error.Message}");
            }
        }
    }

    /// <summary>The person at this computer is dead or out of the raid, or flies a free camera.</summary>
    private bool IsWatching()
    {
        if (_role == RaidRole.Headless)
        {
            return false;
        }

        if (Singleton<GameWorld>.Instance.MainPlayer is not { } player || player == null || !(player.HealthController?.IsAlive ?? false))
        {
            return true;
        }

        return Camera.main is { } camera && camera != null && Vector3.Distance(camera.transform.position, player.Position) > OwnCameraWithin;
    }

    /// <summary>After your death a crash would otherwise take the whole report with it. The end of the raid writes it again.</summary>
    private void ReportEarly(float now)
    {
        if (_reported || !_role.RunsAi() || _role == RaidRole.Headless || Singleton<GameWorld>.Instance.MainPlayer is not { } player || player == null
            || (player.HealthController?.IsAlive ?? true))
        {
            return;
        }

        _reported = true;
        RaidSummary.Write(Summarise(now), log, final: false);
    }

    private void ReadHumans(float now)
    {
        _humans.Clear();
        GameWorld world = Singleton<GameWorld>.Instance;
        var players = world.AllAlivePlayersList;
        IntPtr headless = _role == RaidRole.Headless ? world.MainPlayer?.Pointer ?? IntPtr.Zero : IntPtr.Zero;
        for (int i = 0; i < players.Count; i++)
        {
            Player player = players[i];
            if (player != null && !player.IsAI && player.Pointer != headless)
            {
                Vector3 position = player.Position;
                _humans.Add(position);
                RecordPlayer(player, position, now);
            }
        }
    }

    private void CloseShots()
    {
        try
        {
            _shots?.Close();
        }
        catch (Exception error)
        {
            log.LogWarning($"[Blackbox] Listening to shots did not end cleanly: {error.Message}");
        }
    }

    private void RecordPlayer(Player player, Vector3 position, float now)
    {
        int id = player.Id;
        if (_blackbox is null || (_playersRecorded.TryGetValue(id, out var last) && now - last.Time < 5 && (position - last.Position).sqrMagnitude < 1))
        {
            return;
        }

        string? name = _playersRecorded.ContainsKey(id) ? null : NameOf(player);
        _playersRecorded[id] = (position, now);
        Record(new PlayerRecord(now, id, player.IsYourPlayer, BotHandle.ToCore(position), name));
    }

    /// <summary>For <see cref="OutriderInfo"/>.</summary>
    public string? DoingOf(int body) => FindBody(body)?.Mind.Lease is { } lease ? $"{lease.Owner}: {lease.Reason}" : null;

    /// <summary>For <see cref="OutriderInfo"/>. The numbers of the bot and the time are left out, because the caller has its own.</summary>
    public string? CharacterOf(int body) =>
        FindBody(body)?.Description is { } description ? JsonSerializer.Serialize(description with { Bot = 0, Time = 0 }, RecordJson.Options)[1..^1] : null;

    /// <summary>For <see cref="OutriderInfo"/>.</summary>
    public string HotZonesAsText() => JsonSerializer.Serialize(_hotZones.Select(zone => new { name = zone.Name, x = zone.X, y = zone.Y, z = zone.Z }));

    private BotHandle? FindBody(int body)
    {
        foreach (BotHandle bot in _byId.Values)
        {
            if (bot.HasBody(body))
            {
                return bot;
            }
        }

        return null;
    }

    private void RecordProfile(BotHandle bot)
    {
        if (_blackbox is null)
        {
            return;
        }

        try
        {
            if (bot.ReadProfile(Now()) is { } profile)
            {
                Record(profile);
            }
        }
        catch (Exception error)
        {
            // Odd equipment must not cost a bot its place in the raid.
            if (!_profileFailed)
            {
                _profileFailed = true;
                Record(new NoteRecord(Now(), $"Could not read the profile of bot {bot.Id}: {error.GetType().Name}: {error.Message}"));
            }
        }
    }

    /// <summary>Scavs and bosses have Russian names, which the game itself can write in Latin letters.</summary>
    private string? NameOf(Player? player)
    {
        if (_blackbox is null)
        {
            return null;
        }

        try
        {
            string? name = player?.Profile?.CorrectedNickname;
            return string.IsNullOrWhiteSpace(name) ? null : name.Any(letter => letter is >= '\u0400' and <= '\u04ff') ? Transliteration.Transliterate(name) : name;
        }
        catch (Exception)
        {
            // A raid without a name is still worth recording.
            return null;
        }
    }

    /// <summary>Ways to other maps, with the name of that map.</summary>
    private void RecordPassages(float now)
    {
        try
        {
            foreach (EFT.Interactive.TransitPoint passage in PlaceFinder.All<EFT.Interactive.TransitPoint>())
            {
                if (passage.parameters is { active: true } about)
                {
                    string key = about.target + " Name";
                    string name = LocalizationExtensions.Localized(key, (string)null!) is { Length: > 0 } known && known != key ? known : LocalizationExtensions.Localized(about.description ?? "", (string)null!) ?? "";
                    Record(new PlaceRecord(now, "passage", name.Length > 0 ? name : "Another map", BotHandle.ToCore(passage.transform.position)));
                }
            }
        }
        catch (Exception error)
        {
            log.LogWarning($"[Blackbox] Ways to other maps are missing in the recording: {error.Message}");
        }
    }

    /// <summary>Squads, exits and dangerous ground, which only a replay needs.</summary>
    private void RecordForMap(float now)
    {
        if (_blackbox is null)
        {
            return;
        }

        if (!_areasRecorded)
        {
            _areasRecorded = true;
            foreach (DangerBox box in _dangers.Boxes)
            {
                Record(new AreaRecord(now, box.Kind, box.Outline()));
            }

            RecordPassages(now);
        }

        if (!_exitsRecorded && _modules.OfType<Errand>().FirstOrDefault()?.Departures is { OnMap.Count: > 0 } departures)
        {
            _exitsRecorded = true;
            foreach ((string name, Vec3 position, bool forBots) in departures.OnMap)
            {
                Record(new PlaceRecord(now, forBots ? "exit" : "player exit", name, position));
            }
        }

        if (now < _nextSquads)
        {
            return;
        }

        _nextSquads = now + 10;
        foreach (BotHandle bot in _byId.Values)
        {
            if (!bot.IsAlive())
            {
                continue;
            }

            int leader = bot.LeaderBody() is { } body ? _byId.Values.FirstOrDefault(other => other.HasBody(body))?.Id ?? 0 : 0;
            if (leader != _leaders.GetValueOrDefault(bot.Id))
            {
                _leaders[bot.Id] = leader;
                Record(new SquadRecord(now, bot.Id, leader));
            }
        }
    }

    /// <summary>Where human players look who are aiming now.</summary>
    private List<(Vec3 From, Vec3 Direction)> ReadAims()
    {
        _aims.Clear();
        var players = Singleton<GameWorld>.Instance.AllAlivePlayersList;
        for (int i = 0; i < players.Count; i++)
        {
            Player player = players[i];
            if (player != null && !player.IsAI && player.ProceduralWeaponAnimation is { IsAiming: true })
            {
                _aims.Add((BotHandle.ToCore(player.Position), BotHandle.ToCore(player.LookDirection)));
            }
        }

        return _aims;
    }

    /// <returns>Active bots the game knows but Outrider does not. Should always be zero.</returns>
    private int CountUntracked()
    {
        int missing = 0;
        var owners = _controller?.Bots?.BotOwners;
        if (owners is null)
        {
            return 0;
        }

        foreach (BotOwner owner in owners)
        {
            missing += owner != null && owner.BotState == EBotState.Active && !_bots.ContainsKey(owner.Pointer) ? 1 : 0;
        }

        return missing;
    }

    private void RecordPerformance(float now)
    {
        (double frame, double outrider, double brains) = _meter.TakeAverages();
        if (_blackbox is null)
        {
            return;
        }

        Span<int> tiers = stackalloc int[4];
        foreach (BotHandle bot in _bots.Values)
        {
            tiers[(int)bot.Mind.Tier]++;
        }

        (long Requests, long Failures, long Skipped, double Ms) paths =
            (_paths?.Requests ?? 0, _paths?.Failures ?? 0, _stats.SkippedTotal, _paths?.SearchMs ?? 0);
        Record(new PerfRecord(now, _bots.Count, tiers[0], tiers[1], tiers[2], tiers[3], Math.Round(frame, 3),
            Math.Round(outrider, 4), Math.Round(brains, 4), _scheduler.MaxBacklog, _blackbox.Dropped,
            (int)(paths.Requests - _pathsAtPerf.Requests), (int)(paths.Failures - _pathsAtPerf.Failures),
            (int)(paths.Skipped - _pathsAtPerf.Skipped), Math.Round(paths.Ms - _pathsAtPerf.Ms, 1), _sleepers?.Count ?? 0));
        _pathsAtPerf = paths;
    }

    private void CreateModules()
    {
        foreach (ModuleId id in new[] { ModuleId.Overwatch, ModuleId.Magpie, ModuleId.Errand })
        {
            if (_on.Has(id))
            {
                _modules.Add(id == ModuleId.Overwatch
                    ? new Overwatch(_navigator, new Characters(settings, _casting, Record), new Squads(settings.SquadStyle.Value, _casting, Note), _covers, _byId, settings.Peek.Value, settings.Flank.Value, settings.Push.Value, settings.Corners.Value, settings.Grenades.Value, settings.Suppress.Value, _help, IsPlayerAlive)
                    : id == ModuleId.Errand ? new Errand(settings, _navigator, _controller?.CoversData, _covers, new Departures(RaidLength(), _dangers, settings.Leave.Value, _byId, _humans, () => _waves?.SpawnPoints ?? [], (bot, reason) => Release(bot, reason, Now()), Note), Note)
                    : new Magpie(_navigator, _pace = new LootPace(new LootTime(settings.LootTime.Value))));
            }
        }

        if (_on.Has(ModuleId.Developer))
        {
            _modules.Add(new TakeoverTest(settings, log, _navigator, _doors!));
        }
    }

    private void Guard(IBotModule module, string operation, Action action)
    {
        try
        {
            action();
        }
        catch (Exception error)
        {
            Fault(module, operation, error);
        }
    }

    /// <summary>Gives the bot back after an error. A module that makes too many is off for the rest of the raid.</summary>
    private void Fault(IBotModule module, string operation, Exception error, BotHandle? bot = null)
    {
        if (!_modules.Contains(module))
        {
            return;
        }

        if (!_faults.Spend(module.Id))
        {
            LogError($"[{module.Id}] {operation} failed; {module.Id} goes on.", error);
            if (bot?.Mind.Lease?.Owner == module.Id)
            {
                Release(bot, "error", Now());
            }

            return;
        }

        _modules.Remove(module);
        _turnedOff.Add($"{module.Id} at {Now():F0} s ({operation})");
        LogError($"[{module.Id}] {operation} failed; too many errors, {module.Id} is off for this raid.", error);
        foreach (BotHandle held in _held.Where(held => held.Mind.Lease?.Owner == module.Id).ToArray())
        {
            Release(held, $"{module.Id} failed", Now());
        }
    }

    private void LogError(string text, Exception error)
    {
        _errors++;
        if (_errors <= MaxLoggedErrors)
        {
            log.LogError($"{text} {error}");
            Record(new NoteRecord(Now(), $"{text} {error.GetType().Name}: {error.Message}"));
        }
    }

    private bool WorldIsCurrent() =>
        Singleton<GameWorld>.Instantiated && Singleton<GameWorld>.Instance.Pointer == _world;

    private void Record(BlackboxRecord record) => _blackbox?.Add(record);

    private void Note(string text) => Record(new NoteRecord(Now(), text));

    private SummaryData Summarise(float duration)
    {
        patches.SetHits(PatchTargets.BrainUpdate.Id, _stats.BrainUpdates);
        patches.SetHits(PatchTargets.BrainMeter.Id, _stats.BrainPasses);
        patches.SetHits(PatchTargets.FindPath.Id, _paths?.Requests ?? 0);
        return new SummaryData(_name, _map, _role, _on, duration, _bots.Count, _errors, _halted, _stats, _meter, _paths,
            _scheduler.MaxBacklog, _blackbox?.Dropped ?? 0, patches.Hits, _modules.OfType<TakeoverTest>().FirstOrDefault(), _modules.OfType<Overwatch>().FirstOrDefault(), _navigator, _doors, _doorWatch, _fights, _rescue, _falls, _modules.OfType<Errand>().FirstOrDefault(), _practice?.WasOn ?? false, _modules.OfType<Magpie>().FirstOrDefault(), _loot, _script, _muster, _turnedOff.ToArray(), _blackbox?.Truncated ?? false, _sleepers, _senses?.Use ?? default, _wounds, _steps, _alarm, _staged, _unseen is { WasOn: true } ? _unseen.Forgotten : null, _friends, _heads, _help, _vehicle);
    }
}

internal sealed class RaidStats
{
    /// <summary>What bots knew about players, and about other bots.</summary>
    public KnowledgeStats AboutHumans { get; } = new();

    public KnowledgeStats AboutBots { get; } = new();

    public int Spawned { get; set; }

    /// <summary>Seconds that PMCs spent without an enemy: all, with at least 95 percent health, with less than 75.</summary>
    public (long All, long Healthy, long Hurt) CalmPmc { get; set; }

    public int MaxBots { get; set; }

    public int MaxUntracked { get; set; }

    public long BrainUpdates { get; set; }

    public long BrainUpdatesHeld { get; set; }

    public long BrainPasses { get; set; }

    public long Evaluations { get; set; }

    public Dictionary<PathAnswer, long> Skipped { get; } = [];

    public long SkippedTotal { get; private set; }

    /// <summary>Most corners the game returned with a failed search; -1 when it returned no array.</summary>
    public int FailureCorners { get; set; } = -1;

    public List<(float Time, string Text)> Marks { get; } = [];

    public int Leases { get; set; }

    public int Stalls { get; set; }

    /// <summary>Of these, how many were long because of Outrider itself.</summary>
    public int OwnStalls { get; set; }

    public int BrainRebuilds { get; set; }

    public int NativeErrors { get; set; }

    /// <summary>Bots found with a target that had left the raid.</summary>
    public int LostTargets { get; set; }

    public bool RecordingFailed { get; set; }

    public Dictionary<string, int> Releases { get; } = [];

    public void CountSkipped(PathAnswer answer)
    {
        SkippedTotal++;
        Skipped[answer] = Skipped.GetValueOrDefault(answer) + 1;
    }

    public void CountRelease(string reason) => Releases[reason] = Releases.GetValueOrDefault(reason) + 1;
}
