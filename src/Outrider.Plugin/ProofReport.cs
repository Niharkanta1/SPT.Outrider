using System.Diagnostics;
using System.Globalization;
using System.Text;
using Outrider.Core;

namespace Outrider.Plugin;

internal enum PathOutcome
{
    None,
    Partial,
    Complete,
}

/// <param name="ShortBy">Metres between the end of Unity's path and the target.</param>
internal readonly record struct PathGap(Vec3 From, Vec3 To, PathOutcome Unity, float ShortBy, bool FromOnMesh, bool ToOnMesh);

internal sealed class RaidMetrics
{
    public SampleStats HookMicroseconds { get; } = new();

    public SampleStats BrainsMilliseconds { get; } = new(16384);

    public SampleStats SnapshotMicroseconds { get; } = new();

    public SampleStats SnapshotBytes { get; } = new();

    public List<PathGap> PathGaps { get; } = [];

    public List<string> Probes { get; } = [];

    public NativeWishLog NativeWishes { get; } = new();

    public int NativeWishErrors { get; set; }

    public int BrainRebuilds { get; set; }

    public long Paths { get; set; }

    public long PathFailures { get; set; }

    public int MaxBots { get; set; }

    public void Clear()
    {
        HookMicroseconds.Clear();
        BrainsMilliseconds.Clear();
        SnapshotMicroseconds.Clear();
        SnapshotBytes.Clear();
        PathGaps.Clear();
        Probes.Clear();
        NativeWishes.Clear();
        NativeWishErrors = BrainRebuilds = 0;
        Paths = PathFailures = MaxBots = 0;
    }
}

internal sealed record ReportContext(
    int RaidNumber,
    string Map,
    RaidRole Role,
    bool Halted,
    bool BrainHook,
    float Duration,
    float StartTime,
    int RegisteredBots,
    int Errors,
    IReadOnlyList<TakeoverSession> Sessions,
    RaidMetrics Metrics,
    IReadOnlyDictionary<string, long> Hits);

/// <summary>Writes one Markdown report and one path-gap CSV per raid.</summary>
internal static class ProofReport
{
    public static string Write(ReportContext raid)
    {
        string folder = Path.Combine(BepInEx.Paths.BepInExRootPath, "Outrider", "reports");
        Directory.CreateDirectory(folder);
        string map = string.Concat(raid.Map.Select(c => char.IsLetterOrDigit(c) ? c : '_'));
        string name = $"{DateTime.Now:yyyyMMdd-HHmmss}-raid{raid.RaidNumber}-{map}";
        string report = Path.Combine(folder, name + ".md");
        File.WriteAllText(report, Build(raid));

        if (raid.Metrics.PathGaps.Count > 0)
        {
            var csv = new StringBuilder("from_x,from_y,from_z,to_x,to_y,to_z,unity_path,short_by,from_on_mesh,to_on_mesh\n");
            foreach (PathGap gap in raid.Metrics.PathGaps)
            {
                csv.AppendLine(FormattableString.Invariant(
                    $"{gap.From.X:F2},{gap.From.Y:F2},{gap.From.Z:F2},{gap.To.X:F2},{gap.To.Y:F2},{gap.To.Z:F2},{gap.Unity},{gap.ShortBy:F2},{gap.FromOnMesh},{gap.ToOnMesh}"));
            }

            File.WriteAllText(Path.Combine(folder, name + "-paths.csv"), csv.ToString());
        }

        return report;
    }

    private static string Build(ReportContext raid)
    {
        RaidMetrics m = raid.Metrics;
        var text = new StringBuilder();
        void Line(FormattableString line) => text.AppendLine(line.ToString(CultureInfo.InvariantCulture));

        Line($"# Outrider technical proof: raid {raid.RaidNumber}");
        Line($"");
        Line($"- Map: {raid.Map}");
        Line($"- Role: {raid.Role}");
        Line($"- Brain hook installed: {raid.BrainHook}");
        Line($"- Length: {raid.Duration:F0} s");
        Line($"- Most bots at once: {m.MaxBots}");
        Line($"- Bots still registered when this was written: {raid.RegisteredBots}");
        Line($"- Bot brains rebuilt by the game: {m.BrainRebuilds}");
        Line($"- Outrider errors since launch: {raid.Errors}");
        Line($"- Takeovers stopped by an error: {raid.Halted}");
        Line($"- Managed memory: {GC.GetTotalMemory(false) / 1048576.0:F1} MB; process: {Process.GetCurrentProcess().WorkingSet64 / 1048576.0:F0} MB");
        Line($"");
        Line($"## Takeovers: {raid.Sessions.Count}");
        Line($"");
        foreach (var group in raid.Sessions.GroupBy(session => session.Release).OrderBy(group => group.Key))
        {
            Line($"- Release {group.Key}: {group.Count()}");
        }

        Line($"");
        Line($"| Bot | Type | Move | Release | Moved afterwards | Before | After | Last position | Lost |");
        Line($"|---:|---|---|---|---:|---|---|---|---|");
        foreach (TakeoverSession session in raid.Sessions)
        {
            string lost = session.Lost == LostReason.None
                ? ""
                : string.Create(CultureInfo.InvariantCulture, $"{session.Lost} at {session.LostTime - raid.StartTime:F0} s");
            Vec3 at = session.LastPosition;
            Line($"| {session.BotId} | {session.BotType} | {session.Move} | {session.Release} | {session.DistanceAfterRelease:F1} m | {session.LayerBefore} / {session.DecisionBefore} | {session.DecisionAfter} | {at.X:F0}, {at.Y:F0}, {at.Z:F0} | {lost} |");
        }

        Line($"");
        Line($"## What the game wanted while bots were held");
        Line($"");
        Line($"- Checks: {m.NativeWishes.Samples}; failed inside game code: {m.NativeWishErrors}");
        Line($"- \"Switches\" counts takeovers in which the game would have changed to that behaviour.");
        Line($"");
        Line($"| Behaviour | Priority | Checks | Switches |");
        Line($"|---|---:|---:|---:|");
        foreach (NativeWishLog.Entry wish in m.NativeWishes.Entries)
        {
            Line($"| {wish.Name} | {wish.Priority} | {wish.Samples} | {wish.Changes} |");
        }

        Line($"");
        Line($"## Cost");
        Line($"");
        Line($"| Measurement | Average | p95 | Max | Samples |");
        Line($"|---|---:|---:|---:|---:|");
        Row("All bot brains, ms per call", m.BrainsMilliseconds);
        Row("Hook body, us per bot update", m.HookMicroseconds);
        Row("Snapshot, us per bot", m.SnapshotMicroseconds);
        Row("Snapshot, bytes per bot", m.SnapshotBytes);
        Line($"");
        Line($"The hook body figure leaves out the .NET-to-native call. For the full cost, compare the first row with a raid where the hook is not installed.");
        Line($"");
        Line($"## Native pathfinding");
        Line($"");
        Line($"- Requests: {m.Paths}");
        Line($"- Failed: {m.PathFailures}");
        Line($"- Failures checked: {m.PathGaps.Count}");
        foreach (var group in m.PathGaps.GroupBy(gap => gap.Unity).OrderBy(group => group.Key))
        {
            Line($"- Unity path {group.Key}: {group.Count()}, ending {group.Average(gap => gap.ShortBy):F1} m short on average");
        }

        Line($"- Start off the navmesh: {m.PathGaps.Count(gap => !gap.FromOnMesh)}; target off the navmesh: {m.PathGaps.Count(gap => !gap.ToOnMesh)}");
        Line($"");
        Line($"## Patch calls");
        Line($"");
        foreach ((string id, long hits) in raid.Hits)
        {
            Line($"- {id}: {hits}");
        }

        if (m.Probes.Count > 0)
        {
            Line($"");
            Line($"## Native API probes");
            Line($"");
            foreach (string probe in m.Probes)
            {
                Line($"- {probe}");
            }
        }

        return text.ToString();

        void Row(string name, SampleStats stats) =>
            Line($"| {name} | {stats.Average:F3} | {stats.Percentile(0.95):F3} | {stats.Max:F3} | {stats.Count} |");
    }
}
