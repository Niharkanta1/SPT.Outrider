using System.Diagnostics;
using BepInEx.Logging;
using EFT;
using EFT.Communications;
using Outrider.Core;
using UnityEngine;

namespace Outrider.Plugin;

/// <summary>
/// Measures what the bodies of distant bots cost: brings scavs far away from the player and switches parts of them off and on.
/// The player should stand still. For testing only; solo or host.
/// </summary>
internal sealed class CostTest(ScriptAccess raid, ManualLogSource log)
{
    private const int Groups = 4;
    private const int PerGroup = 5;
    private const float FarAway = 150;
    private const float LongestSpawn = 120;
    private const float Calm = 25;
    private const float StepLength = 12;

    /// <summary>Switching itself costs time, and the first frames after it.</summary>
    private const float LeftOut = 4;
    private const int Rounds = 3;
    private readonly List<BotWaves.Group> _groups = [];
    private readonly List<BotHandle> _cast = [];
    private readonly HashSet<int> _sentAway = [];
    private readonly List<Renderer> _hidden = [];
    private readonly List<Animator> _still = [];
    private readonly List<CostStep> _steps = [];
    private readonly IReadOnlyList<BodyPart> _order = BodyCost.Order(Rounds);
    private readonly SampleStats _frames = new(8192);
    private readonly SampleStats _sleep = new();
    private readonly SampleStats _wake = new();
    private float _since;
    private float _groupsReadyAt;
    private float _now;
    private int _step = -1;
    private int _limit;
    private int _sync;
    private bool _measuring;

    public bool Running { get; private set; }

    public bool WasUsed { get; private set; }

    public void Toggle(float now)
    {
        _now = now;
        if (Running)
        {
            Finish("stopped by key");
            return;
        }

        Running = WasUsed = true;
        raid.Practice.Forced = true;
        _groups.Clear();
        _cast.Clear();
        _steps.Clear();
        _step = -1;
        _since = now;

        // With the game's own limit, a saving would only make it wait longer.
        _limit = Application.targetFrameRate;
        _sync = QualitySettings.vSyncCount;
        Vector3 you = Comfort.Common.Singleton<GameWorld>.Instance.MainPlayer.Position;
        for (int i = 0; i < Groups; i++)
        {
            _groups.Add(raid.Waves.Order(WildSpawnType.assault, PerGroup, you, FarAway));
        }

        Say("Body cost test starts. Stand still for about six minutes.");
    }

    /// <summary>About ten times a second.</summary>
    public void Update(float now)
    {
        _now = now;
        if (!Running)
        {
            return;
        }

        SendOneAway();
        if (_step < 0)
        {
            Gather();
            return;
        }

        _measuring = now - _since >= LeftOut;
        if (now - _since < StepLength)
        {
            return;
        }

        EndStep();
        if (++_step >= _order.Count)
        {
            Finish("done");
            return;
        }

        BeginStep();
    }

    public void Frame(double milliseconds)
    {
        if (!Running || _step < 0)
        {
            return;
        }

        if (Application.targetFrameRate != -1 || QualitySettings.vSyncCount != 0)
        {
            Application.targetFrameRate = -1;
            QualitySettings.vSyncCount = 0;
        }

        if (_measuring)
        {
            _frames.Add(milliseconds);
        }
    }

    public void RaidEnded()
    {
        if (Running)
        {
            Finish("the raid ended");
        }
    }

    private void Gather()
    {
        foreach (BotHandle bot in raid.Bots.Values)
        {
            if (bot.IsAlive() && !_cast.Contains(bot) && IsOurs(bot))
            {
                _cast.Add(bot);
            }
        }

        bool complete = _cast.Count >= Groups * PerGroup;
        if (!complete && _now - _since < LongestSpawn)
        {
            _groupsReadyAt = _now;
            return;
        }

        if (_cast.Count == 0)
        {
            Finish("no bot appeared");
            return;
        }

        if (_now - _groupsReadyAt < Calm)
        {
            return;
        }

        Vector3 you = Comfort.Common.Singleton<GameWorld>.Instance.MainPlayer.Position;
        float[] distances = _cast.Select(bot => Vector3.Distance(bot.Position(), you)).Order().ToArray();
        Say(FormattableString.Invariant($"{_cast.Count} scavs, {distances[0]:F0} to {distances[^1]:F0} m away; frame limit was {_limit}, vertical sync {_sync}; {_order.Count} steps of {StepLength:F0} s"));
        _step = 0;
        BeginStep();
    }

    private void BeginStep()
    {
        _since = _now;
        _measuring = false;
        _frames.Clear();
        BodyPart part = _order[_step];
        foreach (BotHandle bot in _cast.Where(bot => bot.IsAlive()))
        {
            switch (part)
            {
                case BodyPart.Everything:
                    raid.Release(bot, "body cost test");
                    Time(_sleep, bot.FallAsleep);
                    break;
                case BodyPart.Thinking:
                    raid.Release(bot, "body cost test");
                    bot.PauseThinking(true);
                    break;
                case BodyPart.Animators:
                    Switch(bot.PartsOf<Animator>(), _still, animator => animator.enabled, animator => animator.enabled = false);
                    break;
                case BodyPart.Drawing:
                    Switch(bot.PartsOf<Renderer>(), _hidden, renderer => renderer.enabled, renderer => renderer.enabled = false);
                    break;
            }
        }
    }

    private void EndStep()
    {
        BodyPart part = _order[_step];
        _measuring = false;
        int alive = _cast.Count(bot => bot.IsAlive());
        var step = new CostStep(part, _frames.Percentile(0.5), alive);
        _steps.Add(step);
        Note(FormattableString.Invariant($"Body cost step {_step + 1}, {part} {(part == BodyPart.Awake ? "" : "off")}: frame {step.FrameMs:F3} ms, p95 {_frames.Percentile(0.95):F3}, {_frames.Count} frames, {alive} bots"));
        SwitchOn();
    }

    private void SwitchOn()
    {
        foreach (BotHandle bot in _cast.Where(bot => bot.IsAlive()))
        {
            if (bot.Asleep)
            {
                Time(_wake, bot.WakeUp);
            }

            bot.PauseThinking(false);
        }

        foreach (Animator animator in _still.Where(animator => animator != null))
        {
            animator.enabled = true;
        }

        foreach (Renderer renderer in _hidden.Where(renderer => renderer != null))
        {
            renderer.enabled = true;
        }

        _still.Clear();
        _hidden.Clear();
    }

    private void Finish(string why)
    {
        Running = _measuring = false;
        SwitchOn();
        if (_step >= 0)
        {
            Application.targetFrameRate = _limit;
            QualitySettings.vSyncCount = _sync;
        }

        raid.Practice.Forced = false;
        foreach (CostSaving saving in BodyCost.Compare(_steps))
        {
            Note(FormattableString.Invariant($"Body cost, {saving.Off} off: saves {saving.FrameMs:F2} ms per frame ({saving.Least:F2} to {saving.Most:F2} in {saving.Steps} steps); {saving.PerBot * 1000:F0} microseconds per bot"));
        }

        if (_sleep.Count > 0)
        {
            Note(FormattableString.Invariant($"Switching one body off took {_sleep.Average:F2} ms, at most {_sleep.Max:F1}; on {_wake.Average:F2} ms, at most {_wake.Max:F1}"));
        }

        Say($"Body cost test over ({why}). You can leave the raid.");
    }

    private bool IsOurs(BotHandle bot) => _groups.Exists(group => group.Profiles.Contains(bot.ProfileId));

    /// <summary>Other bots would fight ours. One per call, because removing one takes milliseconds.</summary>
    private void SendOneAway()
    {
        foreach (BotHandle bot in raid.Bots.Values.ToArray())
        {
            if (bot.IsAlive() && !IsOurs(bot) && !(bot.Protected && bot.BotType != nameof(WildSpawnType.marksman)) && _sentAway.Add(bot.Id))
            {
                raid.Release(bot, "sent away by the script");
                bot.Leave(raid.Bots.Values);
                return;
            }
        }
    }

    private static void Switch<T>(IEnumerable<T> parts, List<T> changed, Func<T, bool> isOn, Action<T> off)
    {
        foreach (T part in parts)
        {
            if (isOn(part))
            {
                changed.Add(part);
                off(part);
            }
        }
    }

    private static void Time(SampleStats stats, Action action)
    {
        long start = Stopwatch.GetTimestamp();
        action();
        stats.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
    }

    private void Note(string text)
    {
        log.LogMessage($"[Cost] {text}");
        raid.Note(text);
    }

    private void Say(string text)
    {
        Note(text);
        try
        {
            NotificationManager.DisplayMessageNotification("Outrider: " + text, ENotificationDurationType.Long, ENotificationIconType.Default, null, true);
        }
        catch (Exception error)
        {
            log.LogWarning($"[Cost] The game shows no message: {error.Message}");
        }
    }
}
