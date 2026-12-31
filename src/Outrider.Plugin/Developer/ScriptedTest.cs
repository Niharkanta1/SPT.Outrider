using System.Diagnostics;
using BepInEx.Logging;
using Comfort.Common;
using EFT;
using EFT.Communications;
using EFT.Interactive;
using Outrider.Core;
using UnityEngine;
using UnityEngine.AI;

namespace Outrider.Plugin;

/// <summary>What the scripted test needs from the raid.</summary>
internal sealed record ScriptAccess(
    IReadOnlyDictionary<int, BotHandle> Bots, BotWaves Waves, Muster? Muster, CoverMap Covers, DangerMap Dangers, Practice Practice, Overwatch? Overwatch, Magpie? Magpie, Errand? Errand,
    Action<BotHandle, string> Release, Action<string> Note, string OnlyWaves);

/// <summary>
/// Tests one feature after another in a single raid: spawns a wave of bots, puts each into a situation, watches what it does,
/// takes the wave out again. It moves the player to a spot that has everything the scenes need. For testing only; solo or host.
/// </summary>
internal sealed class ScriptedTest
{
    private const float LongestSpawn = 90;
    private const float FarAway = 150;
    private const float Settle = 5;
    private const float Pause = 3;
    private const float NoticeTime = 10;
    private const float LongestChoice = 60;

    /// <summary>Work on the choice of a spot per call. The choice is not part of any measurement.</summary>
    private const double ChoiceMs = 8;
    private const float FromBosses = 150;
    private const int MostMoves = 3;
    private readonly ScriptAccess _raid;
    private readonly ManualLogSource _log;
    private readonly Stage _stage;
    private readonly Wave[] _waves;
    private readonly List<BotWaves.Group> _groups = [];
    private readonly List<BotHandle> _cast = [];
    private readonly List<Actor> _actors = [];
    private readonly HashSet<int> _sentAway = [];

    /// <summary>Bots of this wave that already play the victim for another one.</summary>
    private readonly HashSet<int> _victims = [];

    /// <summary>Containers that a bot of the script has already.</summary>
    private readonly HashSet<IntPtr> _crates = [];
    private IEnumerator<bool>? _choice;
    private Vector3 _spot;

    /// <summary>Tries to bring the player to the spot since they last stood there.</summary>
    private int _moves;
    private Step _step;
    private int _wave;
    private float _now;
    private float _stepStart;
    private WaveReport? _report;

    public ScriptedTest(ScriptAccess raid, ManualLogSource log)
    {
        _raid = raid;
        _log = log;
        _stage = new Stage(raid.Covers, raid.Dangers);

        // The first wave checks the spawning that all others need.
        _waves =
        [
            new("Spawn ten bots at once", [(WildSpawnType.pmcBEAR, 4), (WildSpawnType.assault, 6)], 30, null, bot => Appear(bot)),
            new("Placed far away and out of sight", [(WildSpawnType.pmcBEAR, 3)], 30, Missing(raid.Muster, ModuleId.Muster), Placed) { ByMuster = true },
            new("Scavs shoot in time", [(WildSpawnType.assault, 3)], 45, null, bot => FirstShot(bot, 2)),
            new("PMCs shoot in time", [(WildSpawnType.pmcBEAR, 3)], 45, null, bot => FirstShot(bot, 1.4f)),
            new("Retreat and heal", [(WildSpawnType.pmcUSEC, 3)], 150, Missing(raid.Overwatch, ModuleId.Overwatch), Retreat),
            new("Retreat and heal again", [(WildSpawnType.pmcBEAR, 3)], 150, Missing(raid.Overwatch, ModuleId.Overwatch), Retreat),
            new("Calm bot treats its wounds", [(WildSpawnType.pmcUSEC, 2), (WildSpawnType.assault, 1)], 270, Missing(raid.Overwatch, ModuleId.Overwatch), Tend) { Quiet = true },
            new("Hit while healing", [(WildSpawnType.pmcBEAR, 3)], 60, Missing(raid.Overwatch, ModuleId.Overwatch), HitWhileHealing) { Quiet = true },
            new("Peek", [(WildSpawnType.pmcUSEC, 3)], 90, Missing(raid.Overwatch?.Peek, ModuleId.Overwatch), Peek),
            new("Search for a lost target", [(WildSpawnType.pmcBEAR, 2)], 150, Missing(raid.Overwatch, ModuleId.Overwatch), Search),
            new("Remember an enemy the game forgot", [(WildSpawnType.pmcUSEC, 3)], 150, Missing(raid.Overwatch, ModuleId.Overwatch), RememberAlone),
            new("Loot its own kill", [(WildSpawnType.pmcUSEC, 2), (WildSpawnType.assault, 2)], 150, Missing(raid.Magpie, ModuleId.Magpie), LootKill) { Quiet = true },
            new("Scav goes back to its post", [(WildSpawnType.assault, 2)], 150, Missing(raid.Errand, ModuleId.Errand), BackToPost) { Quiet = true },
            new("PMC goes to a task place", [(WildSpawnType.pmcBEAR, 1)], 150, Missing(raid.Errand, ModuleId.Errand), GoToPlace) { Quiet = true },
            new("One goes round the side", [(WildSpawnType.pmcUSEC, 2)], 150, Missing(raid.Overwatch, ModuleId.Overwatch), GoRound),
            new("Search a container the game's bots ignore", [(WildSpawnType.pmcUSEC, 2)], 90, Missing(raid.Errand, ModuleId.Errand), SearchCrate) { Quiet = true },
            new("Forget an enemy who left the raid", [(WildSpawnType.pmcUSEC, 2), (WildSpawnType.assault, 2)], 60, null, ForgetGone) { Quiet = true },
            new("Leave through an exit", [(WildSpawnType.pmcBEAR, 1)], 150, Missing(raid.Errand, ModuleId.Errand), LeaveRaid) { Quiet = true },
        ];
        string[] wanted = raid.OnlyWaves.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (wanted.Length > 0)
        {
            _waves = [.. _waves.Where(wave => wanted.Any(part => wave.Name.Contains(part, StringComparison.OrdinalIgnoreCase)))];
        }
    }

    private enum Step
    {
        Idle,
        Choosing,
        Clearing,
        Spawning,
        Settling,
        Playing,
    }

    public bool Running => _step != Step.Idle;

    /// <summary>It ran for at least a part of this raid.</summary>
    public bool WasUsed => Reports.Count > 0;

    public List<WaveReport> Reports { get; } = [];

    /// <summary>Where the test took place, and why there.</summary>
    public string Place { get; private set; } = "none";

    private static Player? You => Singleton<GameWorld>.Instance.MainPlayer is { } player && player != null ? player : null;

    public void Toggle(float now)
    {
        _now = now;
        if (Running)
        {
            Finish("stopped by key");
            return;
        }

        if (You is null)
        {
            return;
        }

        _raid.Practice.Forced = true;
        _wave = -1;
        _moves = 0;
        Say("Scripted test starts. You take no damage. Looking for a good place; you will be moved there.");
        _choice = _stage.Choose(Spots(You.Position)).GetEnumerator();
        Go(Step.Choosing);
    }

    /// <summary>About ten times a second.</summary>
    public void Update(float now)
    {
        _now = now;
        if (!Running)
        {
            return;
        }

        if (You is null)
        {
            Finish("the player is gone");
            return;
        }

        SendOneAway();
        float time = now - _stepStart;
        switch (_step)
        {
            case Step.Choosing:
                Choose(time);
                break;
            case Step.Clearing when time >= Pause:
                if (!IsOnSpot())
                {
                    break;
                }

                NextWave();
                break;
            case Step.Spawning:
                Gather(time);
                break;
            case Step.Settling when time >= Settle:
                Begin();
                break;
            case Step.Playing:
                Play(time);
                break;
        }
    }

    public void Frame(double milliseconds)
    {
        if (_report is not null && _step is Step.Spawning or Step.Settling or Step.Playing)
        {
            _report!.LongestFrameMs = Math.Max(_report.LongestFrameMs, milliseconds);
        }
    }

    public void RaidEnded()
    {
        if (Running)
        {
            Finish("the raid ended");
        }
    }

    private static string? Missing(object? part, ModuleId module) => part is null ? $"{module} is off" : null;

    private void Go(Step step)
    {
        _step = step;
        _stepStart = _now;
    }

    /// <summary>Spawn points near the player first. Bosses stay in the raid, so spots near them are out.</summary>
    private Vector3[] Spots(Vector3 you)
    {
        Vector3[] bosses = _raid.Bots.Values.Where(bot => Stays(bot) && bot.IsAlive()).Select(bot => bot.Position()).ToArray();
        return _raid.Waves.SpawnPoints.Select(point => new Vector3(point.X, point.Y, point.Z))
            .Where(point => bosses.All(boss => Vector3.Distance(boss, point) >= FromBosses))
            .OrderBy(point => Vector3.Distance(point, you)).ToArray();
    }

    private void Choose(float time)
    {
        long start = Stopwatch.GetTimestamp();
        bool more;
        do
        {
            more = _choice!.MoveNext();
        }
        while (more && Stopwatch.GetElapsedTime(start).TotalMilliseconds < ChoiceMs);

        if (more && time < LongestChoice)
        {
            return;
        }

        _choice = null;
        if (_stage.Best is not { } best)
        {
            Place = $"none of {_stage.Tried} spots is good enough";
            Finish("no good place on this map");
            return;
        }

        _spot = best.Position;
        StageOffer offer = best.Offer;
        Place = FormattableString.Invariant($"{_spot.x:F0}, {_spot.y:F0}, {_spot.z:F0}, after {_stage.Tried} spots in {time:F0} s; {(offer.Complete ? "has everything" : "lacks something")}: open {offer.Open}, hidden {offer.Hidden}, quiet {offer.Quiet}, trips {offer.Trips}, covers {offer.Covers}");
        _raid.Note($"Script: place {Place}");
        _log.LogMessage($"[Script] Place: {Place}");
        Go(Step.Clearing);
    }

    /// <summary>Brings the player to the spot if they are not there.</summary>
    private bool IsOnSpot()
    {
        if (Vector3.Distance(You!.Position, _spot) < 5)
        {
            _moves = 0;
            return true;
        }

        if (_moves++ >= MostMoves)
        {
            Finish("the game does not let you be moved");
            return false;
        }

        You.Teleport(_spot + (Vector3.up * 0.1f), true);
        Go(Step.Clearing);
        return false;
    }

    private void NextWave()
    {
        while (++_wave < _waves.Length)
        {
            Wave wave = _waves[_wave];
            _report = new WaveReport(wave.Name, _now) { Ordered = wave.Bots.Sum(order => order.Count) };
            Reports.Add(_report);
            if (wave.Missing is { } missing)
            {
                _report.Add(0, new SceneOutcome(null, missing));
                continue;
            }

            Say($"Wave {_wave + 1} of {_waves.Length}: {wave.Name}");
            _stage.Clear();
            _groups.Clear();
            _cast.Clear();
            _actors.Clear();
            _victims.Clear();
            foreach ((WildSpawnType type, int count) in wave.Bots)
            {
                _groups.Add(wave.ByMuster ? _raid.Muster!.Bring(BotGroup.Pmc, count, "scripted test", _now) : _raid.Waves.Order(type, count, _spot, wave.Quiet ? FarAway : null));
            }

            Go(Step.Spawning);
            return;
        }

        Finish("done");
    }

    private void Gather(float time)
    {
        foreach (BotHandle bot in _raid.Bots.Values)
        {
            if (bot.IsAlive() && !_cast.Contains(bot) && _groups.Exists(group => group.Profiles.Contains(bot.ProfileId)))
            {
                _cast.Add(bot);
                _report!.Arrived = _cast.Count;
                _report.SpawnSeconds = time;
            }
        }

        bool failed = _groups.TrueForAll(group => group.Error is not null);
        if (_cast.Count < _report!.Ordered && time < LongestSpawn && !failed)
        {
            return;
        }

        foreach (BotWaves.Group group in _groups.Where(group => group.Error is not null))
        {
            _report.Add(0, new SceneOutcome(_wave == 0 ? false : null, $"{group.Type}: {group.Error}"));
        }

        if (_cast.Count == 0)
        {
            _report.Add(0, new SceneOutcome(_wave == 0 ? false : null, "no bot appeared"));
            bool first = _wave == 0;
            EndWave();
            if (first)
            {
                Finish("spawning does not work here");
            }

            return;
        }

        if (_wave == 0 && _cast.Count < _report.Ordered)
        {
            _report.Add(0, new SceneOutcome(false, $"{_cast.Count} of {_report.Ordered} bots appeared"));
        }

        Go(Step.Settling);
    }

    private void Begin()
    {
        Wave wave = _waves[_wave];

        // In a mixed wave only the first type is on trial, unless the wave is about appearing at all.
        string lead = wave.Bots[0].Type.ToString();
        foreach (BotHandle bot in _cast.Where(bot => _wave == 0 || wave.ByMuster || bot.BotType == lead))
        {
            _actors.Add(new Actor(bot, wave.Scene(bot).GetEnumerator()));
        }

        if (_wave == 0)
        {
            _raid.Muster?.Hostility.Judge(_cast);
        }

        Go(Step.Playing);
    }

    private void Play(float time)
    {
        for (int i = _actors.Count - 1; i >= 0; i--)
        {
            Actor actor = _actors[i];
            SceneOutcome? outcome;
            try
            {
                outcome = _raid.Errand?.Departures.Left.TryGetValue(actor.Bot.Id, out string? exit) ?? false ? new SceneOutcome(!actor.Bot.IsAlive(), FormattableString.Invariant($"left through {exit} after {time:F0} s"))
                    : !actor.Bot.IsAlive() ? new SceneOutcome(_wave == 0 && actor.Bot.CauseOfDeath().StartsWith("Bullet"), $"died: {actor.Bot.CauseOfDeath()}")
                    : !actor.Scene.MoveNext() ? new SceneOutcome(null, "the scene ended without a result")
                    : actor.Scene.Current
                    ?? (time >= _waves[_wave].Limit ? new SceneOutcome(false, $"took longer than {_waves[_wave].Limit:F0} s; last: {actor.Bot.Mind.Lease?.Reason ?? actor.Bot.Decision() ?? "-"}") : null);
            }
            catch (Exception error)
            {
                _log.LogWarning($"[Script] {error}");
                outcome = new SceneOutcome(null, $"the script failed: {error.Message}");
            }

            if (outcome is not null)
            {
                _actors.RemoveAt(i);
                _report!.Add(actor.Bot.Id, outcome);
                _raid.Note($"Script: {_report.Name}, bot {actor.Bot.Id}: {(outcome.Good is { } good ? good ? "good" : "bad" : "not tested")}, {outcome.Detail}");
            }
        }

        if (_actors.Count == 0)
        {
            EndWave();
        }
    }

    private void EndWave()
    {
        if (_wave == 0)
        {
            _raid.Muster?.CountEnemies();
        }

        _report!.End = _now;
        _log.LogMessage($"[Script] {_report.Name}: {_report.Verdict}, {_report.Good} of {_report.Tested} good.");
        _report = null;
        _groups.Clear();
        _cast.Clear();
        Go(Step.Clearing);
    }

    private void Finish(string why)
    {
        if (_report is not null)
        {
            _report.End = _now;
            _report = null;
        }

        _groups.Clear();
        _cast.Clear();
        _actors.Clear();
        _choice = null;
        _raid.Practice.Forced = false;
        Go(Step.Idle);
        Say($"Scripted test over ({why}): {Reports.Count(wave => wave.Verdict == WaveVerdict.Passed)} of {_waves.Length} waves passed. You can leave the raid.");
    }

    /// <summary>Bosses and other special bots stay, because the game tracks them in its own way.</summary>
    private static bool Stays(BotHandle bot) => bot.Protected && bot.BotType != nameof(WildSpawnType.marksman);

    /// <summary>Everybody who is not in the current wave would disturb it. One bot per call, because removing one takes milliseconds.</summary>
    private void SendOneAway()
    {
        foreach (BotHandle bot in _raid.Bots.Values.ToArray())
        {
            if (Stays(bot) || !bot.IsAlive() || _cast.Contains(bot) || _groups.Exists(group => group.Profiles.Contains(bot.ProfileId)) || !_sentAway.Add(bot.Id))
            {
                continue;
            }

            try
            {
                _raid.Release(bot, "sent away by the script");
                bot.Leave(_raid.Bots.Values);
            }
            catch (Exception error)
            {
                _raid.Note($"Script: bot {bot.Id} could not leave: {error.Message}");
            }

            return;
        }
    }

    private void Say(string text)
    {
        _log.LogMessage($"[Script] {text}");
        _raid.Note($"Script: {text}");
        try
        {
            NotificationManager.DisplayMessageNotification("Outrider: " + text, ENotificationDurationType.Long, ENotificationIconType.Default, null, true);
        }
        catch (Exception error)
        {
            _log.LogWarning($"[Script] The game shows no message: {error.Message}");
        }
    }

    private const float ExitMargin = 5;
    private const float FromPlayer = 70;

    private void Put(BotHandle bot, Vector3 place)
    {
        _raid.Release(bot, "moved by the script");
        bot.PutAt(place);
    }

    private Vector3? QuietPlace() => _stage.FindQuiet(_spot);

    private static SceneOutcome NoPlace(string what) => new(null, $"no {what} near the spot");

    private IEnumerable<SceneOutcome?> Appear(BotHandle bot)
    {
        yield return null;
        Vector3 place = bot.Position();
        bool stands = NavMesh.SamplePosition(place, out _, 2, NavMesh.AllAreas);

        // Time for the game to judge who is whose enemy; that is counted when the wave ends.
        for (float until = _now + 2; _now < until;)
        {
            yield return null;
        }

        yield return new SceneOutcome(stands, stands ? $"{bot.BotType} stands on the ground" : FormattableString.Invariant($"{bot.BotType} is off the ground at {place.x:F0}, {place.y:F0}, {place.z:F0}"));
    }

    private IEnumerable<SceneOutcome?> Placed(BotHandle bot)
    {
        yield return null;
        var home = new Vector3(bot.Home.X, bot.Home.Y, bot.Home.Z);
        float distance = Vector3.Distance(home, _spot);
        bool seen = Muster.IsInSight(You!.Position, home);
        int together = _cast.Count(other => other != bot && bot.IsWith(other));

        // The bot is measured a moment after it appeared, so it may have moved a little.
        yield return new SceneOutcome(distance >= _raid.Muster!.Map.Distance - 5 && !seen,
            FormattableString.Invariant($"appeared {distance:F0} m away, allowed from {_raid.Muster.Map.Distance:F0} m; in sight: {seen}; others of its group: {together} of {_cast.Count - 1}; has a leader: {bot.HasLeader()}"));
    }

    /// <summary>Puts the bot into a fight with the player. Ends without a result when it works.</summary>
    private IEnumerable<SceneOutcome?> Meet(BotHandle bot)
    {
        if (_stage.FindOpen(_spot) is not { } place)
        {
            yield return NoPlace("open place");
            yield break;
        }

        Put(bot, place);
        float until = _now + 1;
        while (_now < until)
        {
            yield return null;
        }

        if (Vector3.Distance(bot.Position(), place) > 10)
        {
            yield return new SceneOutcome(null, "the bot could not be moved");
            yield break;
        }

        // Bots of your own side may start as neutrals. Being shot at changes that.
        if (!bot.Notice(You!))
        {
            bot.Hit(EBodyPart.LeftArm, EBodyPartColliderType.LeftUpperArm, 1, You!);
        }

        until = _now + NoticeTime;
        while (!bot.SeesEnemy())
        {
            bool enemy = bot.Notice(You!);
            if (!enemy && _now >= until)
            {
                yield return new SceneOutcome(null, "the bot does not count you as an enemy");
                yield break;
            }

            if (_now >= until)
            {
                yield return new SceneOutcome(null, "the bot did not see you");
                yield break;
            }

            yield return null;
        }
    }

    /// <summary>From a clear line of fire to the first trigger pull, aiming included.</summary>
    private IEnumerable<SceneOutcome?> FirstShot(BotHandle bot, float allowed)
    {
        float trigger = bot.LastTrigger();
        foreach (SceneOutcome? step in Meet(bot))
        {
            yield return step;
        }

        float seen = _now;
        float last = _now;
        float took = 0;
        while (bot.LastTrigger() <= trigger)
        {
            // A bot that runs to cover first loses the line; that time does not count.
            took += bot.HasClearShot() ? _now - last : 0;
            last = _now;
            if (_now - seen > 15)
            {
                yield return new SceneOutcome(took <= allowed ? null : false, $"{(took <= allowed ? "hardly had a clear line of fire" : "did not shoot")}; doing: {bot.Mind.Lease?.Reason ?? bot.Decision()}");
                yield break;
            }

            yield return null;
        }

        yield return new SceneOutcome(took <= allowed, FormattableString.Invariant(
            $"shot after {took:F1} s with a clear line of fire, {_now - seen:F1} s after sight, at {Vector3.Distance(bot.Position(), You!.Position):F0} m; allowed {allowed:F1} s; doing: {bot.Mind.Lease?.Reason ?? bot.Decision()}"));
    }

    private IEnumerable<SceneOutcome?> RememberAlone(BotHandle bot)
    {
        // Otherwise Outrider keeps the game from forgetting.
        FightHelp? help = _raid.Overwatch?.Help;
        if (help is not null)
        {
            help.Tracks = false;
        }

        try
        {
            foreach (SceneOutcome? step in Remember(bot))
            {
                yield return step;
            }
        }
        finally
        {
            if (help is not null)
            {
                help.Tracks = true;
            }
        }
    }

    private IEnumerable<SceneOutcome?> Remember(BotHandle bot)
    {
        // A careful bot does not go and look while the game still knows the enemy, so it shows what happens afterwards.
        bot.Personality = Personality.Draw(PersonalityChoice.Defensive, bot.BotType, _ => 0.5f);
        foreach (SceneOutcome? step in Meet(bot))
        {
            yield return step;
        }

        if (_stage.FindHidden(_spot) is not { } place)
        {
            yield return NoPlace("hidden place");
            yield break;
        }

        Put(bot, place);
        float start = _now;
        while (bot.HasEnemy())
        {
            if (_now - start > 110)
            {
                yield return new SceneOutcome(null, $"the game did not forget you in 110 s; sees you: {bot.SeesEnemy()}");
                yield break;
            }

            yield return null;
        }

        float forgotten = _now;
        while (bot.Mind.Lease?.Reason is not ("watch for a remembered enemy" or "search for a remembered enemy"))
        {
            if (bot.HasEnemy())
            {
                yield return new SceneOutcome(null, "it found you again by itself");
                yield break;
            }

            if (_now - forgotten > 15)
            {
                yield return new SceneOutcome(false, $"forgotten after {forgotten - start:F0} s and nothing done; still remembers: {bot.Contact.IsOpen}; doing: {bot.Mind.Lease?.Reason ?? bot.Decision()}");
                yield break;
            }

            yield return null;
        }

        yield return new SceneOutcome(true, FormattableString.Invariant($"the game forgot you after {forgotten - start:F0} s; then: {bot.Mind.Lease!.Reason}"));
    }

    private IEnumerable<SceneOutcome?> Retreat(BotHandle bot)
    {
        // A careful bot retreats with much health left, so one wound is enough.
        bot.Personality = bot.Personality with { Courage = 20 };
        foreach (SceneOutcome? step in Meet(bot))
        {
            yield return step;
        }

        bot.Hit(EBodyPart.LeftArm, EBodyPartColliderType.LeftUpperArm, 5, You!);
        bot.Wound(0.4f);
        float before = bot.Health();
        ShelterBehaviour shelter = _raid.Overwatch!.Shelter;
        float until = _now + 20;
        while (shelter.Runs.FindLast(run => run.Bot == bot.Id && run.Kind == ShelterKind.Retreat) is null)
        {
            if (_now >= until)
            {
                yield return new SceneOutcome(false, FormattableString.Invariant($"did not retreat with {before:P0} health; {bot.RunFlags()}; doing: {bot.Mind.Lease?.Reason ?? bot.Decision()}"));
                yield break;
            }

            yield return null;
        }

        ShelterBehaviour.Run last;
        while ((last = shelter.Runs.FindLast(run => run.Bot == bot.Id && run.Kind == ShelterKind.Retreat)!).Ended is null)
        {
            yield return null;
        }

        yield return new SceneOutcome(last.Helped > 0, FormattableString.Invariant(
            $"health {before:P0}, then {bot.Health():P0}; treatments {last.Heals}, helped {last.Helped}, refused {last.FailedHeals}; {last.Seconds:F0} s; ended: {last.Ended}"));
    }

    private IEnumerable<SceneOutcome?> Tend(BotHandle bot)
    {
        if (QuietPlace() is not { } place)
        {
            yield return NoPlace("quiet place");
            yield break;
        }

        Put(bot, place);
        float until = _now + 2;
        while (_now < until)
        {
            yield return null;
        }

        bot.Wound(0.5f);
        float before = bot.Health();
        float start = _now;
        if (bot.NextTreatment(PartRules.Healed).Step == HealStep.Done)
        {
            yield return new SceneOutcome(null, "it has no medicine");
            yield break;
        }

        // The game often finds nothing to treat for some seconds, so the end counts only when it stays like that.
        float busy = _now;
        while (bot.Health() < PartRules.Healed && _now - busy < 30)
        {
            busy = bot.IsHealing() || bot.NextTreatment(PartRules.Healed).Step != HealStep.Done ? _now : busy;
            if (bot.HasEnemy())
            {
                yield return new SceneOutcome(null, FormattableString.Invariant($"it met an enemy after {_now - start:F0} s; health {before:P0}, then {bot.Health():P0}"));
                yield break;
            }

            if (_now - start > 255)
            {
                yield return new SceneOutcome(false, FormattableString.Invariant($"health {before:P0}, then {bot.Health():P0}; bleeding: {bot.IsBleeding()}; next: {bot.NextTreatment(PartRules.Healed)}; {bot.CareFlags()}; asleep: {bot.IsAsleep()}; doing: {bot.Mind.Lease?.Reason ?? bot.Decision()}"));
                yield break;
            }

            yield return null;
        }

        yield return new SceneOutcome(bot.Health() >= PartRules.Healed, FormattableString.Invariant($"health {before:P0}, then {bot.Health():P0} after {_now - start:F0} s; {bot.CareFlags()}"));
    }

    private IEnumerable<SceneOutcome?> HitWhileHealing(BotHandle bot)
    {
        if (QuietPlace() is not { } place)
        {
            yield return NoPlace("quiet place");
            yield break;
        }

        Put(bot, place);
        float until = _now + 2;
        while (_now < until)
        {
            yield return null;
        }

        bot.Wound(0.5f);
        until = _now + 40;
        while (!bot.IsHealing())
        {
            if (_now >= until)
            {
                yield return new SceneOutcome(null, $"it never began to heal; doing: {bot.Mind.Lease?.Reason ?? bot.Decision()}");
                yield break;
            }

            yield return null;
        }

        // Bots put the weapon away during the first second. A cancel in that moment is what leaves them helpless.
        until = _now + (UnityEngine.Random.value * 0.8f);
        while (_now < until)
        {
            yield return null;
        }

        bot.Hit(EBodyPart.RightArm, EBodyPartColliderType.RightUpperArm, 3, You!);
        float hit = _now;
        while (bot.IsHealing() || !bot.IsWeaponReady())
        {
            if (_now - hit > 1 && bot.Decision() == "heal")
            {
                // Without an enemy in sight that is a sound choice, and it hides how long the cancel took.
                yield return new SceneOutcome(null, FormattableString.Invariant($"the game sent it to cover and healed it again {_now - hit:F1} s after the hit"));
                yield break;
            }

            if (_now - hit > 15)
            {
                yield return new SceneOutcome(false, $"helpless for more than 15 s; {bot.TreatmentFlags()}, weapon ready {bot.IsWeaponReady()}");
                yield break;
            }

            yield return null;
        }

        float helpless = _now - hit;
        yield return new SceneOutcome(helpless <= 6, FormattableString.Invariant($"ready to fight {helpless:F1} s after the hit"));
    }

    private IEnumerable<SceneOutcome?> Peek(BotHandle bot)
    {
        foreach (SceneOutcome? step in Meet(bot))
        {
            yield return step;
        }

        if (_stage.FindPeekPlace(bot, _spot) is not { } cover)
        {
            yield return NoPlace("cover to peek from");
            yield break;
        }

        Put(bot, cover.Position);
        bot.TakeCoverPoint(cover);
        float start = _now;
        bool lost = false;
        while (bot.Mind.Lease?.Reason != "peek")
        {
            lost |= !bot.SeesEnemy();
            if (_raid.Overwatch!.Search.Searches.Exists(entry => entry.Bot == bot.Id))
            {
                yield return new SceneOutcome(null, "it went to look for you instead, which is fine too");
                yield break;
            }

            if (_now - start > 60)
            {
                yield return new SceneOutcome(lost ? false : null, !lost ? "the bot saw you all the time" : $"did not peek; in cover: {bot.InCover()}; doing: {bot.Mind.Lease?.Reason ?? bot.Decision()}");
                yield break;
            }

            yield return null;
        }

        yield return new SceneOutcome(true, FormattableString.Invariant($"peeked after {_now - start:F0} s"));
    }

    private IEnumerable<SceneOutcome?> Search(BotHandle bot)
    {
        bot.Personality = bot.Personality with { Aggression = 70, Persistence = 70 };
        foreach (SceneOutcome? step in Meet(bot))
        {
            yield return step;
        }

        if (_stage.FindHidden(_spot) is not { } place)
        {
            yield return NoPlace("hidden place");
            yield break;
        }

        // The bot loses the player instead of the player running from the bot.
        Put(bot, place);
        float start = _now;
        bool lost = false;
        List<SearchBehaviour.Search> searches = _raid.Overwatch!.Search.Searches;
        while (searches.FindLast(entry => entry.Bot == bot.Id) is null)
        {
            lost |= !bot.SeesEnemy();
            if (lost && bot.SeesEnemy() && _now - start > 3)
            {
                yield return new SceneOutcome(true, FormattableString.Invariant($"the game's own movement found you again after {_now - start:F0} s"));
                yield break;
            }

            if (_now - start > 45)
            {
                yield return new SceneOutcome(lost ? false : null, !lost ? "the bot saw you all the time" : $"did not search; sees you: {bot.SeesEnemy()}; doing: {bot.Mind.Lease?.Reason ?? bot.Decision()}");
                yield break;
            }

            yield return null;
        }

        SearchBehaviour.Search search = searches.FindLast(entry => entry.Bot == bot.Id)!;
        while (search.Ended is null)
        {
            yield return null;
        }

        yield return new SceneOutcome(search.Ended == "saw the target" || search.Checked > 0,
            FormattableString.Invariant($"began after {search.LostFor:F0} s, came within {search.Nearest:F0} m, places {search.Checked}, ended: {search.Ended}"));
    }

    /// <summary>A scav leaves the map while a PMC fights it. The PMC must not keep it as its target.</summary>
    private IEnumerable<SceneOutcome?> ForgetGone(BotHandle bot)
    {
        BotHandle? target = _cast.Find(other => other.BotType == nameof(WildSpawnType.assault) && other.IsAlive() && _victims.Add(other.Id));
        if (target is null)
        {
            yield return new SceneOutcome(null, "no scav left for it");
            yield break;
        }

        if (QuietPlace() is not { } place || _stage.Find(place, 12, 30, place, seen: true) is not { } other)
        {
            yield return NoPlace("quiet place");
            yield break;
        }

        Put(bot, place);
        Put(target, other);
        for (float until = _now + 1; _now < until;)
        {
            yield return null;
        }

        // The dice may have made the two groups neutral. A hit always starts a fight.
        if (target.IsAlive() && bot.IsAlive())
        {
            bot.GrazedBy(target);
        }

        float began = _now;
        while (!bot.IsAfter(target))
        {
            if (_now - began > 30)
            {
                yield return new SceneOutcome(null, "it never took the scav for its target, so nobody left");
                yield break;
            }

            if (!target.IsAlive() || !bot.IsAlive())
            {
                yield return new SceneOutcome(null, "one of them died first");
                yield break;
            }

            yield return null;
        }

        _raid.Release(target, "leaves while somebody fights it");
        target.Leave(_raid.Bots.Values);
        for (float until = _now + 5; _now < until;)
        {
            if (bot.IsAlive() && bot.HasLostTarget())
            {
                yield return new SceneOutcome(false, "still after the scav that left");
                yield break;
            }

            yield return null;
        }

        yield return new SceneOutcome(true, "forgot the scav that left at once");
    }

    private IEnumerable<SceneOutcome?> LootKill(BotHandle bot)
    {
        BotHandle? victim = _cast.Find(other => other.BotType == nameof(WildSpawnType.assault) && other.IsAlive() && _victims.Add(other.Id));
        if (victim is null)
        {
            yield return new SceneOutcome(null, "no scav left for it");
            yield break;
        }

        if (QuietPlace() is not { } place || _stage.Find(place, 8, 20, place, seen: true) is not { } other)
        {
            yield return NoPlace("quiet place");
            yield break;
        }

        Put(bot, place);
        Put(victim, other);
        float until = _now + 1;
        while (_now < until)
        {
            yield return null;
        }

        if (victim.IsAlive())
        {
            victim.KilledBy(bot);
        }

        float start = _now;
        int kills = _raid.Magpie!.Kills;
        while (!_raid.Magpie.LastEnd.ContainsKey(bot.Id))
        {
            if (bot.Decision() == "deadBody")
            {
                yield return new SceneOutcome(true, FormattableString.Invariant($"the game itself sent it to a body after {_now - start:F0} s"));
                yield break;
            }

            if (_now - start > 120)
            {
                yield return new SceneOutcome(false, $"left the body alone; victim dead: {!victim.IsAlive()}; kills noticed: {_raid.Magpie.Kills}, before {kills}; doing: {bot.Mind.Lease?.Reason ?? bot.Decision()}");
                yield break;
            }

            yield return null;
        }

        string end = _raid.Magpie.LastEnd[bot.Id];
        yield return new SceneOutcome(end is "looted" or "native Utility peace", FormattableString.Invariant($"{end}, {_now - start:F0} s after the kill"));
    }

    private IEnumerable<SceneOutcome?> BackToPost(BotHandle bot)
    {
        Errand errand = _raid.Errand!;
        float leash = errand.Post.Leash;
        if (leash <= 0)
        {
            yield return new SceneOutcome(null, "the setting lets scavs roam");
            yield break;
        }

        if (QuietPlace() is not { } home || _stage.Find(home, leash + 15, leash + 45, _spot, seen: false, _spot, Stage.TripDistance) is not { } away)
        {
            yield return NoPlace("quiet place");
            yield break;
        }

        bot.Home = BotHandle.ToCore(home);
        Put(bot, away);
        errand.SendNow(bot, null, _now);
        float start = _now;
        while (Vector3.Distance(bot.Position(), home) > leash)
        {
            if (_now - start > 120)
            {
                yield return new SceneOutcome(false, FormattableString.Invariant($"still {Vector3.Distance(bot.Position(), home):F0} m from its post; asleep: {bot.IsAsleep()}; doing: {bot.Mind.Lease?.Reason ?? bot.Decision()}"));
                yield break;
            }

            yield return null;
        }

        yield return new SceneOutcome(true, FormattableString.Invariant($"back within {leash:F0} m after {_now - start:F0} s"));
    }

    private IEnumerable<SceneOutcome?> GoToPlace(BotHandle bot)
    {
        if (QuietPlace() is not { } from || _stage.Find(from, 45, 80, _spot, seen: false, _spot, Stage.TripDistance) is not { } to)
        {
            yield return NoPlace("quiet place");
            yield break;
        }

        Put(bot, from);
        var place = new ErrandPlace(-1, "script place", BotHandle.ToCore(to)) { Kind = PlaceKind.PlayerTask };
        _raid.Errand!.SendNow(bot, place, _now);
        float start = _now;
        while (place.Visits == 0)
        {
            if (_now - start > 130 || place.Failures > 0)
            {
                yield return new SceneOutcome(false, FormattableString.Invariant($"{(place.Failures > 0 ? "found no way" : "too slow")}; {Vector3.Distance(bot.Position(), to):F0} m left; asleep: {bot.IsAsleep()}; doing: {bot.Mind.Lease?.Reason ?? bot.Decision()}"));
                yield break;
            }

            yield return null;
        }

        yield return new SceneOutcome(true, FormattableString.Invariant($"there after {_now - start:F0} s"));
    }

    /// <summary>The first bot keeps the player busy, the other one should come from the side.</summary>
    private IEnumerable<SceneOutcome?> GoRound(BotHandle bot)
    {
        BotHandle first = _cast[0];
        BotHandle? second = _cast.Find(other => other != first);
        FlankBehaviour flank = _raid.Overwatch!.Flank;
        if (second is null)
        {
            yield return new SceneOutcome(null, "only one bot came");
            yield break;
        }

        bot.Squad = Squad.Of(SquadStyle.Operators);
        float start = _now;
        if (bot == first)
        {
            foreach (SceneOutcome? step in Meet(bot))
            {
                yield return step;
            }

            while (second.IsAlive() && !flank.LastEnd.ContainsKey(second.Id) && _now - start < 120)
            {
                yield return null;
            }

            yield return new SceneOutcome(null, "kept you busy for the other one");
            yield break;
        }

        if (_stage.FindHidden(_spot) is not { } place)
        {
            yield return NoPlace("hidden place");
            yield break;
        }

        Put(bot, place);
        while (!first.SeesEnemy())
        {
            if (_now - start > 40 || !first.IsAlive())
            {
                yield return new SceneOutcome(null, "the first bot never saw you");
                yield break;
            }

            yield return null;
        }

        // It walked off while it waited.
        Put(bot, place);
        bot.Notice(You!);
        start = _now;
        while (!flank.LastEnd.ContainsKey(bot.Id))
        {
            if (_now - start > 60)
            {
                yield return new SceneOutcome(false, FormattableString.Invariant(
                    $"did not go; same group: {bot.IsWith(first)}; knows you: {bot.TargetId() == You!.Id}; sees you: {bot.SeesEnemy()}; first bot sees you: {first.SeesEnemy()}; {Vector3.Distance(bot.Position(), You.Position):F0} m away; doing: {bot.Mind.Lease?.Reason ?? bot.Decision()}"));
                yield break;
            }

            yield return null;
        }

        string end = flank.LastEnd[bot.Id];
        yield return new SceneOutcome(end is "in position" or "saw the target", FormattableString.Invariant($"{end}, {_now - start:F0} s after it could begin"));
    }

    /// <summary>The same work as at an airdrop, on an ordinary container.</summary>
    private IEnumerable<SceneOutcome?> SearchCrate(BotHandle bot)
    {
        if (QuietPlace() is not { } quiet)
        {
            yield return NoPlace("quiet place");
            yield break;
        }

        LootableContainer? crate = null;
        Vector3 place = default;
        foreach (LootableContainer other in PlaceFinder.All<LootableContainer>().Where(other => other.ItemOwner?.RootItem is not null).Where(other => Vector3.Distance(other.transform.position, _spot) >= FromPlayer)
            .OrderBy(other => Vector3.Distance(other.transform.position, quiet)).Take(40)
            .Select(other => (Crate: other, Items: BotHandle.CountItems(other.ItemOwner.RootItem))).Where(entry => entry.Items > 0).OrderByDescending(entry => entry.Items).Select(entry => entry.Crate))
        {
            if (NavMesh.SamplePosition(other.transform.position, out NavMeshHit ground, 2, NavMesh.AllAreas) && _crates.Add(other.Pointer))
            {
                crate = other;
                place = ground.position;
                break;
            }
        }

        if (crate is null)
        {
            yield return NoPlace("container");
            yield break;
        }

        int items = BotHandle.CountItems(crate.ItemOwner.RootItem);
        Errand errand = _raid.Errand!;
        var goal = new ErrandPlace(-2, "script container", BotHandle.ToCore(place)) { Kind = PlaceKind.PlayerTask };
        // The game can refuse to move a bot that has just appeared.
        for (float until = _now + 5; _now < until && Vector3.Distance(bot.Position(), place) > 5;)
        {
            Put(bot, place);
            for (float next = _now + 1; _now < next;)
            {
                yield return null;
            }
        }

        if (Vector3.Distance(bot.Position(), place) > 5)
        {
            yield return new SceneOutcome(null, "the bot could not be moved to the container");
            yield break;
        }

        errand.SendNow(bot, goal, _now);
        float start = _now;
        while (goal.Visits == 0)
        {
            if (bot.HasEnemy())
            {
                yield return new SceneOutcome(null, "it met an enemy on the way");
                yield break;
            }

            if (_now - start > 30)
            {
                yield return new SceneOutcome(null, $"it never took up the errand; asleep: {bot.IsAsleep()}; doing: {bot.Mind.Lease?.Reason ?? bot.Decision()}");
                yield break;
            }

            yield return null;
        }

        errand.BeginCrate(bot, crate, _now);
        while (!errand.LastCrate.ContainsKey(bot.Id))
        {
            yield return null;
        }

        string end = errand.LastCrate[bot.Id];
        yield return new SceneOutcome(end == "took something" ? true : end == "took nothing" ? null : false, FormattableString.Invariant($"{end}, {_now - start:F0} s; items inside before: {items}, after: {BotHandle.CountItems(crate.ItemOwner.RootItem)}"));
    }

    private IEnumerable<SceneOutcome?> LeaveRaid(BotHandle bot)
    {
        Errand errand = _raid.Errand!;
        var tried = new HashSet<int>();
        ErrandPlace? exit = null;
        Vector3? from = null;
        while (from is null)
        {
            exit = errand.Departures.Choose(bot, BotHandle.ToCore(_spot), tried, _now);
            if (exit is null)
            {
                yield return new SceneOutcome(null, $"no open exit with free ground around it; tried {tried.Count} of {errand.Departures.Count}");
                yield break;
            }

            tried.Add(exit.Id);

            // Exits lie at the edge of the map, where snipers and mines are near.
            Vector3 there = BotHandle.ToUnity(exit.Position);
            from = _stage.Find(there, 10, 45, there, seen: true, margin: ExitMargin) ?? _stage.Find(there, 10, 45, there, seen: false, margin: ExitMargin);
            yield return null;
        }

        Put(bot, from.Value);
        errand.SendNow(bot, exit!, _now);

        // Success is seen from outside, because the bot is gone then.
        while (exit!.Failures == 0)
        {
            yield return null;
        }

        yield return new SceneOutcome(false, $"found no way to {exit.Name}, or it closed");
    }

    private sealed record Wave(string Name, (WildSpawnType Type, int Count)[] Bots, float Limit, string? Missing, Func<BotHandle, IEnumerable<SceneOutcome?>> Scene)
    {
        /// <summary>Muster chooses side and place, as in a normal raid.</summary>
        public bool ByMuster { get; init; }

        /// <summary>The bots must not meet the player before the scene begins, or they fight instead.</summary>
        public bool Quiet { get; init; }
    }

    private sealed record Actor(BotHandle Bot, IEnumerator<SceneOutcome?> Scene);
}
