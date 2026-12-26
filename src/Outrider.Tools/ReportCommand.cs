using System.Text.Json;
using Outrider.Core;
using Outrider.Core.Recording;

namespace Outrider.Tools;

/// <summary>Turns a recording into one self-contained web page.</summary>
internal static class ReportCommand
{
    private const string Placeholder = "__REPORT_DATA__";
    private const float PointDistance = 1;
    private const float PointSeconds = 5;

    private enum State
    {
        Native,
        Combat,
        Outrider,
    }

    public static int Run(string file, string output)
    {
        List<BlackboxRecord> records = Recordings.Load(file);
        using Stream stream = typeof(ReportCommand).Assembly.GetManifestResourceStream("report.html")!;
        using var reader = new StreamReader(stream);

        // The serializer escapes angle brackets, so recorded text cannot end the script block.
        string page = reader.ReadToEnd().Replace(Placeholder, JsonSerializer.Serialize(Build(records), RecordJson.Options));
        File.WriteAllText(output, page);
        Console.WriteLine($"Report: {output}");
        return 0;
    }

    private static ReportData Build(List<BlackboxRecord> records)
    {
        var bots = new SortedDictionary<int, BotRow>();
        var perf = new List<PerfRecord>();
        var tiers = new int[4];
        float end = 0;
        foreach (BlackboxRecord record in records)
        {
            end = Math.Max(end, record.Time);
            switch (record)
            {
                case SpawnRecord spawn:
                    bots[spawn.Bot] = new BotRow(spawn.Bot, spawn.Type, spawn.Protected, spawn.Time);
                    break;
                case DecisionRecord decision when bots.TryGetValue(decision.In.BotId, out BotRow? bot):
                    bot.Add(decision);
                    break;
                case LeaseRecord lease when bots.TryGetValue(lease.Bot, out BotRow? bot):
                    bot.Leave(lease);
                    break;
                case BotEndRecord gone when bots.TryGetValue(gone.Bot, out BotRow? bot):
                    bot.End = gone.Time;
                    bot.Fate = gone.Cause is null ? gone.Reason : $"{gone.Reason}: {gone.Cause}";
                    break;
                case PerfRecord sample:
                    perf.Add(sample);
                    tiers[0] += sample.High;
                    tiers[1] += sample.Medium;
                    tiers[2] += sample.Low;
                    tiers[3] += sample.Dormant;
                    break;
            }
        }

        foreach (BotRow bot in bots.Values.Where(bot => bot.Fate is null))
        {
            bot.End = end;
            bot.Fate = "alive at the end";
        }

        return new ReportData((HeaderRecord)records[0], end, records.OfType<EndRecord>().LastOrDefault()?.Reason ?? "not closed",
            [.. bots.Values], ProblemFinder.Find(records), perf, tiers, Replay.Run(records).Differences.Count);
    }

    private sealed record ReportData(
        HeaderRecord Raid, float End, string EndReason, List<BotRow> Bots, List<Problem> Problems, List<PerfRecord> Perf,
        int[] Tiers, int ReplayDifferences);

    private sealed class BotRow(int id, string type, bool isProtected, float start)
    {
        private Vec3 _lastPosition;
        private string? _lastText;

        public int Id => id;

        public string Type => type;

        public bool Protected => isProtected;

        public float Start => start;

        public float End { get; set; }

        public string? Fate { get; set; }

        public int Leases { get; private set; }

        public float Distance { get; private set; }

        /// <summary>Time, X, Z, state and index into <see cref="Texts"/>, one after another.</summary>
        public List<float> Points { get; } = [];

        public List<string> Texts { get; } = [];

        public void Add(DecisionRecord decision)
        {
            BotSnapshot bot = decision.In;
            Leases += decision.Change is LeaseChange.Grant or LeaseChange.Transfer ? 1 : 0;
            bool held = decision.Owner is not null && decision.Change != LeaseChange.Release;
            State state = held ? State.Outrider : bot.HasEnemy ? State.Combat : State.Native;
            string text = held ? $"{decision.Owner}: {decision.Reason}" : $"{bot.NativeLayer ?? "no behaviour"} / {bot.NativeDecision ?? "none"}";
            float moved = Points.Count == 0 ? 0 : bot.Position.DistanceTo(_lastPosition);
            if (Points.Count > 0 && _lastText == text && Points[^2] == (float)state && moved < PointDistance && bot.Time - Points[^5] < PointSeconds)
            {
                return;
            }

            Distance += moved;
            Append(bot.Time, bot.Position, state, text);
        }

        public void Leave(LeaseRecord lease)
        {
            if (Points.Count > 0)
            {
                Append(lease.Time, _lastPosition, State.Native, $"{lease.Owner} finished: {lease.Reason}");
            }
        }

        private void Append(float time, Vec3 position, State state, string text)
        {
            int index = Texts.IndexOf(text);
            if (index < 0)
            {
                index = Texts.Count;
                Texts.Add(text);
            }

            Points.AddRange([time, position.X, position.Z, (float)state, index]);
            _lastPosition = position;
            _lastText = text;
        }
    }
}
