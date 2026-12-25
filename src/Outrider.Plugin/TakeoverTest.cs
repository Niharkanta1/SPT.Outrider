using BepInEx.Logging;
using Comfort.Common;
using EFT;
using Outrider.Core;
using UnityEngine;
using UnityEngine.AI;

namespace Outrider.Plugin;

/// <summary>
/// Developer module: takes idle bots, walks them to a nearby point, gives them back and checks that
/// the native brain carries on. Exercises leases with real bots.
/// </summary>
internal sealed class TakeoverTest(PluginSettings settings, ManualLogSource log) : IBotModule
{
    private const float SettleTime = 20;
    private const float MinTravel = 8;
    private const float MaxTravel = 20;
    private const float SampleRadius = 2;
    private const float TryAgain = 2;
    private const int MaxPerBot = 5;
    private readonly Dictionary<int, State> _states = [];
    private readonly List<TakeoverSession> _sessions = [];
    private readonly NavMeshPath _path = new();

    public ModuleId Id => ModuleId.Developer;

    public IReadOnlyList<TakeoverSession> Sessions => _sessions;

    public ActivityRequest? Propose(BotHandle bot, in BotSnapshot snapshot)
    {
        State state = StateOf(bot);
        if (snapshot.HasEnemy)
        {
            state.Target = null;
        }

        if (state.Session is { HoldsBot: true } || state.Target is not null)
        {
            return Request();
        }

        if (snapshot.Time < SettleTime || snapshot.HasEnemy || snapshot.Protected
            || snapshot.Time < state.NextTry || state.Count >= MaxPerBot
            || state.Session is { Phase: not TakeoverPhase.Finished } || !HasRoom())
        {
            return null;
        }

        state.NextTry = snapshot.Time + TryAgain;
        state.Target = PickTarget(bot.Position());
        return state.Target is null ? null : Request();
    }

    public void Start(BotHandle bot, float now)
    {
        State state = StateOf(bot);
        Vector3 target = state.Target!.Value;
        state.Target = null;
        state.Count++;
        state.Bot = bot;
        state.Session = new TakeoverSession(bot.Id, BotHandle.ToCore(bot.Position()), BotHandle.ToCore(target), now, TakeoverSettings.Default)
        {
            BotType = bot.BotType,
            LayerBefore = bot.Mind.Lease?.LayerBefore,
        };
        _sessions.Add(state.Session);
        if (!bot.MoveTo(target))
        {
            state.Session.EndMove(MoveResult.PathRejected, bot.Observe(now));
        }
    }

    public string? Tick(BotHandle bot, float now)
    {
        TakeoverSession session = StateOf(bot).Session!;
        session.Tick(bot.Observe(now));
        if (!session.HoldsBot)
        {
            return $"test move {session.Move}";
        }

        bot.LookAhead();
        return null;
    }

    public void Stop(BotHandle bot, string reason, float now) =>
        StateOf(bot).Session?.EndMove(MoveResult.Interrupted, bot.Observe(now));

    public void Update(float now)
    {
        foreach (State state in _states.Values)
        {
            // Watches bots after their release. Held bots are handled in Tick.
            if (state.Session is { Phase: TakeoverPhase.Observing } session && !state.Bot!.Held)
            {
                session.Tick(state.Bot.Observe(now));
                if (session.Phase == TakeoverPhase.Finished)
                {
                    log.LogInfo($"[Test] Bot {session.BotId} ({session.BotType}): move {session.Move}, release {session.Release}, moved {session.DistanceAfterRelease:F1} m afterwards.");
                }
            }
        }

        if (settings.TakeNearest.Value.IsDown())
        {
            AimNearest(now);
        }
    }

    public void BotRemoved(BotHandle bot, bool died, float now)
    {
        if (_states.Remove(bot.Id, out State? state))
        {
            state.Session?.BotLost(died ? LostReason.Died : LostReason.Removed, now);
        }
    }

    public void RaidEnded(float now)
    {
        foreach (State state in _states.Values)
        {
            state.Session?.BotLost(LostReason.RaidEnded, now);
        }
    }

    private static ActivityRequest Request() => new(ModuleId.Developer, Activity.Objective, "takeover test");

    private State StateOf(BotHandle bot)
    {
        if (!_states.TryGetValue(bot.Id, out State? state))
        {
            _states.Add(bot.Id, state = new State { Bot = bot });
        }

        return state;
    }

    private bool HasRoom()
    {
        int active = _sessions.Count(session => session.Phase != TakeoverPhase.Finished)
            + _states.Values.Count(state => state.Target is not null);
        int useful = _sessions.Count(session => session.Release != ReleaseResult.BotLost && session.Move != MoveResult.PathRejected);
        return active < settings.TestConcurrency.Value && useful < settings.TestCount.Value;
    }

    private Vector3? PickTarget(Vector3 origin)
    {
        const int attempts = 6;
        for (int i = 0; i < attempts; i++)
        {
            float angle = UnityEngine.Random.value * Mathf.PI * 2;
            float distance = Mathf.Lerp(MinTravel, MaxTravel, UnityEngine.Random.value);
            var offset = new Vector3(Mathf.Cos(angle) * distance, 0, Mathf.Sin(angle) * distance);
            if (NavMesh.SamplePosition(origin + offset, out NavMeshHit hit, SampleRadius, NavMesh.AllAreas)
                && NavMesh.CalculatePath(origin, hit.position, NavMesh.AllAreas, _path)
                && _path.status == NavMeshPathStatus.PathComplete)
            {
                return hit.position;
            }
        }

        return null;
    }

    private void AimNearest(float now)
    {
        const float eyeHeight = 1.5f;
        const float maxAim = 100;
        Player? player = Singleton<GameWorld>.Instance.MainPlayer;
        if (player == null)
        {
            return;
        }

        Vector3 look = player.LookDirection;
        Vector3 eye = player.Position + (Vector3.up * eyeHeight) + look;
        if (!Physics.Raycast(eye, look, out RaycastHit aim, maxAim)
            || !NavMesh.SamplePosition(aim.point, out NavMeshHit ground, SampleRadius, NavMesh.AllAreas))
        {
            log.LogInfo("[Test] No walkable ground at the aim point.");
            return;
        }

        State? nearest = _states.Values
            .Where(state => state.Bot is { Held: false, Protected: false } bot && bot.IsAlive() && !bot.HasEnemy())
            .MinBy(state => (state.Bot!.Position() - player.Position).sqrMagnitude);
        if (nearest is null)
        {
            log.LogInfo("[Test] No free bot. Bots in combat and bosses are left alone.");
            return;
        }

        nearest.Session?.BotLost(LostReason.Replaced, now);
        nearest.Target = ground.position;
        log.LogInfo($"[Test] Bot {nearest.Bot!.Id} will go to the aim point at its next evaluation.");
    }

    private sealed class State
    {
        public BotHandle? Bot;
        public TakeoverSession? Session;
        public Vector3? Target;
        public float NextTry;
        public int Count;
    }
}
