namespace Outrider.Core.Recording;

/// <param name="Bot">Zero when the problem is not about one bot.</param>
public sealed record Problem(float Time, int Bot, string Kind, string Detail);

/// <summary>Flags moments in a recording that deserve a look. A flag is a hint, not proof of a fault.</summary>
public static class ProblemFinder
{
    private const float StuckSeconds = 20;
    private const float StuckDistance = 1;
    private const int SwitchLimit = 8;
    private const float SwitchWindow = 10;
    private const int PathRepeatLimit = 5;
    private const float LongLease = 300;
    private const float StallGroupSeconds = 10;

    public static List<Problem> Find(IReadOnlyList<BlackboxRecord> records)
    {
        var problems = new List<Problem>();
        var bots = new Dictionary<int, Track>();
        var targets = new Dictionary<(int, int, int), (int Count, PathFailRecord First)>();
        var stalls = new List<StallRecord>();
        float last = 0;
        bool ended = false;
        foreach (BlackboxRecord record in records)
        {
            last = Math.Max(last, record.Time);
            switch (record)
            {
                case SpawnRecord spawn:
                    bots[spawn.Bot] = new Track();
                    break;
                case DecisionRecord decision when bots.TryGetValue(decision.In.BotId, out Track? track):
                    Follow(track, decision, problems);
                    break;
                case LeaseRecord lease when bots.TryGetValue(lease.Bot, out Track? track):
                    EndLease(track, lease.Bot, lease.Time, problems);
                    break;
                case BotEndRecord end when bots.Remove(end.Bot, out Track? track):
                    EndLease(track, end.Bot, end.Time, problems);
                    break;
                case PathFailRecord path:
                    var key = ((int)MathF.Round(path.To.X), (int)MathF.Round(path.To.Y), (int)MathF.Round(path.To.Z));
                    (int count, PathFailRecord first) = targets.GetValueOrDefault(key, (0, path));
                    targets[key] = (count + 1, first);
                    break;
                case StallRecord stall:
                    if (stalls.Count > 0 && stall.Time - stalls[^1].Time > StallGroupSeconds)
                    {
                        ReportStalls(stalls, problems);
                    }

                    stalls.Add(stall);
                    break;
                case NoteRecord note:
                    problems.Add(new(note.Time, 0, "Note", note.Text));
                    break;
                case EndRecord end:
                    ended = true;
                    if (end.Dropped > 0 || end.Truncated)
                    {
                        problems.Add(new(end.Time, 0, "Incomplete recording", $"{end.Dropped} records dropped; size limit reached: {end.Truncated}"));
                    }

                    break;
            }
        }

        ReportStalls(stalls, problems);
        foreach ((int id, Track track) in bots)
        {
            EndLease(track, id, last, problems);
        }

        foreach (((int x, int y, int z), (int count, PathFailRecord first)) in targets.Where(target => target.Value.Count >= PathRepeatLimit))
        {
            problems.Add(new(first.Time, 0, "Repeated path failure", $"{count} failed paths to {x}, {y}, {z}"));
        }

        if (!ended)
        {
            problems.Add(new(last, 0, "Incomplete recording", "The file has no closing record, so the game may have crashed."));
        }

        problems.Sort((a, b) => a.Time.CompareTo(b.Time));
        return problems;
    }

    private static void Follow(Track track, DecisionRecord decision, List<Problem> problems)
    {
        BotSnapshot bot = decision.In;
        if (!bot.Moving || track.StillSince is null || bot.Position.DistanceTo(track.StillAt) > StuckDistance)
        {
            track.StillSince = bot.Moving ? bot.Time : null;
            track.StillAt = bot.Position;
            track.StuckReported = false;
        }
        else if (!track.StuckReported && bot.Time - track.StillSince >= StuckSeconds)
        {
            track.StuckReported = true;
            problems.Add(new(track.StillSince.Value, bot.BotId, "Possibly stuck",
                $"Trying to move for {StuckSeconds:F0} s without getting anywhere, near {bot.Position.X:F0}, {bot.Position.Y:F0}, {bot.Position.Z:F0}"));
        }

        if (decision.Change is LeaseChange.Release)
        {
            EndLease(track, bot.BotId, bot.Time, problems);
        }
        else if (decision.Change is LeaseChange.Grant or LeaseChange.Transfer)
        {
            EndLease(track, bot.BotId, bot.Time, problems);
            track.LeaseStart = bot.Time;
        }

        string action = $"{decision.Owner}/{bot.NativeDecision}";
        if (track.Action is not null && track.Action != action)
        {
            track.Switches.Enqueue(bot.Time);
            while (track.Switches.Peek() < bot.Time - SwitchWindow)
            {
                track.Switches.Dequeue();
            }

            if (track.Switches.Count >= SwitchLimit)
            {
                problems.Add(new(track.Switches.Peek(), bot.BotId, "Rapid switching",
                    $"{track.Switches.Count} action changes within {SwitchWindow:F0} s"));
                track.Switches.Clear();
            }
        }

        track.Action = action;
    }

    private static void ReportStalls(List<StallRecord> stalls, List<Problem> problems)
    {
        if (stalls.Count == 0)
        {
            return;
        }

        double total = stalls.Sum(stall => stall.FrameMs);
        string Share(Func<StallRecord, double> part) => $"{stalls.Sum(part) / total:P0}";
        problems.Add(new(stalls[0].Time, 0, "Freeze",
            $"{stalls.Count} long frames until {stalls[^1].Time:F0} s, up to {stalls.Max(stall => stall.FrameMs):F0} ms. "
            + $"Native bot brains {Share(stall => stall.BrainsMs)} of that time, their path searches {Share(stall => stall.PathsMs)}, "
            + $"Outrider {Share(stall => stall.OutriderMs)}. {stalls.Sum(stall => stall.Paths)} searches, {stalls.Sum(stall => stall.FailedPaths)} failed, {stalls.Sum(stall => stall.SkippedPaths)} skipped; "
            + $"{stalls.Count(stall => stall.GameCollections > 0)} with a game garbage collection."));
        stalls.Clear();
    }

    private static void EndLease(Track track, int bot, float time, List<Problem> problems)
    {
        if (track.LeaseStart is { } start && time - start > LongLease)
        {
            problems.Add(new(start, bot, "Long lease", $"One module held the bot for {time - start:F0} s"));
        }

        track.LeaseStart = null;
    }

    private sealed class Track
    {
        public float? StillSince;
        public Vec3 StillAt;
        public bool StuckReported;
        public string? Action;
        public float? LeaseStart;
        public readonly Queue<float> Switches = new();
    }
}
