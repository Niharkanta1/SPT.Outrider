using BepInEx.Logging;
using Comfort.Common;
using EFT;
using EFT.Communications;
using Outrider.Core;
using UnityEngine;
using UnityEngine.AI;

namespace Outrider.Plugin;

/// <summary>
/// Lets four USEC and four BEAR of chosen skill and style fight each other, one fight after another, while the player watches unseen.
/// The bots wait without thinking until everybody stands in place. For testing only; solo or host.
/// </summary>
internal sealed class StagedFights(ScriptAccess raid, Unseen unseen, IDictionary<string, FightTeam> casting, string plan, ManualLogSource log)
{
    private const int PerSide = 4;
    private const float Near = 20;
    private const float Far = 38;
    private const float MemberNear = 2.5f;
    private const float MemberFar = 9;
    private const float DangerMargin = 10;
    private const int MostSpots = 60;

    /// <summary>The next fight starts elsewhere, away from the bodies.</summary>
    private const float FromEarlier = 15;
    private const float LongestClear = 40;
    private const float LongestSpawn = 90;
    private const float Countdown = 8;
    private const float LongestFight = 240;
    private const float AfterFight = 8;

    /// <summary>When nobody has an enemy for this long, both sides hear something from the other one.</summary>
    private const float Quiet = 15;
    private const float NoisePower = 40;
    private readonly Stage _stage = new(raid.Covers, raid.Dangers);
    private readonly List<StagedFight> _fights = [];
    private readonly List<BotWaves.Group> _groups = [];
    private readonly List<Fighter> _cast = [];
    private readonly HashSet<int> _sentAway = [];
    private readonly List<Vector3> _earlier = [];
    private readonly List<Vector3> _spots = [];
    private Step _step;
    private float _stepStart;
    private float _now;
    private float _quietSince;
    private float? _decided;
    private int _fight;
    private int _tried;
    private (Vector3[] Usec, Vector3[] Bear, Vector3? You)? _place;
    private FightResult? _result;

    private enum Step
    {
        Idle,
        Clearing,
        Looking,
        Spawning,
        Ready,
        Fighting,
    }

    public bool Running => _step != Step.Idle;

    public bool WasUsed { get; private set; }

    public List<FightResult> Results { get; } = [];

    public void Toggle(float now)
    {
        _now = now;
        if (Running)
        {
            Finish("stopped by key");
            return;
        }

        (IReadOnlyList<StagedFight> fights, IReadOnlyList<string> unknown) = FightPlan.Read(plan);
        if (unknown.Count > 0)
        {
            Say($"Not understood in the list of fights: {string.Join("; ", unknown)}");
        }

        _fights.Clear();
        _fights.AddRange(fights.Count > 0 ? fights : FightPlan.Read(FightPlan.Default).Fights);
        _fight = 0;
        WasUsed = true;
        raid.Practice.Forced = true;
        unseen.Forced = true;
        Say($"{_fights.Count} staged fights start. Bots ignore you and you take no damage until you leave this raid.");
        Go(Step.Clearing);
    }

    /// <summary>About ten times a second.</summary>
    public void Update(float now)
    {
        _now = now;
        if (!Running)
        {
            return;
        }

        bool busy = SendOneAway();
        float time = now - _stepStart;
        switch (_step)
        {
            case Step.Clearing when !busy || time >= LongestClear:
                if (_fight >= _fights.Count)
                {
                    Finish("done");
                    break;
                }

                StartLooking();
                break;
            case Step.Looking:
                Look();
                break;
            case Step.Spawning:
                Gather(time);
                break;
            case Step.Ready when time >= Countdown:
                Begin();
                break;
            case Step.Fighting:
                Watch(time);
                break;
        }
    }

    public void RaidEnded()
    {
        if (Running)
        {
            Finish("the raid ended");
        }
    }

    private void Go(Step step)
    {
        _step = step;
        _stepStart = _now;
    }

    private void StartLooking()
    {
        _tried = 0;
        _place = null;
        _spots.Clear();
        _spots.AddRange(raid.Waves.SpawnPoints.Select(point => new Vector3(point.X, point.Y, point.Z)).OrderBy(_ => UnityEngine.Random.value));
        Go(Step.Looking);
    }

    /// <summary>One spot per call, because looking for ways takes milliseconds.</summary>
    private void Look()
    {
        if (_tried < Math.Min(MostSpots, _spots.Count))
        {
            // The second half of the tries may use a place again.
            Vector3 spot = _spots[_tried++];
            bool used = _tried < MostSpots / 2 && _earlier.Exists(other => Vector3.Distance(other, spot) < FromEarlier);
            _place = used ? null : PlaceAt(spot);
            if (_place is null)
            {
                return;
            }
        }

        StagedFight fight = _fights[_fight];
        Results.Add(_result = new FightResult(fight) { Start = _now, End = _now });
        if (_place is not { } place)
        {
            _result.Problem = $"none of {_tried} places has room for two groups in sight of each other";
            NextFight();
            return;
        }

        _earlier.Add(place.Usec[0]);
        _earlier.Add(place.Bear[0]);
        _result.Distance = Vector3.Distance(place.Usec[0], place.Bear[0]);
        Say(FormattableString.Invariant($"Fight {_fight + 1} of {_fights.Count}: {fight.Usec} against {fight.Bear}, {_result.Distance:F0} m apart. The bots are on their way."));
        _groups.Clear();
        _groups.Add(raid.Waves.Order(WildSpawnType.pmcUSEC, PerSide, place.Usec[0], 0));
        _groups.Add(raid.Waves.Order(WildSpawnType.pmcBEAR, PerSide, place.Bear[0], 0));
        Go(Step.Spawning);
    }

    private (Vector3[], Vector3[], Vector3?)? PlaceAt(Vector3 spot)
    {
        _stage.Clear();
        if (!NavMesh.SamplePosition(spot, out NavMeshHit ground, 3, NavMesh.AllAreas) || raid.Dangers.IsNear(BotHandle.ToCore(ground.position), DangerMargin)
            || _stage.Find(ground.position, Near, Far, ground.position, true, ground.position, Near, DangerMargin) is not { } other
            || Side(ground.position) is not { } usec || Side(other) is not { } bear)
        {
            return null;
        }

        Vector3 middle = (ground.position + other) / 2;
        return (usec, bear, _stage.Find(middle, 8, 18, middle, true, margin: DangerMargin));
    }

    private Vector3[]? Side(Vector3 middle)
    {
        var places = new List<Vector3> { middle };
        while (places.Count < PerSide && _stage.Find(middle, MemberNear, MemberFar, middle, true, margin: DangerMargin) is { } place)
        {
            places.Add(place);
        }

        return places.Count == PerSide ? [.. places] : null;
    }

    private void Gather(float time)
    {
        StagedFight fight = _fights[_fight];
        for (int i = 0; i < _groups.Count; i++)
        {
            FightTeam team = i == 0 ? fight.Usec : fight.Bear;

            // Known before the bots appear, so that they get their skill and style from the start.
            foreach (string profile in _groups[i].Profiles)
            {
                casting[profile] = team;
            }
        }

        foreach (BotHandle bot in raid.Bots.Values)
        {
            int side = _groups.FindIndex(group => group.Profiles.Contains(bot.ProfileId));
            if (side < 0 || !bot.IsAlive() || _cast.Exists(fighter => fighter.Bot == bot))
            {
                continue;
            }

            Vector3[] places = side == 0 ? _place!.Value.Usec : _place!.Value.Bear;
            var fighter = new Fighter(bot, side == 0 ? fight.Usec : fight.Bear, places[_cast.Count(other => other.Team == (side == 0 ? fight.Usec : fight.Bear)) % places.Length]);
            _cast.Add(fighter);
            raid.Release(bot, "waits for a staged fight");
            bot.PutAt(fighter.Place);
            bot.PauseThinking(true);
            bot.Waits = true;
            bot.Staged = true;
        }

        bool failed = _groups.Exists(group => group.Error is not null);
        if (_cast.Count < 2 * PerSide && time < LongestSpawn && !failed)
        {
            return;
        }

        (_result!.UsecCame, _result.BearCame) = (Count(fight.Usec), Count(fight.Bear));
        if (_result.UsecCame == 0 || _result.BearCame == 0)
        {
            _result.Problem = _groups.Find(group => group.Error is not null)?.Error ?? "one side did not appear";
            NextFight();
            return;
        }

        if (_place!.Value.You is { } seat && Singleton<GameWorld>.Instance.MainPlayer is { } you && you != null)
        {
            you.Teleport(seat + (Vector3.up * 0.1f), true);
        }

        Say(FormattableString.Invariant($"Fight {_fight + 1} begins in {Countdown:F0} s: {fight.Usec} against {fight.Bear}. Step out of the line of fire."));
        Go(Step.Ready);
    }

    private void Begin()
    {
        foreach (Fighter fighter in _cast.Where(fighter => fighter.Bot.IsAlive()))
        {
            foreach (Fighter other in _cast.Where(other => other.Team != fighter.Team && other.Bot.IsAlive()))
            {
                fighter.Bot.MakeEnemy(other.Bot.PlayerId());
            }
        }

        foreach (Fighter fighter in _cast.Where(fighter => fighter.Bot.IsAlive()))
        {
            fighter.Bot.Waits = false;
            fighter.Bot.PauseThinking(false);
            fighter.Bot.LookTo(_cast.First(other => other.Team != fighter.Team).Place - fighter.Place);
        }

        _result!.Start = _quietSince = _now;
        _decided = null;
        Say($"Fight {_fight + 1}!");
        Go(Step.Fighting);
    }

    private void Watch(float time)
    {
        StagedFight fight = _fights[_fight];
        int before = _result!.UsecLeft + _result.BearLeft;
        (_result.UsecLeft, _result.BearLeft) = (Count(fight.Usec), Count(fight.Bear));
        if (_result.UsecLeft + _result.BearLeft < _cast.Count && _result.FirstDeath is null)
        {
            _result.FirstDeath = _now - _result.Start;
        }

        if (_result.UsecLeft + _result.BearLeft != before && before > 0)
        {
            raid.Note($"Staged fight {_fight + 1}: USEC {_result.UsecLeft}, BEAR {_result.BearLeft} left");
        }

        foreach (Fighter fighter in _cast)
        {
            // No trips and no looting while the fight lasts.
            fighter.Bot.CareUntil = _now + 2;
        }

        if (_result.UsecLeft == 0 || _result.BearLeft == 0)
        {
            _decided ??= _now;
            if (_now - _decided >= AfterFight)
            {
                NextFight();
            }

            return;
        }

        if (time >= LongestFight)
        {
            _result.Problem = FormattableString.Invariant($"stopped after {LongestFight:F0} s");
            NextFight();
            return;
        }

        if (_cast.Exists(fighter => fighter.Bot.IsAlive() && fighter.Bot.HasEnemy()))
        {
            _quietSince = _now;
        }
        else if (_now - _quietSince >= Quiet)
        {
            _quietSince = _now;
            TellBothSides();
        }
    }

    private void TellBothSides()
    {
        raid.Note($"Staged fight {_fight + 1}: nobody has an enemy, both sides hear each other");
        foreach (var side in _cast.Where(fighter => fighter.Bot.IsAlive()).GroupBy(fighter => fighter.Team))
        {
            Fighter one = side.First();
            if (_cast.Where(other => other.Team != one.Team && other.Bot.IsAlive()).MinBy(other => Vector3.Distance(other.Bot.Position(), one.Bot.Position())) is { } nearest)
            {
                Vector2 off = UnityEngine.Random.insideUnitCircle * 4;
                one.Bot.Suspect(nearest.Bot.Position() + new Vector3(off.x, 0, off.y), NoisePower);
            }
        }
    }

    private int Count(FightTeam team) => _cast.Count(fighter => fighter.Team == team && fighter.Bot.IsAlive());

    private void NextFight()
    {
        if (_result is { } result)
        {
            result.End = _decided ?? _now;
            Say(FormattableString.Invariant($"Fight {_fight + 1} is over: {result.Winner}. USEC {result.UsecLeft} of {result.UsecCame}, BEAR {result.BearLeft} of {result.BearCame} left, {result.End - result.Start:F0} s.")
                + (result.Problem is { } problem ? $" ({problem})" : ""));
        }

        FreeCast();
        _result = null;
        _decided = null;
        _fight++;
        Go(Step.Clearing);
    }

    private void FreeCast()
    {
        foreach (Fighter fighter in _cast.Where(fighter => fighter.Bot.Waits))
        {
            fighter.Bot.Waits = false;
            if (fighter.Bot.IsAlive())
            {
                fighter.Bot.PauseThinking(false);
            }
        }

        _cast.Clear();
        _groups.Clear();
    }

    private void Finish(string why)
    {
        if (_result is { } result)
        {
            result.End = _now;
            result.Problem ??= why;
            _result = null;
        }

        FreeCast();
        Go(Step.Idle);
        Say($"Staged fights over ({why}). You can leave the raid.");
    }

    /// <summary>Everybody else would disturb the fight. One bot per call, because removing one takes milliseconds. Bosses are switched off instead, because the game tracks them in its own way.</summary>
    /// <returns>True when somebody was still there.</returns>
    private bool SendOneAway()
    {
        foreach (BotHandle bot in raid.Bots.Values.ToArray())
        {
            if (!bot.IsAlive() || bot.Asleep || _cast.Exists(fighter => fighter.Bot == bot) || _groups.Exists(group => group.Profiles.Contains(bot.ProfileId)) || !_sentAway.Add(bot.Id))
            {
                continue;
            }

            try
            {
                raid.Release(bot, "sent away for a staged fight");
                if (bot.Protected && bot.BotType != nameof(WildSpawnType.marksman))
                {
                    bot.FallAsleep();
                }
                else
                {
                    bot.Leave(raid.Bots.Values);
                }
            }
            catch (Exception error)
            {
                raid.Note($"Staged fights: bot {bot.Id} could not leave: {error.Message}");
            }

            return true;
        }

        return false;
    }

    private void Say(string text)
    {
        log.LogMessage($"[Fights] {text}");
        raid.Note($"Staged fights: {text}");
        try
        {
            NotificationManager.DisplayMessageNotification("Outrider: " + text, ENotificationDurationType.Long, ENotificationIconType.Default, null, true);
        }
        catch (Exception error)
        {
            log.LogWarning($"[Fights] The game shows no message: {error.Message}");
        }
    }

    private sealed record Fighter(BotHandle Bot, FightTeam Team, Vector3 Place);
}
