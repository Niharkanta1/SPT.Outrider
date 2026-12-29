using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Outrider.Core;
using Outrider.Core.Recording;

namespace Outrider.Tools;

/// <summary>Runs a recording through the current decision code and lists what changed.</summary>
internal static class ReplayCommand
{
    private const int MaxShown = 50;

    /// <returns>1 when decisions differ although no setting was changed.</returns>
    public static int Run(string file, IReadOnlyList<string> overrides)
    {
        List<BlackboxRecord> records = RecordingFile.Load(file);
        EngineSettings settings = Apply(((HeaderRecord)records[0]).Settings, overrides);
        ReplayResult result = Replay.Run(records, settings);
        Console.WriteLine($"{result.Decisions} decisions replayed, {result.Differences.Count} different.");
        foreach (ReplayDifference difference in result.Differences.Take(MaxShown))
        {
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"{difference.Time,8:F1} s  bot {difference.Bot,-3} recorded: {difference.Recorded}; now: {difference.Replayed}"));
        }

        if (result.Differences.Count > MaxShown)
        {
            Console.WriteLine($"... and {result.Differences.Count - MaxShown} more.");
        }

        return overrides.Count == 0 && result.Differences.Count > 0 ? 1 : 0;
    }

    private static EngineSettings Apply(EngineSettings settings, IReadOnlyList<string> overrides)
    {
        JsonObject values = JsonSerializer.SerializeToNode(settings, RecordJson.Options)!.AsObject();
        foreach (string text in overrides)
        {
            string[] parts = text.Split('=', 2);
            string? name = values.Select(pair => pair.Key).FirstOrDefault(key => key.Equals(parts[0], StringComparison.OrdinalIgnoreCase));
            if (name is null || parts.Length != 2 || !float.TryParse(parts[1], CultureInfo.InvariantCulture, out float value))
            {
                throw new ArgumentException($"Expected name=number, got '{text}'. Names: {string.Join(", ", values.Select(pair => pair.Key))}.");
            }

            values[name] = value;
        }

        return values.Deserialize<EngineSettings>(RecordJson.Options)!;
    }
}
