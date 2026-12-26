using System.Diagnostics;
using System.Globalization;
using System.Text;
using BepInEx.Logging;
using Outrider.Core;

namespace Outrider.Plugin;

internal sealed record SummaryData(
    string Name, string Map, RaidRole Role, ModuleSet Modules, float Duration, int BotsLeft, int Errors, bool Halted,
    RaidStats Stats, FrameMeter Meter, PathMonitor? Paths, int MaxBacklog, long Dropped,
    IReadOnlyDictionary<string, long> Hits, TakeoverTest? Test, Navigator Navigator, DoorMap? Doors, DoorWatch? DoorWatch);

/// <summary>Writes a short Markdown summary per raid and adds one line to the benchmark table.</summary>
internal static class RaidSummary
{
    private const string BenchmarkHeader =
        "raid,version,map,role,modules,seconds,frames,bots_avg,bots_max,frame_ms_avg,frame_ms_p95,outrider_ms_avg,outrider_ms_p95,outrider_ms_max,brains_ms_avg,brains_ms_p95,bytes_per_frame,process_mb";

    public static void Write(SummaryData raid, ManualLogSource log)
    {
        try
        {
            string file = Path.Combine(OutputFolder.Reports, raid.Name + ".md");
            File.WriteAllText(file, Build(raid));
            AppendBenchmark(raid);
            log.LogInfo($"[Report] {file}");
        }
        catch (Exception error)
        {
            log.LogError($"[Report] Could not write the summary: {error.Message}");
        }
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
            $"{raid.Name},{ModInfo.Version},{raid.Map},{raid.Role},{raid.Modules},{raid.Duration:F0},{m.Frame.Count},{m.Bots.Average:F1},{raid.Stats.MaxBots},{m.Frame.Average:F3},{m.Frame.Percentile(0.95):F3},{m.Outrider.Average:F4},{m.Outrider.Percentile(0.95):F4},{m.Outrider.Max:F3},{m.Brains.Average:F4},{m.Brains.Percentile(0.95):F4},{m.AllocatedBytes.Average:F0},{ProcessMegabytes():F0}\n"));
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
        Line($"- Native brain updates: {s.BrainUpdates}; held back by Outrider: {s.BrainUpdatesHeld}");
        Line($"- Evaluations: {s.Evaluations}; largest backlog: {raid.MaxBacklog}; brains rebuilt by the game: {s.BrainRebuilds}");
        Line($"- Recording records dropped: {raid.Dropped}; recording failed: {s.RecordingFailed}");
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
            Line($"- Frames over 50 ms after the first 20 s: {s.Stalls}. The web page shows their causes.");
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
            Line($"- Partial paths followed on long ways: {raid.Navigator.Stages}; slow searches by the game: {raid.Navigator.Thorough}");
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

        void Row(string name, SampleStats stats) =>
            Line($"| {name} | {stats.Average:F3} | {stats.Percentile(0.95):F3} | {stats.Max:F3} | {stats.Count} |");
    }
}
