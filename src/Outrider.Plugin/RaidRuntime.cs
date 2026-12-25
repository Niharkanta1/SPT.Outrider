using System.Diagnostics;
using BepInEx.Logging;
using Comfort.Common;
using EFT;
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

    /// <summary>Frames longer than this are recorded one by one.</summary>
    private const float StallMs = 50;
    private const float StallWarmUp = 20;
    private static readonly EngineSettings Engine = new();

    private readonly Dictionary<IntPtr, BotHandle> _bots = [];
    private readonly Dictionary<IntPtr, BotHandle> _byAgent = [];
    private readonly Dictionary<int, BotHandle> _byId = [];
    private readonly List<IBotModule> _modules = [];
    private readonly List<BotHandle> _held = [];
    private readonly List<Vector3> _humans = [];
    private readonly List<ActivityRequest> _requests = [];
    private readonly HashSet<string> _typesSeen = [];
    private readonly BotScheduler _scheduler = new();
    private readonly DecisionEngine _engine = new(Engine);
    private RaidStats _stats = new();
    private FrameMeter _meter = new();
    private Blackbox? _blackbox;
    private PathMonitor? _paths;
    private BotsController? _controller;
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
        _nextBotId = _errors = 0;
        _halted = false;
        _stats = new RaidStats();
        _meter = new FrameMeter();
        _due = new int[settings.MaxEvaluations.Value];
        _name = $"{DateTime.Now:yyyyMMdd-HHmmss}-raid{_raidNumber}-{string.Concat(_map.Select(c => char.IsLetterOrDigit(c) ? c : '_'))}";
        _on = _role.RunsAi() ? settings.ReadModules() : default;
        if (_on.ControlsBots && !patches.Enable(_on))
        {
            log.LogError("[Raid] The brain hook is unavailable, so modules that control bots are off.");
            _on = _on.With(ModuleId.Overwatch, false).With(ModuleId.Magpie, false).With(ModuleId.Errand, false).With(ModuleId.Developer, false);
        }

        CreateModules();
        if (_on.Has(ModuleId.Blackbox))
        {
            patches.Enable(_on);
            _blackbox = Blackbox.Open(
                new HeaderRecord(0, HeaderRecord.CurrentFormat, ModInfo.Version, gameBuild, _map, _role, DateTime.UtcNow, _on.ToString(), Engine),
                _name, settings.RecordingSize.Value * 1024L * 1024L, settings.RecordingsKept.Value, log);
            _paths = new PathMonitor(Record);
        }

        _inRaid = true;
        log.LogInfo($"[Raid] Started #{_raidNumber} on {_map}. Role: {_role}. AI active: {_role.RunsAi()}. Modules: {_on}.");
    }

    public void EndRaid(string reason)
    {
        if (!_inRaid)
        {
            return;
        }

        _inRaid = false;
        float now = Now();
        foreach (IBotModule module in _modules.ToArray())
        {
            Guard(module, "raid end", () => module.RaidEnded(now));
        }

        _blackbox?.Close(now, reason);
        if (_role.RunsAi())
        {
            RaidSummary.Write(Summarise(now), log);
        }

        log.LogInfo($"[Raid] Ended #{_raidNumber}: {reason}. Bots still registered at the end: {_bots.Count}.");
        _bots.Clear();
        _byAgent.Clear();
        _byId.Clear();
        _held.Clear();
        _humans.Clear();
        _typesSeen.Clear();
        _modules.Clear();
        _scheduler.Clear();
        _blackbox = null;
        _paths = null;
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

        var bot = new BotHandle(owner, ++_nextBotId);
        _bots.Add(owner.Pointer, bot);
        _byId.Add(bot.Id, bot);
        _scheduler.Add(bot.Id, Now(), Engine.MediumInterval);
        _stats.Spawned++;
        Record(new SpawnRecord(Now(), bot.Id, bot.BotType, bot.Protected));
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
        bot.Mind.SetLease(null);
        foreach (IBotModule module in _modules.ToArray())
        {
            Guard(module, "bot removal", () => module.BotRemoved(bot, died, now));
        }

        Record(new BotEndRecord(now, bot.Id, died ? "died" : "removed"));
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
            if (runNative)
            {
                bot.NativeUpdates++;
                _thinking = bot;
            }
            else
            {
                _stats.BrainUpdatesHeld++;
            }
        }

        _meter.AddOutrider(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        return runNative;
    }

    public void OnBrainsMeasured(double milliseconds)
    {
        _stats.BrainPasses++;
        _thinking = null;
        _meter.AddBrains(milliseconds);
    }

    public void OnNativePathStarting() => _paths?.Starting();

    public void OnNativePath(Vector3 from, Vector3 to, bool found)
    {
        if (_paths is not null)
        {
            _meter.AddOutrider(_paths.Found(from, to, found, Now(), _thinking?.Id ?? 0));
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
        try
        {
            RunFrame(Now());
        }
        catch (Exception error)
        {
            Fail("frame update", error);
        }

        _meter.AddOutrider(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        WatchFrame(Now(), Time.unscaledDeltaTime * 1000.0);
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

    /// <summary>Records a long frame with its known causes. Only with Blackbox on.</summary>
    private void WatchFrame(float now, double frameMs)
    {
        if (_paths is null)
        {
            return;
        }

        int game = Il2CppSystem.GC.CollectionCount(0);
        int mod = GC.CollectionCount(0);
        if (frameMs >= StallMs && now >= StallWarmUp)
        {
            _stats.Stalls++;
            Record(new StallRecord(now, Math.Round(frameMs, 1), Math.Round(_meter.BrainsNow, 1), Math.Round(_paths.FrameMs, 1),
                Math.Round(_meter.OutriderNow, 2), _paths.FrameRequests, _paths.FrameFailures, _paths.FrameBots,
                game - _gameCollections, mod - _modCollections));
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
            ReleaseAll("Outrider stopped", now);
            return;
        }

        if (settings.ReleaseAll.Value.IsDown())
        {
            ReleaseAll("released by key", now);
        }

        if (now >= _nextSlow)
        {
            _nextSlow = now + SlowInterval;
            SlowUpdate(now);
        }

        if (now >= _nextTick)
        {
            _nextTick = now + TickInterval;
            TickModules(now);
        }

        int count = _scheduler.Collect(now, _due);
        for (int i = 0; i < count; i++)
        {
            if (_byId.TryGetValue(_due[i], out BotHandle? bot) && bot.AgentPointer != IntPtr.Zero && bot.IsAlive())
            {
                Evaluate(bot, now);
            }
        }

        if (now >= _nextPerf)
        {
            _nextPerf = now + PerfInterval;
            RecordPerformance(now);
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
        if (_typesSeen.Add(bot.BotType))
        {
            Record(new LayersRecord(now, bot.BotType, bot.ReadLayers()));
        }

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
                Disable(module, "proposal", error);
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
            Disable(module, "start", error);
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
                Disable(module, "tick", error);
                return;
            }
        }

        for (int i = _modules.Count - 1; i >= 0; i--)
        {
            IBotModule module = _modules[i];
            Guard(module, "update", () => module.Update(now));
        }
    }

    private void SlowUpdate(float now)
    {
        _paths?.EverySecond();
        RaidRole current = FikaRole.Read();
        if (current != _role)
        {
            log.LogWarning($"[Raid] Role changed from {_role} to {current}.");
            Record(new NoteRecord(now, $"Role changed from {_role} to {current}"));
            _role = current;
            if (!current.RunsAi())
            {
                ReleaseAll("role changed", now);
                return;
            }
        }

        ReadHumans();
        int alive = 0;
        foreach (BotHandle bot in _bots.Values)
        {
            if (!bot.IsAlive())
            {
                continue;
            }

            alive++;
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

    private void ReadHumans()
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
                _humans.Add(player.Position);
            }
        }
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

        Record(new PerfRecord(now, _bots.Count, tiers[0], tiers[1], tiers[2], tiers[3], Math.Round(frame, 3),
            Math.Round(outrider, 4), Math.Round(brains, 4), _scheduler.MaxBacklog, _blackbox.Dropped));
    }

    private void CreateModules()
    {
        foreach (ModuleId id in new[] { ModuleId.Trailhead, ModuleId.Overwatch, ModuleId.Magpie, ModuleId.Errand })
        {
            if (_on.Has(id))
            {
                _modules.Add(new StubModule(id));
            }
        }

        if (_on.Has(ModuleId.Developer))
        {
            _modules.Add(new TakeoverTest(settings, log));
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
            Disable(module, operation, error);
        }
    }

    /// <summary>Turns one module off for the rest of the raid and gives its bots back.</summary>
    private void Disable(IBotModule module, string operation, Exception error)
    {
        if (!_modules.Remove(module))
        {
            return;
        }

        LogError($"[{module.Id}] {operation} failed; {module.Id} is off for this raid.", error);
        foreach (BotHandle bot in _held.Where(bot => bot.Mind.Lease?.Owner == module.Id).ToArray())
        {
            Release(bot, $"{module.Id} failed", Now());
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

    private SummaryData Summarise(float duration)
    {
        patches.SetHits(PatchTargets.BrainUpdate.Id, _stats.BrainUpdates);
        patches.SetHits(PatchTargets.BrainMeter.Id, _stats.BrainPasses);
        patches.SetHits(PatchTargets.FindPath.Id, _paths?.Requests ?? 0);
        return new SummaryData(_name, _map, _role, _on, duration, _bots.Count, _errors, _halted, _stats, _meter, _paths,
            _scheduler.MaxBacklog, _blackbox?.Dropped ?? 0, patches.Hits, _modules.OfType<TakeoverTest>().FirstOrDefault()?.Sessions ?? []);
    }
}

internal sealed class RaidStats
{
    public int Spawned { get; set; }

    public int MaxBots { get; set; }

    public int MaxUntracked { get; set; }

    public long BrainUpdates { get; set; }

    public long BrainUpdatesHeld { get; set; }

    public long BrainPasses { get; set; }

    public long Evaluations { get; set; }

    public int Leases { get; set; }

    public int Stalls { get; set; }

    public int BrainRebuilds { get; set; }

    public int NativeErrors { get; set; }

    public bool RecordingFailed { get; set; }

    public Dictionary<string, int> Releases { get; } = [];

    public void CountRelease(string reason) => Releases[reason] = Releases.GetValueOrDefault(reason) + 1;
}
