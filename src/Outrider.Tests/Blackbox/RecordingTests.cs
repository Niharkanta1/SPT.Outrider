using System.Text;
using Outrider.Core;
using Outrider.Core.Recording;
using Xunit;

namespace Outrider.Tests;

public class RecordingTests
{
    private static readonly HeaderRecord Header = new(0, HeaderRecord.CurrentFormat, "1", "1", "factory", RaidRole.Host,
        new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), "Blackbox", new EngineSettings());

    private static List<BlackboxRecord> RoundTrip(params BlackboxRecord[] records)
    {
        using var stream = new MemoryStream();
        var writer = new RecordingWriter(stream, long.MaxValue);
        foreach (BlackboxRecord record in records)
        {
            writer.Write(record);
        }

        return Read(stream.ToArray());
    }

    private static List<BlackboxRecord> Read(byte[] bytes) => RecordingReader.Read(new StringReader(Encoding.UTF8.GetString(bytes)));

    /// <summary>Runs the live path: snapshot, decision, record.</summary>
    private static List<BlackboxRecord> Simulate(int seed)
    {
        var random = new Random(seed);
        var engine = new DecisionEngine(Header.Settings);
        var records = new List<BlackboxRecord> { Header };
        var minds = new BotMind[6];
        for (int id = 0; id < minds.Length; id++)
        {
            minds[id] = new BotMind();
            records.Add(new SpawnRecord(0, id, "assault", id == 5));
        }

        for (int step = 1; step < 1000; step++)
        {
            int id = random.Next(minds.Length);
            bool wish = random.Next(10) == 0;
            BotSnapshot bot = (Make.Bot(id, step * 0.0371f, random.NextSingle() * 600, random.Next(5) == 0) with
            {
                Protected = id == 5,
                NativeWish = wish ? "Danger" : null,
                NativeWishPriority = wish ? random.Next(100) : 0,
            }).Rounded();
            ActivityRequest[] requests = new[] { Make.Loot, Make.Quest, Make.Fight }.Where(_ => random.Next(2) == 0).ToArray();
            Evaluation result = engine.Evaluate(minds[id], bot, requests);
            records.Add(new DecisionRecord(bot.Time, bot, requests.Length == 0 ? null : requests, result.Tier, result.Change, result.Lease?.Owner, result.Reason));
            if (minds[id].Lease is { } lease && random.Next(8) == 0)
            {
                minds[id].SetLease(null);
                records.Add(new LeaseRecord(bot.Time, id, lease.Owner, "finished"));
            }
        }

        return records;
    }

    [Fact]
    public void KeepsEveryKindOfRecord()
    {
        BlackboxRecord[] records =
        [
            Header with { Settings = new EngineSettings { TierMargin = 0 } },
            new SpawnRecord(1, 1, "assault", false),
            new BrainRecord(2, 1),
            new PathFailRecord(3, new Vec3(1.25f, 2, 3), default, "Partial", 4.5f, true, false),
            new PathFailRecord(3, default, default, "Partial", 4.5f, true, false, 2, new Vec3(1, 2, 3), "Locked", 1.5f, 3, true),
            new KnowledgeRecord(4, 1, 7, true, "Sence", false, -1, 9999, new Vec3(1, 2, 3), new Vec3(4, 5, 6), "search"),
            new PerfRecord(4, 3, 1, 1, 1, 0, 8.3, 0.02, 0.1, 0, 0),
            new StallRecord(4, 410, 400, 390, 0.2, 200, 190, 20, 0, 1),
            new NoteRecord(5, "text"),
            new LeaseRecord(6, 1, ModuleId.Magpie, "done"),
            new BotEndRecord(7, 1, "died"),
            new EndRecord(8, "over", 0, false),
        ];
        Assert.Equal(records, RoundTrip(records));
        var layers = (LayersRecord)RoundTrip(Header, new LayersRecord(1, "assault", [new NativeLayer("StandBy", 8)]))[1];
        Assert.Equal(new NativeLayer("StandBy", 8), Assert.Single(layers.Layers));
    }

    [Fact]
    public void ReplayOfASavedRecordingMatchesExactly()
    {
        for (int seed = 0; seed < 20; seed++)
        {
            ReplayResult result = Replay.Run(RoundTrip([.. Simulate(seed)]));
            Assert.Equal(999, result.Decisions);
            Assert.Empty(result.Differences);
        }
    }

    [Fact]
    public void ReplayShowsTheEffectOfOtherSettings() =>
        Assert.NotEmpty(Replay.Run(Simulate(1), Header.Settings with { LowDistance = 250 }).Differences);

    [Fact]
    public void StopsBeforeTheSizeLimitAndStillCloses()
    {
        const int limit = 20_000;
        using var stream = new MemoryStream();
        var writer = new RecordingWriter(stream, limit);
        foreach (BlackboxRecord record in Simulate(1))
        {
            writer.Write(record);
        }

        Assert.True(writer.Truncated);
        writer.Write(new EndRecord(99, "over", 0, writer.Truncated));
        byte[] bytes = stream.ToArray();
        Assert.InRange(bytes.Length, limit / 2, limit);
        Assert.IsType<EndRecord>(Read(bytes)[^1]);
    }

    [Fact]
    public void IgnoresAHalfWrittenLastLineOnly()
    {
        using var stream = new MemoryStream();
        var writer = new RecordingWriter(stream, long.MaxValue);
        writer.Write(Header);
        writer.Write(new SpawnRecord(1, 1, "assault", false));
        byte[] whole = stream.ToArray();
        Assert.Single(Read(whole[..^5]));
        string broken = Encoding.UTF8.GetString(whole[..^5]) + "\n" + Encoding.UTF8.GetString(whole);
        Assert.ThrowsAny<Exception>(() => RecordingReader.Read(new StringReader(broken)));
    }

    [Fact]
    public void RejectsOtherFormats() =>
        Assert.Throws<InvalidDataException>(() => RoundTrip(Header with { Format = 99 }));

    [Fact]
    public void BackgroundRecorderWritesEverythingAndCloses()
    {
        string file = Path.GetTempFileName();
        try
        {
            var recorder = new BackgroundRecorder(File.Create(file), long.MaxValue);
            List<BlackboxRecord> records = Simulate(2);
            foreach (BlackboxRecord record in records)
            {
                recorder.Add(record);
            }

            recorder.Finish(50, "over");
            Assert.True(recorder.WaitUntilClosed(TimeSpan.FromSeconds(10)));
            Assert.Null(recorder.Error);
            using StreamReader reader = File.OpenText(file);
            List<BlackboxRecord> read = RecordingReader.Read(reader);
            Assert.Equal(records.Count + 1, read.Count);
            Assert.Equal(new EndRecord(50, "over", 0, false), read[^1]);
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public void AFailingDiskStopsRecordingWithoutThrowing()
    {
        var recorder = new BackgroundRecorder(new BrokenStream(), long.MaxValue);
        recorder.Add(Header);
        Assert.True(recorder.WaitUntilClosed(TimeSpan.FromSeconds(10)));
        Assert.IsType<IOException>(recorder.Error);
        recorder.Add(Header);
        Assert.Equal(1, recorder.Dropped);
    }

    private sealed class BrokenStream : MemoryStream
    {
        public override void Write(ReadOnlySpan<byte> buffer) => throw new IOException("disk full");
    }
}

public class ProblemFinderTests
{
    private static DecisionRecord Seen(float time, float x, bool moving = true, string decision = "walk") =>
        new(time, Make.Bot(time: time) with { Position = new Vec3(x, 0, 0), Moving = moving, NativeDecision = decision },
            null, BotTier.Medium, LeaseChange.None, null, null);

    private static List<string> Kinds(IEnumerable<BlackboxRecord> records) =>
        ProblemFinder.Find([new SpawnRecord(0, 1, "assault", false), .. records, new EndRecord(1000, "over", 0, false)])
            .Select(problem => problem.Kind).ToList();

    [Fact]
    public void ReportsABotThatTriesToMoveButStaysOnce() =>
        Assert.Equal(["Possibly stuck"], Kinds(Enumerable.Range(0, 100).Select(i => Seen(i, 5))));

    [Fact]
    public void IgnoresWalkingAndWaitingBots()
    {
        Assert.Empty(Kinds(Enumerable.Range(0, 100).Select(i => Seen(i, i))));
        Assert.Empty(Kinds(Enumerable.Range(0, 100).Select(i => Seen(i, 5, moving: false))));
    }

    [Fact]
    public void ReportsRapidSwitching() =>
        Assert.Contains("Rapid switching", Kinds(Enumerable.Range(0, 12).Select(i => Seen(i * 0.5f, i, decision: i % 2 == 0 ? "walk" : "stand"))));

    [Fact]
    public void GroupsFreezesThatFollowEachOther()
    {
        static StallRecord At(float time) => new(time, 400, 380, 360, 1, 200, 190, 20, 0, 0);
        Assert.Equal(["Freeze", "Freeze"], Kinds([At(10), At(13), At(16), At(100)]));
    }

    [Fact]
    public void ReportsRepeatedPathFailuresAndMissingEnd()
    {
        var path = new PathFailRecord(1, default, new Vec3(9, 0, 9), "Partial", 5, true, true);
        Assert.Equal(["Repeated path failure"], Kinds(Enumerable.Repeat(path, 5)));
        Assert.Empty(Kinds(Enumerable.Repeat(path, 4)));
        Assert.Equal("Incomplete recording", Assert.Single(ProblemFinder.Find([])).Kind);
    }
}
