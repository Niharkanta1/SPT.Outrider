using System.Diagnostics;
using System.Globalization;
using System.Text;
using BepInEx.Logging;
using Outrider.Core;
using Outrider.Core.Recording;

namespace Outrider.Plugin;

internal sealed record SummaryData(
    string Name, string Map, RaidRole Role, ModuleSet Modules, float Duration, int BotsLeft, int Errors, bool Halted,
    RaidStats Stats, FrameMeter Meter, PathMonitor? Paths, int MaxBacklog, long Dropped,
    IReadOnlyDictionary<string, long> Hits, TakeoverTest? Test, Overwatch? Overwatch, Navigator Navigator, DoorMap? Doors, DoorWatch? DoorWatch, FightWatch? Fights, HealRescue? Rescue,
    FallGuard? Falls, Errand? Errand, bool Practice, Magpie? Magpie, LootWatch? Loot, ScriptedTest? Script, Muster? Muster,
    IReadOnlyList<string> TurnedOff, bool Truncated, Sleepers? Sleepers, (long Frames, double MsPerFrame) Senses, WoundWatch? Wounds, StepWatch? Steps, ShotAlarm? Alarm, StagedFights? Staged, int? Unseen, FriendlyFire? Friends, HeadAim? Heads, FightHelp? Help, VehicleCalm? Vehicle);

/// <summary>Writes a short Markdown summary per raid and adds one line to the benchmark table.</summary>
internal static class RaidSummary
{
    private const string BenchmarkHeader =
        "raid,version,map,role,modules,seconds,frames,bots_avg,bots_max,frame_ms_avg,frame_ms_p95,outrider_ms_avg,outrider_ms_p95,outrider_ms_max,brains_ms_avg,brains_ms_p95,bytes_per_frame,process_mb";

    public static void Write(SummaryData raid, ManualLogSource log, bool final = true)
    {
        try
        {
            string file = Path.Combine(OutputFolder.Reports, raid.Name + ".md");
            File.WriteAllText(file, Build(raid));
            if (final)
            {
                AppendBenchmark(raid);
            }

            log.LogInfo($"[Report] {file}");
        }
        catch (Exception error)
        {
            log.LogError($"[Report] Could not write the summary: {error.Message}");
        }
    }

    private static void WriteStaged(StagedFights staged, Action<FormattableString> line)
    {
        line($"");
        line($"## Staged fights");
        line($"");
        line($"- Bots were spawned face to face and removed. Do not compare the other numbers of this raid with normal raids.");
        line($"");
        line($"| Fight | Began at, s | USEC | BEAR | Distance, m | Winner | USEC left | BEAR left | First death after, s | Took, s | Remark |");
        line($"|---:|---:|---|---|---:|---|---:|---:|---:|---:|---|");
        foreach (FightResult result in staged.Results)
        {
            string first = result.FirstDeath is { } seconds ? seconds.ToString("F0", CultureInfo.InvariantCulture) : "-";
            line($"| {result.Fight.Usec.Fight} | {result.Start:F0} | {result.Fight.Usec.Level}, {result.Fight.Usec.Style} | {result.Fight.Bear.Level}, {result.Fight.Bear.Style} | {result.Distance:F0} | {result.Winner} | {result.UsecLeft} of {result.UsecCame} | {result.BearLeft} of {result.BearCame} | {first} | {result.End - result.Start:F0} | {result.Problem ?? "-"} |");
        }
    }

    private static void WriteScript(ScriptedTest script, Action<FormattableString> line)
    {
        line($"");
        line($"## Scripted test");
        line($"");
        line($"- This raid was scripted: bots were spawned, moved, hurt and removed. Do not compare its other numbers with normal raids.");
        line($"- Place: {script.Place}");
        line($"");
        line($"| Wave | Result | Good | Bots ordered | Came | Spawn took, s | Longest frame, ms | Took, s |");
        line($"|---|---|---:|---:|---:|---:|---:|---:|");
        foreach (WaveReport wave in script.Reports)
        {
            line($"| {wave.Name} | {wave.Verdict} | {wave.Good} of {wave.Tested} | {wave.Ordered} | {wave.Arrived} | {wave.SpawnSeconds:F0} | {wave.LongestFrameMs:F0} | {wave.End - wave.Start:F0} |");
        }

        line($"");
        foreach (WaveReport wave in script.Reports)
        {
            foreach ((int bot, SceneOutcome outcome) in wave.Outcomes)
            {
                line($"- {wave.Name}, {(bot == 0 ? "wave" : $"bot {bot}")}: {(outcome.Good is { } good ? good ? "good" : "**bad**" : "not tested")}; {outcome.Detail}");
            }
        }
    }

    private static void WriteMuster(Muster muster, Action<FormattableString> line)
    {
        (int seen, int pmc, int scav) = muster.Pairs;
        line($"");
        line($"## Bot placement");
        line($"");
        line($"- Wanted alive: at least {muster.Map.LeastPmcs} PMCs (refills keep {muster.Map.KeptPmcs}) and {muster.Map.LeastScavs} scavs; at most {muster.Map.MostBots} bots of all kinds, bosses included; at least {muster.Map.Distance:F0} m from players");
        line($"- Most bots at once after the first minute: {muster.Peak}; distant scavs that left to keep the limit: {muster.SentAway}");
        line($"- PMC groups at the start: {muster.Spread.Groups}; not where players start, or too close to somebody: {muster.Spread.Misplaced}; moved: {muster.Spread.Moved}; closest two groups after that: {muster.ClosestPmcs:F0} m");
        line($"- Scavs of the start: first ordered at {muster.Opened.First:F0} s, all there or on their way at {muster.Opened.Full:F0} s");
        line($"- Groups of scavs placed: {muster.ScavPlaces.All}; near a hot place: {muster.ScavPlaces.Hot}; at the edge of the map: {muster.ScavPlaces.Edge}");
        line($"- Later groups of PMCs: {muster.LaterPmcs.All}; came in where players start: {muster.LaterPmcs.AtStart}");
        line($"- Later groups of player scavs: {muster.Latecomers.All}; came in where player scavs do: {muster.Latecomers.AtScavStart}");
        var kept = muster.Kept;
        if (kept.Scavs.Count > 0)
        {
            line($"- PMCs alive after 5 minutes: {kept.Pmcs.Average:F1} on average, fewest {kept.FewestPmcs}; enough for {100.0 * kept.EnoughPmcs / kept.Pmcs.Count:F0} % of the time");
            line($"- Scavs alive after 5 minutes: {kept.Scavs.Average:F1} on average, fewest {kept.Fewest}; enough for {100.0 * kept.Enough / kept.Scavs.Count:F0} % of the time");
        }

        line($"- Pairs of a PMC and a scav: {seen}; PMC hostile {(seen == 0 ? 0 : 100.0 * pmc / seen):F0} %, scav hostile {(seen == 0 ? 0 : 100.0 * scav / seen):F0} %");
        foreach ((string attitude, int count) in muster.Attitudes.OrderByDescending(entry => entry.Value))
        {
            line($"  - {attitude}: {count}");
        }

        if (muster.Hostility.Squads is { } squads)
        {
            (int pairs, int hostile) = muster.SameSide;
            line($"- PMC squads of the same side: {squads.Pairs.Enemies} of {squads.Pairs.Decided} pairs are enemies; seen by the game as enemies {(pairs == 0 ? 0 : 100.0 * hostile / pairs):F0} % of {pairs} checks");
        }

        if (muster.Hostility.Dice is { } dice)
        {
            line($"- Pairs of groups decided by the dice: PMCs attack {dice.Pmcs.Enemies} of {dice.Pmcs.Decided}, scavs attack {dice.Scavs.Enemies} of {dice.Scavs.Decided}{(muster.Hostility.Problem is { } problem ? "; stopped: " + problem : "")}");
        }

        line($"- Paused because the game was slow: {muster.SlowSeconds:F0} s");
        if (muster.Groups.Count == 0)
        {
            return;
        }

        line($"");
        line($"| At, s | Type | Ordered | Came | Why | Area | Took, s | Tries without a place | Problem |");
        line($"|---:|---|---:|---:|---|---|---:|---:|---|");
        foreach (BotWaves.Group group in muster.Groups)
        {
            line($"| {group.Time:F0} | {group.Type} | {group.Count} | {group.Arrived} | {group.Reason} | {group.Zone} | {group.Seconds:F0} | {group.Tries} | {group.Error} |");
        }
    }

    private static string Range(IEnumerable<float> values)
    {
        float[] all = values.Order().ToArray();
        return FormattableString.Invariant($"{all[0]:0.##} to {all[^1]:0.##}, median {all[all.Length / 2]:0.##}");
    }

    /// <summary>One line per feature, so that a normal raid shows what worked, what did not, and what never came up.</summary>
    private static void WriteChecks(SummaryData raid, Action<FormattableString> line)
    {
        line($"");
        line($"## Feature checks");
        line($"");
        line($"- Practice mode (you take no damage, endless stamina): {(raid.Practice ? "ON for at least a part of this raid" : "off")}");
        line($"- View of senses: {(raid.Senses.Frames > 0 ? $"ON for {raid.Senses.Frames} frames, {raid.Senses.MsPerFrame:F2} ms each; frame times of this raid do not count" : "off")}");
        line($"");
        line($"| Feature | Came up | Good | Notes |");
        line($"|---|---:|---:|---|");
        if (raid.Overwatch is { } fights)
        {
            var searches = fights.Search.Searches;
            Row("Search", searches.Count, searches.Count(search => search.Ended == "saw the target"), "good: saw the target");
            var cover = fights.Shelter.Runs.Where(run => run.Kind == ShelterKind.Cover).ToArray();
            Row("Run to cover", cover.Length, cover.Count(run => run.Ended == "reached cover"), "good: reached cover");
            Row("Avoid cover where another bot just died", fights.Shelter.Redirected, fights.Shelter.Redirected, "bots that were on their way there");
            Row("Leave cover that hides nothing", fights.Shelter.LeftOpenCover, fights.Shelter.LeftOpenCover, "under fire, with nothing solid in the way; glass does not count as cover");
            var retreats = fights.Shelter.Runs.Where(run => run.Kind == ShelterKind.Retreat).ToArray();
            Row("Retreat", retreats.Length, retreats.Count(run => run.Helped > 0 || run.Reloaded), $"good: healed or reloaded; died within a second of setting off: {retreats.Count(run => run.Ended == "died" && run.Seconds < 1)}; found and went on to another place: {retreats.Sum(run => run.Moves)} times, {retreats.Count(run => run.Moves > 0 && run.Helped > 0)} of them healed then; places against several enemies that hid from all: {fights.Shelter.Crowded.Hidden} of {fights.Shelter.Crowded.All}; in the open after the arrival: {fights.Shelter.OpenArrivals} times, after getting lower still {fights.Shelter.StillOpen}; fought on because there was nothing to treat or reload: {fights.Shelter.NothingToDo}; stayed hidden until surgery was possible: {retreats.Count(run => run.Waited)}");
            Row("Safe way to a hiding place", fights.Shelter.Runs.Count, fights.Shelter.Runs.Count(run => run.InView <= 3), FormattableString.Invariant($"good: at most 3 m in the enemy's view; {fights.Shelter.Runs.Select(run => run.InView).DefaultIfEmpty().Average():F1} m on average; took a safer way instead of a nearer place {fights.Shelter.SaferWays}; every way too dangerous {fights.Shelter.DeadlyWays}; only broke the line of sight {fights.Shelter.BrokeAway}"));
            Row("Reload out of sight", fights.Shelter.ToReload + fights.Shelter.ReloadedInLull, fights.Shelter.Runs.Count(run => run.Reloaded) + fights.Shelter.ReloadedInLull, $"left the open because of an almost empty magazine {fights.Shelter.ToReload}; where they stood, with nobody in sight {fights.Shelter.ReloadedInLull}");
            SuppressBehaviour suppress = fights.Suppress;
            Row("Suppressing fire", suppress.Started, suppress.Fired, $"good: the weapon fired; bursts {suppress.Bursts}; ended: {List(suppress.Ends)}");
            Row("Shoot at once", fights.Snap.Started, fights.Snap.Fired, $"good: fired; instead of {List(fights.Snap.Before)}; ended: {List(fights.Snap.Ends)}");
            AngleBehaviour angle = fights.Angle;
            int seen = angle.Ends.GetValueOrDefault("saw the target");
            Row("Work a corner", angle.Started, seen, $"good: saw the target with the gun up; held the angle first {angle.Held}; leaned round the corner while walking {angle.Leaned} times; left to the game, no way and nothing to aim at {angle.NoWay}; bursts before it saw anybody {angle.Bursts}; ended: {List(angle.Ends)}");
            Row("Shoot on first sight", fights.Shots.Begun, (int)fights.Shots.Took.Count, $"good: fired; bots that pushed, went round the side or worked a corner; {fights.Shots.Took.Average:F2} s from the first clear sight to the trigger, at most {fights.Shots.Took.Max:F2} s");
            GrenadeBehaviour grenade = fights.Grenade;
            Row("Grenades", grenade.Started.Values.Sum(), grenade.Thrown, $"good: thrown; on the enemy {grenade.Started.GetValueOrDefault(GrenadeUse.Flush)}, to get away {grenade.Started.GetValueOrDefault(GrenadeUse.Escape)}; no way to throw {grenade.NoWay}; a friend too close {grenade.Friends}; ended: {List(grenade.Ends)}");
            PushBehaviour push = fights.Push;
            Row("Push a weak enemy", push.Started, push.Good, $"good: saw the target or got close; used: {List(push.Chances)}; left alone {push.Declined}; ended: {List(push.Ends)}");
            Row("Player scavs with the skills of PMCs", fights.Characters.PlayerScavs, fights.Characters.PlayerScavs, "");
            Row("Cover a friend who heals", fights.Cover.Started, fights.Cover.Good, $"good: the friend finished, or the guard saw the enemy; no place with a view {fights.Cover.NoPlace}; ended: {List(fights.Cover.Ends)}");
            FlankBehaviour flank = fights.Flank;
            Row("Go round the side", flank.Started, flank.Good, $"good: got there or saw the target; ended: {List(flank.Ends)}");
            StandoffBehaviour standoff = fights.Standoff;
            Row("Leave a useless place", standoff.Started, standoff.Good, $"good: got to the new place or saw the target from there; duels without effect lasted {standoff.Lasted.Average:F0} s before; no other place {standoff.NoPlace}; ended: {List(standoff.Ends)}");
            Row("Groups with a character", fights.Squads.Styles.Values.Sum(style => style.Groups), fights.Squads.Styles.Values.Sum(style => style.Groups), $"{string.Join(", ", fights.Squads.Styles.Select(pair => $"{pair.Key} {pair.Value.Groups} ({pair.Value.Members} bots)"))}; lost half their people: {fights.Squads.Broken}");
            Row("Watch for a remembered enemy", fights.Watch.Started, fights.Watch.Started - fights.Watch.Ends.GetValueOrDefault("died"), List(fights.Watch.Ends));
            PeekBehaviour peek = fights.Peek;
            Row("Peek", peek.Started.Values.Sum(), peek.Saw, $"good: saw the target; drew fire {peek.DrewFire}; left out because it would show nothing {peek.Useless}; {string.Join(", ", peek.Started.Select(pair => $"{pair.Key} {pair.Value}"))}");
            var calm = raid.Stats.CalmPmc;
            Row("Calm PMCs are healthy, s", (int)calm.All, (int)calm.Healthy, $"good: at least 95 % health; below 75 %: {calm.Hurt} s");
            Row("Healing that the game does not begin", fights.Tend.Stalls.Seen, fights.Tend.Stalls.Treated, "good: Outrider treated it; else the bot was sent on" + string.Concat(fights.Tend.StallCauses.Select(cause => " / " + cause)));
            Row("Calm bot treats its wounds", fights.Tend.Started, fights.Tend.Helped, string.Join(", ", fights.Tend.Ends.Select(pair => $"{pair.Key} {pair.Value}")) + (fights.Tend.Refusals.Count == 0 ? "" : $"; refused, state of surgery: {string.Join(" / ", fights.Tend.Refusals)}"));
        }

        if (raid.Alarm is { } alarm)
        {
            Row("Calm bots notice that they are shot at", alarm.Noticed, alarm.Noticed, $"{alarm.Bots} bots; friends warned {alarm.Warned} times");
        }

        if (raid.Steps is { } steps)
        {
            Row("Calm bots hear your steps", steps.Heard, steps.Heard, FormattableString.Invariant($"{steps.Bots} bots; {steps.Distances.Average:F0} m away on average"));
            var chases = raid.Overwatch?.Search.Searches.Where(search => search.Heard).ToList() ?? [];
            Row("Go after your steps", chases.Count, chases.Count(search => search.Ended == "saw the target"), $"good: saw the target; bots that had lost their enemy heard steps {steps.HeardInFight} times");
        }

        if (raid.Wounds is { } wounds)
        {
            Row("Fight on with a light wound", wounds.Postponed + wounds.Stopped, wounds.Postponed + wounds.Stopped, $"not begun {wounds.Postponed}, stopped {wounds.Stopped}; what became of treatments in a fight is in the recording");
        }

        if (raid.Heads is { } heads)
        {
            Row("Aim for the head", heads.Choices.All, heads.Choices.Head, $"choices of bosses and skilled PMCs; aim on the head in {heads.Aims.Head} of {heads.Aims.All} looks after such a choice; bullets that hit the head: {string.Join(", ", heads.Hits.Select(pair => $"{pair.Key} {pair.Value.Head} of {pair.Value.All}"))}");
        }

        if (raid.Friends is { } friends)
        {
            Row("Bots do not hurt their friends", friends.Spared, friends.Spared, "hits without damage; every pellet and fragment counts");
        }

        if (raid.Rescue is { } rescue)
        {
            Row("Stuck treatment ended", rescue.Rescued, rescue.Rescued, $"each one is a bot that could not fight or heal; surgeries among them: {rescue.Hung}");
            Row("Old timer kept from ending a treatment", rescue.Shielded.Surgeries + rescue.Shielded.FirstAids, rescue.Shielded.Surgeries + rescue.Shielded.FirstAids, $"surgeries {rescue.Shielded.Surgeries}, first aid {rescue.Shielded.FirstAids}; the game stops first aid 30 s after an earlier one began, whatever the bot does by then");
            Row("Surgery waits for free hands", rescue.Waited, rescue.Waited, "begun right after first aid, it would be wasted");
            Row("Surgery waits for the end of a fight", rescue.WaitedForFight, rescue.WaitedForFight, $"a fight or shots close by within the last 35 s, or an enemy within 25 m; surgeries broken off because a fight came: {rescue.Broken}");
        }

        if (raid.Help is { } help)
        {
            Row("Turn to an enemy close by", help.Turns.All, help.Turns.Good, "good: looked there within a second; bots that the game let look away from an enemy they knew of");
            Row("Enemy kept that the game would have forgotten", help.Kept, help.Kept, $"rough new places of lost enemies {help.Felt}; hurt bots that changed position to heal meanwhile {raid.Overwatch?.Shelter.Mends ?? 0}");
            Row("Injector in a fight", help.Injectors, help.Injectors, $"not begun by the game {help.Refused}; painkillers {help.Painkillers}");
            Row("Treatment without effect made good", help.Credits.Values.Sum(), help.Credits.Values.Sum(), $"{List(help.Credits)}; of {help.Whole} whole treatments");
        }

        if (raid.Errand is { } errand)
        {
            Row("PMCs reach a busy place", (int)errand.BusyAfter.Count, (int)errand.BusyAfter.Count, $"groups; {errand.BusyAfter.Average:F0} s after they came on average, {errand.BusyAfter.Max:F0} s at most; hot zones, richest loot, homes of bosses");
            Row("Members go after their leader", errand.CatchUps, errand.CatchUps, $"calm members are {errand.Gaps.Average:F0} m from their leader on average; stayed with it, because the game had led them away again: {errand.Stays}");
            (int looks, int running) = raid.Navigator.Travels;
            Row("PMCs run on their way", looks, running, FormattableString.Invariant($"looks at calm PMCs on Outrider's ways, 10 a second; running {100f * running / Math.Max(1, looks):F0} %; stamina {raid.Navigator.Stamina.Average * 100:F0} % on average"));
            Row("Leaders wait for members", errand.Waits, errand.WaitsWorked, $"good: everybody was close again; {errand.WaitSeconds:F0} s in all");
            Row("Trips", errand.Trips, errand.Reached, $"good: got there; no way {errand.Unreachable}; asleep {errand.Asleep}; went on early, nothing left to loot {errand.CutShort}; went on after an interruption {errand.GoesOn}; stopped on the way: {List(errand.Stops)}");
            Row("Bots do not hide from the armoured car", raid.Vehicle?.Calmed ?? 0, raid.Vehicle?.Calmed ?? 0, $"bots that would have waited until it was gone; times one hid because it came straight at it {raid.Vehicle?.Hid ?? 0}");
            var tasks = errand.Places.Where(place => place.Kind == PlaceKind.PlayerTask).ToArray();
            foreach ((string purpose, (int begun, int reached)) in errand.Purposes.OrderBy(pair => pair.Key))
            {
                Row($"- {purpose}", begun, reached, "");
            }

            Row("PMCs and player scavs go home", errand.Departures.Began, errand.Departures.Left.Count, $"good: left the raid, with companions; came late {errand.LateOnes}; left a lost enemy behind {errand.BrokeOff} times; usable exits {errand.Departures.Count}; opened with a switch: {string.Join(", ", errand.Departures.SwitchedOn)}; switches: {string.Join(", ", errand.Departures.SwitchPlaces)}; not usable: {string.Join(", ", errand.Departures.Refused)}; failed {errand.Departures.Failed}; {string.Join(", ", errand.Departures.Left.Values.GroupBy(exit => exit).Select(group => $"{group.Key} {group.Count()}"))}");
            Row("Airdrops", errand.Airdrops, errand.CrateEnds.GetValueOrDefault("took something"), $"good: bots that took something; groups sent {errand.SentToAirdrops}; {List(errand.CrateEnds)}");
            Row("Hot zones", errand.HotSpotsUsed, errand.ZoneGuests.Count, $"good: a PMC was there, also in a fight; trips that got there {errand.Places.Where(place => place.Kind == PlaceKind.Favourite).Sum(place => place.Visits)}; PMCs: {string.Join(", ", errand.ZoneGuests.Select(zone => $"{zone.Key} {zone.Value.Count}"))}");
            Row("Your task places", tasks.Length, tasks.Count(place => place.Visits > 0), $"good: somebody got there; bots sent {errand.VisitsSent}");
            Row("Noises let go", errand.Noises.Old + errand.Noises.Distant, errand.Noises.Old, $"good: the bot had listened long enough; the other {errand.Noises.Distant} were too far away to stop it");
            Row("Scavs went to guard", errand.ReturnsToPost, errand.ReturnsToPost, FormattableString.Invariant($"farthest calm scav {errand.FarthestCalmScav:F0} m from its post"));
        }

        if (raid.Magpie is { } magpie)
        {
            Row("Bodies of others seen", magpie.Others.Seen, magpie.Others.Wanted, "good: the bot decided to search it");
            Row("Time added at containers and items, s", (int)magpie.Pace.Points.Count, (int)magpie.Pace.Points.Count, FormattableString.Invariant($"{magpie.Pace.Points.Average:F1} on average; the game itself adds 3 to 10"));
            Row("Time at bodies, s", (int)magpie.Pace.Bodies.Count, (int)magpie.Pace.Bodies.Count, FormattableString.Invariant($"{magpie.Pace.Bodies.Average:F1} on average, before anything is taken"));
            Row("Freed from a body", magpie.Freed, magpie.Freed, "the game's own search did not end");
            Row("Left a body because of shots", magpie.Dropped, magpie.Dropped, "");
            Row("PMCs loot PMCs they killed", magpie.Prizes.Kills, magpie.Prizes.Searched, $"good: searched to the end; trips {magpie.Prizes.Visits}");
            Row("Loot its own kill or a body it saw", magpie.Started, magpie.Finished, $"good: searched to the end; kills by bots {magpie.Kills}; {string.Join(", ", magpie.Ends.Select(pair => $"{pair.Key} {pair.Value}"))}");
        }

        if (raid.Sleepers is { } sleepers)
        {
            Row("Distant scavs switched off", sleepers.Times, sleepers.Times, FormattableString.Invariant($"most at once {sleepers.Most}; {sleepers.Seconds / Math.Max(1, raid.Duration):F1} on average; woken by a player's aim {sleepers.AimedAt}; slowest switch off {sleepers.Slowest.Off:F1} ms, on {sleepers.Slowest.On:F1} ms"));
        }

        if (raid.Falls is { } falls)
        {
            Row("Bot fell out of the map", falls.Rescued, falls.Rescued, $"put back; appeared off the ground: {falls.SpawnedOffGround}");
        }

        if (raid.Stats.Marks.Count > 0)
        {
            line($"");
            line($"### Moments you marked");
            line($"");
            foreach ((float time, string text) in raid.Stats.Marks)
            {
                line($"- {time:F0} s: {text}");
            }
        }

        static string List(Dictionary<string, int> counts) => string.Join(", ", counts.OrderByDescending(pair => pair.Value).Select(pair => $"{pair.Key} {pair.Value}"));

        void Row(string feature, int seen, int good, string note) => line($"| {feature} | {(seen == 0 ? "never" : seen.ToString(CultureInfo.InvariantCulture))} | {(seen == 0 ? "-" : good.ToString(CultureInfo.InvariantCulture))} | {note} |");
    }

    private static void AppendBenchmark(SummaryData raid)
    {
        if (raid.Meter.Frame.Count == 0)
        {
            return;
        }

        string file = Path.Combine(OutputFolder.Reports, "benchmark.csv");
        if (!File.Exists(file))
        {
            File.WriteAllText(file, BenchmarkHeader + "\n");
        }

        FrameMeter m = raid.Meter;
        File.AppendAllText(file, string.Create(CultureInfo.InvariantCulture,
            $"{raid.Name},{ModInfo.Version},{raid.Map},{raid.Role},{raid.Modules}{(raid.Script is { WasUsed: true } ? "+Script" : "")},{raid.Duration:F0},{m.Frame.Count},{m.Bots.Average:F1},{raid.Stats.MaxBots},{m.Frame.Average:F3},{m.Frame.Percentile(0.95):F3},{m.Outrider.Average:F4},{m.Outrider.Percentile(0.95):F4},{m.Outrider.Max:F3},{m.Brains.Average:F4},{m.Brains.Percentile(0.95):F4},{m.AllocatedBytes.Average:F0},{ProcessMegabytes():F0}\n"));
    }

    private static double ProcessMegabytes() => Process.GetCurrentProcess().WorkingSet64 / 1048576.0;

    private static string Build(SummaryData raid)
    {
        var text = new StringBuilder();
        void Line(FormattableString line) => text.AppendLine(line.ToString(CultureInfo.InvariantCulture));
        RaidStats s = raid.Stats;
        FrameMeter m = raid.Meter;

        Line($"# Outrider {ModInfo.Version}: {raid.Map}");
        Line($"");
        Line($"- Role: {raid.Role}; modules: {raid.Modules}; length: {raid.Duration:F0} s");
        Line($"- Bots spawned: {s.Spawned}; most at once: {s.MaxBots}; still registered at the end: {raid.BotsLeft}");
        Line($"- Active bots Outrider did not track: {s.MaxUntracked}");
        Line($"- Outrider errors: {raid.Errors}; stopped by an error: {raid.Halted}; native errors seen: {s.NativeErrors}");
        Line($"- Bots freed from a target that was no longer in the raid: {s.LostTargets}");
        if (raid.TurnedOff.Count > 0)
        {
            Line($"- **Turned off by errors, so not tested: {string.Join(", ", raid.TurnedOff)}**");
        }

        Line($"- Native brain updates: {s.BrainUpdates}; held back by Outrider: {s.BrainUpdatesHeld}");
        Line($"- Evaluations: {s.Evaluations}; largest backlog: {raid.MaxBacklog}; brains rebuilt by the game: {s.BrainRebuilds}");
        Line($"- Recording records dropped: {raid.Dropped}; recording failed: {s.RecordingFailed}{(raid.Truncated ? "; **size limit reached, the end of the raid is missing**" : "")}");
        Line($"- Process memory: {ProcessMegabytes():F0} MB");
        Line($"");
        Line($"## Cost per frame, without the first minute");
        Line($"");
        Line($"| Measurement | Average | p95 | Max | Frames |");
        Line($"|---|---:|---:|---:|---:|");
        Row("Whole frame, ms", m.Frame);
        Row("Outrider, ms", m.Outrider);
        Row("All native bot brains, ms", m.Brains);
        Row("Allocated by Outrider, bytes", m.AllocatedBytes);
        Row("Bots", m.Bots);
        if (raid.Paths is { } paths)
        {
            Line($"");
            Line($"## Native pathfinding");
            Line($"");
            Line($"- Searches done: {paths.Requests}; failed: {paths.Failures}; time spent: {paths.SearchMs:F0} ms");
            Line($"- Doors known to the game's navigation: {raid.Doors?.Doors.Count}");
            BurstStats bursts = raid.Paths.Bursts;
            Line($"- Times a bot had a failed search in a frame: {bursts.Total}; a later search in that frame succeeded: {bursts.Recovered} (lost up to {bursts.MostLostBeforeSuccess:F1} ms first); cut short by Trailhead: {bursts.CutShort}");
            Line($"- Long failed paths searched on from where they stopped: {raid.Paths.Followed.Values.Sum()}; goal reached: {raid.Paths.Followed.GetValueOrDefault(true)}");
            Line($"- Frames over 50 ms after the first 20 s: {s.Stalls}, of these because of Outrider: {s.OwnStalls}. The web page shows their causes.");
        }

        if (raid.Modules.Has(ModuleId.Trailhead))
        {
            Line($"");
            Line($"## Trailhead");
            Line($"");
            Line($"- Searches skipped: {s.SkippedTotal}");
            foreach ((PathAnswer answer, long count) in s.Skipped)
            {
                Line($"- Skipped, {answer}: {count}");
            }

            Line($"- Most corners in a failed native answer: {s.FailureCorners} (-1 means no array)");
        }

        if (s.AboutHumans.Samples + s.AboutBots.Samples > 0)
        {
            Line($"");
            Line($"## What bots know about their target");
            Line($"");
            Line($"| Target | Samples | Bot sees it | Only its group sees it | Nobody sees it | Never seen by the bot itself | Target moved unseen | Exact place known anyway | Average error then, m |");
            Line($"|---|---:|---:|---:|---:|---:|---:|---:|---:|");
            Knowledge("Player", s.AboutHumans);
            Knowledge("Bot", s.AboutBots);
        }

        if (raid.Overwatch is { Search.Searches.Count: > 0 } overwatch)
        {
            Line($"");
            Line($"## Searches for a lost target");
            Line($"");
            foreach (var group in overwatch.Search.Searches.GroupBy(search => search.Ended).OrderByDescending(group => group.Count()))
            {
                Line($"- Ended, {group.Key}: {group.Count()}");
            }

            Line($"");
            Line($"| At, s | Bot | Type | Target | Lost for, s | Distance, m | Came within, m | Places checked | Restarts | Took, s | Ended |");
            Line($"|---:|---:|---|---|---:|---:|---:|---:|---:|---:|---|");
            foreach (SearchBehaviour.Search search in overwatch.Search.Searches)
            {
                Line($"| {search.Time:F0} | {search.Bot} | {search.BotType} | {(search.Human ? "Player" : "Bot")} | {search.LostFor:F0} | {search.Distance:F0} | {search.Nearest:F0} | {search.Checked} | {search.Restarts} | {search.Seconds:F0} | {search.Ended} |");
            }
        }

        if (raid.Errand is { Departures.Events.Count: > 0 } home)
        {
            Line($"");
            Line($"## Ways home");
            Line($"");
            Line($"| At, s | Bot | Exit | What |");
            Line($"|---:|---:|---|---|");
            foreach ((float at, int bot, string exit, string what) in home.Departures.Events)
            {
                Line($"| {at:F0} | {bot} | {exit} | {what} |");
            }
        }

        if (raid.Overwatch is { } fights && fights.Shelter.Runs.Count + fights.Shelter.NoPlace + fights.Shelter.CannotRun > 0)
        {
            Line($"");
            Line($"## Runs to cover and retreats");
            Line($"");
            foreach (var group in fights.Shelter.Runs.GroupBy(run => (run.Kind, run.Ended)).OrderByDescending(group => group.Count()))
            {
                Line($"- {group.Key.Kind}, {group.Key.Ended}: {group.Count()}");
            }

            Line($"- No hiding place near: {fights.Shelter.NoPlace}");
            Line($"- Could not run: {fights.Shelter.OnFoot} walked behind a near wall, {fights.Shelter.CannotRun} fought on");
            Line($"- Stopped before the exact place and recovered there: {fights.Shelter.StoppedShort.Count}{(fights.Shelter.StoppedShort.Count == 0 ? "" : $", metres missing: {string.Join(", ", fights.Shelter.StoppedShort.Select(missing => missing.ToString("F1")))}")}");
            Line($"- Slowest choice of a place: {fights.Shelter.SlowestChoiceMs:F2} ms, second {fights.Shelter.SecondSlowestChoiceMs:F2} ms, average {fights.Shelter.ChoicesMs / Math.Max(1, fights.Shelter.Places.Choices):F2} ms; cover places on the map: {fights.Shelter.KnownPlaces}");
            ShelterBehaviour.PlaceCounts places = fights.Shelter.Places;
            Line($"- Choices: {places.Choices}; places listed: {places.Listed}; in range: {places.InRange}; tested: {places.Tested}; hiding: {places.Hiding}, of these thin: {places.Narrow}");
            Line($"");
            Line($"| At, s | Bot | Type | Kind | Before | Threat, m | Place, m | Health, % | After, % | Reloaded | Treatments | Helped | Refused | Took, s | Ended |");
            Line($"|---:|---:|---|---|---|---:|---:|---:|---:|---|---:|---:|---:|---:|---|");
            foreach (ShelterBehaviour.Run run in fights.Shelter.Runs)
            {
                string after = run.HealthAfter is { } left ? FormattableString.Invariant($"{left * 100:F0}") : "-";
                Line($"| {run.Time:F0} | {run.Bot} | {run.BotType} | {run.Kind} | {run.Before} | {run.Threat:F0} | {run.Distance:F0} | {run.Health * 100:F0} | {after} | {(run.Reloaded ? "Yes" : "")} | {run.Heals} | {run.Helped} | {run.FailedHeals} | {run.Seconds:F1} | {run.Ended} |");
            }
        }

        if (raid.Overwatch is { Characters: { } characters })
        {
            Line($"");
            Line($"## Difficulty and personality");
            Line($"");
            Line($"- Preset: {characters.Preset}; bots changed: {characters.Changed}; left alone because values are shared: {characters.Shared}; set again: {characters.SetAgain}");
            foreach ((string kind, var list) in characters.Senses)
            {
                var scoped = list.Where(entry => entry.Gear.Zoom >= 1.5f).ToArray();
                Line($"- Senses, {kind}: hearing {Range(list.Select(entry => entry.Values.HearingRange))}, sight {Range(list.Select(entry => entry.Values.SightRange))} m; with a headset {list.Count(entry => entry.Gear.Headset)} of {list.Count}, with a scope {scoped.Length}{(scoped.Length == 0 ? "" : $" ({Range(scoped.Select(entry => entry.Gear.Zoom))}x)")}");
            }

            Line($"- PMCs whose scope or headset changed later: {characters.GearChanges}; gear that could not be read: {characters.GearErrors}");
            foreach (var group in characters.Levels.GroupBy(entry => entry.Key.Group))
            {
                Line($"- Levels, {group.Key}: {string.Join(", ", group.Select(entry => $"{entry.Key.Level} {entry.Value}"))}");
            }

            Line($"- Profiles: {string.Join(", ", characters.Profiles.Select(pair => $"{pair.Key} {pair.Value}"))}");
        }

        if (raid.Fights is { } fight)
        {
            Line($"");
            Line($"## Shooting");
            Line($"");
            foreach ((BotGroup group, SampleStats delay) in fight.Stats.FirstShot)
            {
                Line($"- {group}, first sight to first shot: {delay.Percentile(0.5):F1} s median of {delay.Count}");
            }

            foreach ((BotGroup group, (SampleStats toClear, SampleStats toShot)) in fight.Stats.Reactions)
            {
                Line($"- {group}, median of {toClear.Count}: {toClear.Percentile(0.5):F1} s from sight to a clear line of fire, then {toShot.Percentile(0.5):F1} s to the shot, 90 % within {toShot.Percentile(0.9):F1} s");
            }

            if (fight.Stats.ShortestFirstShot < double.MaxValue)
            {
                Line($"- Shortest: {fight.Stats.ShortestFirstShot:F2} s");
            }

            Line($"");
            Line($"| Bots | Distance, m | Trigger pulls | Aim time, s | Spread |");
            Line($"|---|---|---:|---:|---:|");
            foreach (((BotGroup group, int band), AimTally aim) in fight.Stats.Aim)
            {
                Line($"| {group} | {FightStats.BandName(band)} | {aim.Bursts} | {aim.AverageAimTime:F2} | {aim.AverageSpread:F2} |");
            }

            Line($"");
            Line($"## Treatments");
            Line($"");
            if (raid.Rescue is { } rescue)
            {
                Line($"- Treatments that did not end by themselves, ended by Outrider: {rescue.Rescued}; bots without a ready weapon among them: {rescue.Unarmed}; healing marks the game forgot to clear: {rescue.Forgotten}");
                Line($"");
            }

            Line($"| Controlled by | Kind | Count | Helped | Interrupted by a hit | Median length, s | Longest, s |");
            Line($"|---|---|---:|---:|---:|---:|---:|");
            foreach (var group in fight.Treatments.GroupBy(treatment => (treatment.Held, treatment.Kind)))
            {
                float[] lengths = group.Select(treatment => treatment.Seconds).Order().ToArray();
                Line($"| {(group.Key.Held ? "Outrider" : "Game")} | {group.Key.Kind} | {lengths.Length} | {group.Count(treatment => treatment.Helped)} | {group.Count(treatment => treatment.Hit)} | {lengths[lengths.Length / 2]:F1} | {lengths[^1]:F1} |");
            }
        }

        if (raid.Loot is { Records.Count: > 0 } loot)
        {
            Line($"");
            Line($"## Looting");
            Line($"");
            Line($"| Sent by | What | Visits | Took something | Items gained | Value gained, roubles | New weapon | Median time, s | Longest, s |");
            Line($"|---|---|---:|---:|---:|---:|---:|---:|---:|");
            foreach (var group in loot.Records.GroupBy(visit => (visit.Held, visit.Kind)))
            {
                float[] times = group.Select(visit => visit.Seconds).Order().ToArray();
                Line($"| {(group.Key.Held ? "Outrider" : "Game")} | {group.Key.Kind} | {times.Length} | {group.Count(visit => visit.Took)} | {group.Sum(visit => visit.ItemsAfter - visit.Items)} | {group.Sum(visit => visit.ValueAfter - visit.Value):F0} | {group.Count(visit => visit.NewWeapon)} | {times[times.Length / 2]:F1} | {times[^1]:F1} |");
            }
        }

        if (raid.Unseen is { } forgotten)
        {
            Line($"");
            Line($"- Bots ignored you for at least a part of this raid; they had to forget you {forgotten} times.");
        }

        if (raid.Staged is { WasUsed: true } staged)
        {
            WriteStaged(staged, Line);
        }

        if (raid.Script is { WasUsed: true } script)
        {
            WriteScript(script, Line);
        }

        if (raid.Muster is { } muster)
        {
            WriteMuster(muster, Line);
        }

        WriteChecks(raid, Line);
        Line($"");
        Line($"## Control");
        Line($"");
        Line($"- Leases given: {s.Leases}");
        foreach ((string reason, int count) in s.Releases.OrderByDescending(pair => pair.Value))
        {
            Line($"- Ended, {reason}: {count}");
        }

        if (raid.Navigator.Results.Count > 0)
        {
            Line($"");
            Line($"## Outrider's own movement");
            Line($"");
            foreach ((JourneyResult result, int count) in raid.Navigator.Results.OrderByDescending(pair => pair.Value))
            {
                Line($"- {result}: {count}");
            }

            Line($"- Bots freed while moving: {raid.Navigator.Recoveries}; longest queue for a path search: {raid.Navigator.LongestQueue}");
            Line($"- Partial paths followed on long ways: {raid.Navigator.Stages}; shortened after a failed search: {raid.Navigator.ShorterStages}");
            Line($"- Minefields and sniper zones on the map: {raid.Navigator.KnownDangers}; ways refused because of them: {raid.Navigator.Dangerous}");
        }

        if (raid.Test is { } takeover)
        {
            Line($"");
            Line($"## Doors checked for the test");
            Line($"");
            foreach ((string check, int count) in takeover.DoorChecks.OrderByDescending(pair => pair.Value))
            {
                Line($"- {check}: {count}");
            }
        }

        if (raid.DoorWatch is { Crossings.Count: > 0 } watch)
        {
            Line($"");
            Line($"## Doorways crossed");
            Line($"");
            Line($"| Bot controlled by | Door | Times | Average time near it, s |");
            Line($"|---|---|---:|---:|");
            foreach (((bool ours, string state), DoorWatch.Tally tally) in watch.Crossings.OrderBy(pair => pair.Key))
            {
                Line($"| {(ours ? "Outrider" : "Game")} | {state} | {tally.Count} | {tally.Seconds / tally.Count:F1} |");
            }
        }

        IReadOnlyList<TakeoverSession> tests = raid.Test?.Sessions ?? [];
        if (tests.Count > 0)
        {
            Line($"");
            Line($"## Takeover test");
            Line($"");
            foreach (var group in tests.GroupBy(test => test.Release).OrderBy(group => group.Key))
            {
                Line($"- Release {group.Key}: {group.Count()}");
            }

            Line($"");
            Line($"| Bot | Type | Move | Release | Moved afterwards | Before | After | Door | Long trip | Freed | Last position | Lost |");
            Line($"|---:|---|---|---|---:|---|---|---|---|---:|---|---|");
            foreach (TakeoverSession test in tests)
            {
                string lost = test.Lost == LostReason.None ? "" : string.Create(CultureInfo.InvariantCulture, $"{test.Lost} at {test.LostTime:F0} s");
                Vec3 at = test.LastPosition;
                string door = test.DoorStates.Count == 0 ? "" : string.Create(CultureInfo.InvariantCulture,
                    $"{string.Join(" > ", test.DoorStates)}; {(test.PassedWhile is null ? "not passed" : $"passed while {test.PassedWhile}")}, {test.DoorDistance:F1} m");
                string trip = test.LongTrip == 0 ? "" : string.Create(CultureInfo.InvariantCulture, $"{test.LongTrip:F0} m, {test.Stages} partial paths");
                Line($"| {test.BotId} | {test.BotType} | {test.Move} | {test.Release} | {test.DistanceAfterRelease:F1} m | {test.LayerBefore} | {test.DecisionAfter} | {door} | {trip} | {test.Recoveries} | {at.X:F0}, {at.Y:F0}, {at.Z:F0} | {lost} |");
            }
        }

        Line($"");
        Line($"## Patch calls");
        Line($"");
        foreach ((string id, long hits) in raid.Hits)
        {
            Line($"- {id}: {hits}");
        }

        return text.ToString();

        void Knowledge(string target, KnowledgeStats known) =>
            Line($"| {target} | {known.Samples} | {known.Seeing} | {known.GroupSees} | {known.NobodySees} | {known.NeverSeenItself} | {known.MovedUnseen} | {known.KnownAnyway} | {known.AverageError:F1} |");

        void Row(string name, SampleStats stats) =>
            Line($"| {name} | {stats.Average:F3} | {stats.Percentile(0.95):F3} | {stats.Max:F3} | {stats.Count} |");
    }
}
