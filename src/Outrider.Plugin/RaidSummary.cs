using System.Diagnostics;
using System.Globalization;
using System.Text;
using BepInEx.Logging;
using Outrider.Core;

namespace Outrider.Plugin;

internal sealed record SummaryData(
    string Name, string Map, RaidRole Role, ModuleSet Modules, float Duration, int BotsLeft, int Errors, bool Halted,
    RaidStats Stats, FrameMeter Meter, PathMonitor? Paths, int MaxBacklog, long Dropped,
    IReadOnlyDictionary<string, long> Hits, IReadOnlyList<TakeoverSession> Tests);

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

        if (raid.Tests.Count > 0)
        {
            Line($"");
            Line($"## Takeover test");
            Line($"");
            foreach (var group in raid.Tests.GroupBy(test => test.Release).OrderBy(group => group.Key))
            {
                Line($"- Release {group.Key}: {group.Count()}");
            }

            Line($"");
            Line($"| Bot | Type | Move | Release | Moved afterwards | Before | After | Last position | Lost |");
            Line($"|---:|---|---|---|---:|---|---|---|---|");
            foreach (TakeoverSession test in raid.Tests)
            {
                string lost = test.Lost == LostReason.None ? "" : string.Create(CultureInfo.InvariantCulture, $"{test.Lost} at {test.LostTime:F0} s");
                Vec3 at = test.LastPosition;
                Line($"| {test.BotId} | {test.BotType} | {test.Move} | {test.Release} | {test.DistanceAfterRelease:F1} m | {test.LayerBefore} | {test.DecisionAfter} | {at.X:F0}, {at.Y:F0}, {at.Z:F0} | {lost} |");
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
