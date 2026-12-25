using System.Diagnostics;
using BepInEx.Logging;
using Comfort.Common;
using EFT;
using Outrider.Core;
using UnityEngine;
using UnityEngine.AI;

namespace Outrider.Plugin;

/// <summary>Owns everything that lives for one raid. Runs on the Unity main thread only.</summary>
internal sealed class RaidRuntime(PluginSettings settings, PatchRegistry patches, ManualLogSource log)
{
    private const float TickInterval = 0.1f;
    private const float SlowInterval = 1f;
    private const float SettleTime = 20f;
    private const float MinTravel = 8f;
    private const float MaxTravel = 20f;
    private const float SampleRadius = 2f;
    private const int MaxTakeoversPerBot = 5;
    private const int MaxLoggedErrors = 20;
    private const int PathChecksPerSecond = 5;
    private const int MaxPathGaps = 500;
    private const float WishInterval = 0.5f;
    private const float OnMeshDistance = 0.5f;

    private readonly Dictionary<IntPtr, BotHandle> _bots = [];
    private readonly Dictionary<IntPtr, BotHandle> _byAgent = [];
    private readonly List<BotHandle> _work = [];
    private readonly List<TakeoverSession> _sessions = [];
    private readonly RaidMetrics _metrics = new();
    private NavMeshPath? _path;
    private bool _inRaid;
    private bool _probesDone;
    private bool _halted;
    private IntPtr _world;
    private int _nextBotId;
    private int _raidNumber;
    private int _errors;
    private int _wishErrors;
    private float _nextWish;
    private int _pathChecksLeft;
    private float _raidStart;
    private float _nextTick;
    private float _nextSlow;
    private string _map = "unknown";
    private RaidRole _role;

    public PatchRegistry Patches => patches;

    public void StartRaid()
    {
        if (_inRaid)
        {
            EndRaid("new raid started");
        }

        _inRaid = true;
        _probesDone = false;
        _halted = false;
        _raidNumber++;
        _raidStart = Time.time;
        _nextTick = _nextSlow = _nextWish = 0;
        _wishErrors = 0;
        FikaRole.Find();
        _pathChecksLeft = 0;
        _role = FikaRole.Read();
        GameWorld? world = Singleton<GameWorld>.Instantiated ? Singleton<GameWorld>.Instance : null;
        _world = world?.Pointer ?? IntPtr.Zero;
        _map = world?.LocationId ?? "unknown";
        log.LogInfo($"[Raid] Started #{_raidNumber} on {_map}. Role: {_role}. AI active: {_role.RunsAi()}.");
    }

    public void EndRaid(string reason)
    {
        if (!_inRaid)
        {
            return;
        }

        _inRaid = false;
        int botsLeft = _bots.Count;
        foreach (BotHandle bot in _bots.Values)
        {
            bot.Session?.BotLost(LostReason.RaidEnded, Time.time);
        }

        WriteReport(botsLeft);
        _bots.Clear();
        _byAgent.Clear();
        _work.Clear();
        _sessions.Clear();
        _metrics.Clear();
        _path = null;
        patches.ClearHits();
        log.LogInfo($"[Raid] Ended #{_raidNumber}: {reason}. Bots still registered at the end: {botsLeft}.");
    }

    public void AddBot(BotOwner owner)
    {
        if (_inRaid && _role.RunsAi() && !_bots.ContainsKey(owner.Pointer))
        {
            _bots.Add(owner.Pointer, new BotHandle(owner, ++_nextBotId));
        }
    }

    public void RemoveBot(IntPtr pointer)
    {
        if (_bots.Remove(pointer, out BotHandle? bot))
        {
            bot.Session?.BotLost(bot.IsDead() ? LostReason.Died : LostReason.Removed, Time.time);
            _byAgent.Remove(bot.AgentPointer);
        }
    }

    /// <returns>True when the native brain should run.</returns>
    public bool OnBrainUpdate(IntPtr agent)
    {
        long start = Stopwatch.GetTimestamp();
        bool runNative = true;
        if (_byAgent.TryGetValue(agent, out BotHandle? bot))
        {
            runNative = _halted || !bot.Held;
            if (runNative)
            {
                bot.NativeUpdates++;
            }
        }

        _metrics.HookMicroseconds.Add(Stopwatch.GetElapsedTime(start).TotalMicroseconds);
        return runNative;
    }

    public void OnBrainsMeasured(double milliseconds)
    {
        if (_inRaid)
        {
            _metrics.BrainsMilliseconds.Add(milliseconds);
        }
    }

    public void OnNativePath(Vector3 from, Vector3 to, bool found)
    {
        if (!_inRaid)
        {
            return;
        }

        _metrics.Paths++;
        if (found)
        {
            return;
        }

        _metrics.PathFailures++;
        if (_pathChecksLeft <= 0 || _metrics.PathGaps.Count >= MaxPathGaps)
        {
            return;
        }

        _pathChecksLeft--;
        _metrics.PathGaps.Add(CheckPath(from, to));
    }

    public void FrameUpdate()
    {
        if (!_inRaid)
        {
            return;
        }

        try
        {
            float now = Time.time;
            if (now >= _nextSlow && !WorldIsCurrent())
            {
                EndRaid("game world is gone");
                return;
            }

            if (!_role.RunsAi())
            {
                return;
            }

            HandleKeys();
            if (_halted)
            {
                ReleaseAll(now);
            }

            if (now >= _nextTick)
            {
                _nextTick = now + TickInterval;
                TickSessions(now);
            }

            if (settings.WatchNative.Value && !_halted && now >= _nextWish)
            {
                _nextWish = now + WishInterval;
                WatchNativeWishes();
            }

            if (now >= _nextSlow)
            {
                _nextSlow = now + SlowInterval;
                SlowUpdate(now);
            }
        }
        catch (Exception error)
        {
            Fail("frame update", error);
        }
    }

    /// <summary>
    /// Logs a limited number of errors and stops all takeovers for this raid. The native brains run again
    /// from their next update; movement is cleaned up on the next frame.
    /// </summary>
    public void Fail(string operation, Exception error)
    {
        _errors++;
        if (_errors <= MaxLoggedErrors)
        {
            log.LogError($"[Runtime] {operation} failed; takeovers stop for this raid. {error}");
        }

        _halted = true;
    }

    private bool WorldIsCurrent() =>
        Singleton<GameWorld>.Instantiated && Singleton<GameWorld>.Instance.Pointer == _world;

    private void SlowUpdate(float now)
    {
        _pathChecksLeft = PathChecksPerSecond;
        RaidRole current = FikaRole.Read();
        if (current != _role)
        {
            log.LogWarning($"[Raid] Role changed from {_role} to {current}.");
            _role = current;
            if (!current.RunsAi())
            {
                ReleaseAll(now);
                return;
            }
        }

        foreach (BotHandle bot in _bots.Values)
        {
            if (bot.IsAlive() && bot.RefreshAgent(out IntPtr previous))
            {
                FollowNewAgent(bot, previous, now);
            }
        }

        MeasureSnapshots();
        if (now - _raidStart < SettleTime)
        {
            return;
        }

        if (settings.NativeProbes.Value && !_probesDone && _byAgent.Count > 0)
        {
            _probesDone = true;
            _metrics.Probes.AddRange(NativeProbes.Run(_byAgent.Values.First().Position(), log));
        }

        if (settings.AutoProof.Value && settings.InstallBrainHook.Value && !_halted)
        {
            StartNextTakeover(now);
        }
    }

    private void FollowNewAgent(BotHandle bot, IntPtr previous, float now)
    {
        if (previous != IntPtr.Zero)
        {
            _byAgent.Remove(previous);
            _metrics.BrainRebuilds++;
            log.LogInfo($"[Raid] Bot {bot.Id} ({bot.BotType}) got a new brain. Held at the time: {bot.Held}.");
        }

        if (bot.AgentPointer != IntPtr.Zero)
        {
            _byAgent[bot.AgentPointer] = bot;
        }

        if (previous != IntPtr.Zero)
        {
            Release(bot, MoveResult.Interrupted, now);
        }
    }

    /// <summary>Measurement only: records what the native brain would do with each held bot.</summary>
    private void WatchNativeWishes()
    {
        _work.Clear();
        _work.AddRange(_byAgent.Values);
        foreach (BotHandle bot in _work)
        {
            if (!bot.Held || !bot.IsAlive())
            {
                continue;
            }

            try
            {
                (string? wanted, int priority) = bot.FindNativeWish();
                _metrics.NativeWishes.Add(_sessions.IndexOf(bot.Session!), bot.Session!.LayerBefore, wanted, priority);
            }
            catch (Exception error)
            {
                // Native behaviour code can throw by itself, so this must not stop the takeovers.
                _metrics.NativeWishErrors++;
                if (++_wishErrors <= MaxLoggedErrors)
                {
                    log.LogWarning($"[Watch] Native behaviour check failed for bot {bot.Id} ({bot.BotType}): {error.Message}");
                }
            }
        }
    }

    private PathGap CheckPath(Vector3 from, Vector3 to)
    {
        _path ??= new NavMeshPath();
        bool calculated = NavMesh.CalculatePath(from, to, NavMesh.AllAreas, _path);
        PathOutcome outcome = !calculated ? PathOutcome.None : _path.status switch
        {
            NavMeshPathStatus.PathComplete => PathOutcome.Complete,
            NavMeshPathStatus.PathPartial => PathOutcome.Partial,
            _ => PathOutcome.None,
        };
        float shortBy = Vector3.Distance(from, to);
        if (outcome != PathOutcome.None)
        {
            var corners = _path.corners;
            if (corners.Length > 0)
            {
                shortBy = Vector3.Distance(corners[corners.Length - 1], to);
            }
        }

        return new PathGap(BotHandle.ToCore(from), BotHandle.ToCore(to), outcome, shortBy, IsOnMesh(from), IsOnMesh(to));
    }

    private static bool IsOnMesh(Vector3 point) =>
        NavMesh.SamplePosition(point, out _, OnMeshDistance, NavMesh.AllAreas);

    private void MeasureSnapshots()
    {
        int count = 0;
        long bytes = GC.GetAllocatedBytesForCurrentThread();
        long start = Stopwatch.GetTimestamp();
        foreach (BotHandle bot in _byAgent.Values)
        {
            if (bot.IsAlive())
            {
                bot.ReadSnapshot();
                count++;
            }
        }

        if (count > 0)
        {
            _metrics.SnapshotMicroseconds.Add(Stopwatch.GetElapsedTime(start).TotalMicroseconds / count);
            _metrics.SnapshotBytes.Add((GC.GetAllocatedBytesForCurrentThread() - bytes) / (double)count);
            _metrics.MaxBots = Math.Max(_metrics.MaxBots, count);
        }
    }

    private void StartNextTakeover(float now)
    {
        int active = _sessions.Count(session => session.Phase != TakeoverPhase.Finished);
        int useful = _sessions.Count(session => session.Release is not ReleaseResult.BotLost && session.Move != MoveResult.PathRejected);
        if (active >= settings.ProofConcurrency.Value || useful >= settings.ProofCount.Value)
        {
            return;
        }

        BotHandle? next = null;
        foreach (BotHandle bot in _byAgent.Values)
        {
            bool available = bot.Session is null or { Phase: TakeoverPhase.Finished };
            if (available && bot.Takeovers < MaxTakeoversPerBot && bot.Takeovers < (next?.Takeovers ?? int.MaxValue)
                && bot.IsAlive() && !bot.HasEnemy())
            {
                next = bot;
            }
        }

        if (next is not null && TryPickDestination(next.Position(), out Vector3 destination))
        {
            TakeOver(next, destination, now);
        }
    }

    private bool TryPickDestination(Vector3 origin, out Vector3 destination)
    {
        const int attempts = 6;
        for (int i = 0; i < attempts; i++)
        {
            float angle = UnityEngine.Random.value * Mathf.PI * 2;
            float distance = Mathf.Lerp(MinTravel, MaxTravel, UnityEngine.Random.value);
            var offset = new Vector3(Mathf.Cos(angle) * distance, 0, Mathf.Sin(angle) * distance);
            if (NavMesh.SamplePosition(origin + offset, out NavMeshHit hit, SampleRadius, NavMesh.AllAreas)
                && HasCompletePath(origin, hit.position))
            {
                destination = hit.position;
                return true;
            }
        }

        destination = default;
        return false;
    }

    private bool HasCompletePath(Vector3 from, Vector3 to)
    {
        _path ??= new NavMeshPath();
        return NavMesh.CalculatePath(from, to, NavMesh.AllAreas, _path) && _path.status == NavMeshPathStatus.PathComplete;
    }

    private void TakeOver(BotHandle bot, Vector3 destination, float now)
    {
        bot.Session = new TakeoverSession(bot.Id, BotHandle.ToCore(bot.Position()), BotHandle.ToCore(destination), now, TakeoverSettings.Default)
        {
            BotType = bot.BotType,
            LayerBefore = bot.ActiveLayer(),
            DecisionBefore = bot.Decision(),
        };
        bot.Takeovers++;
        _sessions.Add(bot.Session);
        if (!bot.MoveTo(destination))
        {
            Release(bot, MoveResult.PathRejected, now);
        }

        log.LogDebug($"[Proof] Took over bot {bot.Id}: {bot.Session.Move}.");
    }

    private void TickSessions(float now)
    {
        _work.Clear();
        _work.AddRange(_byAgent.Values);
        foreach (BotHandle bot in _work)
        {
            if (bot.Session is not { } session || session.Phase == TakeoverPhase.Finished)
            {
                continue;
            }

            bool wasHeld = session.HoldsBot;
            session.Tick(bot.Observe(now));
            if (session.HoldsBot)
            {
                bot.LookAhead();
            }
            else if (wasHeld && session.Phase == TakeoverPhase.Observing)
            {
                bot.ReturnToNative();
            }

            if (session.Phase == TakeoverPhase.Finished)
            {
                log.LogInfo($"[Proof] Bot {bot.Id} ({bot.BotType}): move {session.Move}, release {session.Release}, moved {session.DistanceAfterRelease:F1} m afterwards.");
            }
        }
    }

    private static void Release(BotHandle bot, MoveResult result, float now)
    {
        if (bot.Held)
        {
            bot.Session!.EndMove(result, bot.Observe(now));
            bot.ReturnToNative();
        }
    }

    private void ReleaseAll(float now)
    {
        foreach (BotHandle bot in _bots.Values)
        {
            if (bot.Held && bot.IsAlive())
            {
                Release(bot, MoveResult.Interrupted, now);
            }
        }
    }

    private void HandleKeys()
    {
        if (settings.ReleaseAll.Value.IsDown())
        {
            ReleaseAll(Time.time);
            log.LogInfo("[Developer] Released all bots.");
        }

        if (settings.WriteReport.Value.IsDown())
        {
            WriteReport(_bots.Count);
        }

        if (settings.TakeNearest.Value.IsDown())
        {
            SendNearestToAimPoint();
        }
    }

    private void SendNearestToAimPoint()
    {
        Player? player = Singleton<GameWorld>.Instance.MainPlayer;
        if (player == null || !settings.InstallBrainHook.Value || _halted)
        {
            return;
        }

        const float eyeHeight = 1.5f;
        const float maxAim = 100f;
        Vector3 look = player.LookDirection;
        Vector3 eye = player.Position + (Vector3.up * eyeHeight) + look;
        if (!Physics.Raycast(eye, look, out RaycastHit aim, maxAim)
            || !NavMesh.SamplePosition(aim.point, out NavMeshHit ground, SampleRadius, NavMesh.AllAreas))
        {
            log.LogInfo("[Developer] No walkable ground at the aim point.");
            return;
        }

        BotHandle? nearest = null;
        float best = float.MaxValue;
        foreach (BotHandle bot in _byAgent.Values)
        {
            if (!bot.Held && bot.IsAlive())
            {
                float distance = (bot.Position() - player.Position).sqrMagnitude;
                if (distance < best)
                {
                    best = distance;
                    nearest = bot;
                }
            }
        }

        if (nearest is null)
        {
            log.LogInfo("[Developer] No bot available.");
            return;
        }

        nearest.Session?.BotLost(LostReason.Replaced, Time.time);
        TakeOver(nearest, ground.position, Time.time);
        log.LogInfo($"[Developer] Sent bot {nearest.Id}: {nearest.Session!.Move}.");
    }

    private void WriteReport(int registeredBots)
    {
        try
        {
            patches.SetHits(PatchTargets.BrainUpdate.Id, _metrics.HookMicroseconds.Count);
            patches.SetHits(PatchTargets.BrainMeter.Id, _metrics.BrainsMilliseconds.Count);
            patches.SetHits(PatchTargets.FindPath.Id, _metrics.Paths);
            string file = ProofReport.Write(new ReportContext(
                _raidNumber, _map, _role, _halted, patches.Hits.ContainsKey(PatchTargets.BrainUpdate.Id), Time.time - _raidStart, _raidStart,
                registeredBots, _errors, _sessions, _metrics, patches.Hits));
            log.LogInfo($"[Report] {file}");
        }
        catch (Exception error)
        {
            log.LogError($"[Report] Could not write the report: {error}");
        }
    }
}
