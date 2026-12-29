using Outrider.Core;
using Outrider.Core.Recording;
using Xunit;

namespace Outrider.Tests;

public sealed class RaidShelfTests : IDisposable
{
    private const string First = "20261228-100000-raid1-bigmap";
    private const string Second = "20261229-100000-raid2-Interchange";
    private readonly string _folder = Directory.CreateTempSubdirectory("outrider").FullName;
    private readonly RaidShelf _shelf;

    public RaidShelfTests()
    {
        _shelf = new RaidShelf([_folder, Path.Combine(_folder, "missing")]);
        Put(First + ".md", "# Outrider 0.22.0: bigmap\n\n- Role: Host; length: 652 s\n- Bots spawned: 81; most\n");
        Put(Second + ".jsonl", """{"t":"raid","format":1,"version":"0.24.0","map":"Interchange"}""" + "\n");
        Put(Second + ".md", "x");
        Put(Second + "-freeze.txt", "x");
        Put("benchmark.csv", "x");
    }

    public void Dispose() => Directory.Delete(_folder, true);

    [Fact]
    public void Lists_raids_with_all_their_files()
    {
        IReadOnlyList<RaidEntry> raids = _shelf.List();
        Assert.Equal([Second, First], raids.Select(raid => raid.Name));
        Assert.Equal(("bigmap", 652f, 81, "0.22.0", false), (raids[1].Map, raids[1].Seconds, raids[1].Bots, raids[1].Version, raids[1].Recorded));
        Assert.True(raids[0].Recorded);
        Assert.Equal(Directory.GetFiles(_folder, Second + "*").Sum(file => new FileInfo(file).Length), raids[0].Bytes);
    }

    [Fact]
    public void Deletes_only_the_named_raids()
    {
        Assert.Equal(1, _shelf.Delete([Second, Second]).Deleted);
        Assert.Equal([First + ".md", "benchmark.csv"], Directory.GetFiles(_folder).Select(Path.GetFileName).Order());
    }

    [Theory]
    [InlineData("")]
    [InlineData("benchmark")]
    [InlineData("20261228-100000-raid1")]
    [InlineData("../20261228-100000-raid1-bigmap")]
    [InlineData("20261228-100000-raid1-bigmap.md")]
    [InlineData("20261228-100000-raid1-bigmap\n")]
    public void Other_names_delete_nothing(string name)
    {
        Assert.Equal(0, _shelf.Delete([name]).Deleted);
        Assert.Equal(5, Directory.GetFiles(_folder).Length);
    }

    [Fact]
    public void A_raid_that_is_being_recorded_stays_whole()
    {
        using (new FileStream(Path.Combine(_folder, Second + ".jsonl"), FileMode.Open, FileAccess.Write, FileShare.None))
        {
            Assert.Equal([Second], _shelf.Delete([Second]).Failed);
            Assert.Equal(0, _shelf.Pack().Count);
        }

        Assert.Equal(5, Directory.GetFiles(_folder).Length);
    }

    [Fact]
    public void Packed_recordings_can_still_be_read()
    {
        Assert.Equal(1, _shelf.Pack().Count);
        string file = _shelf.Recording(Second)!;
        Assert.EndsWith(RecordingFile.Packed, file);
        Assert.False(File.Exists(Path.Combine(_folder, Second + ".jsonl")));
        Assert.Equal("Interchange", Assert.IsType<HeaderRecord>(Assert.Single(RecordingFile.Load(file))).Map);
        Assert.Contains("Raid on", RaidPage.Make(RecordingFile.Load(file), new MapFolder(_folder, "/maps"), new MapFolder(_folder, "/ready"), new MapFolder(_folder, "/paper"), "/outrider/raids"));
    }

    [Fact]
    public void Finished_recordings_run_the_last_step()
    {
        string file = Path.Combine(_folder, First + ".jsonl");
        var recorder = new BackgroundRecorder(File.Create(file), 1 << 20, () => RecordingFile.Pack(file));
        recorder.Finish(1, "over");
        Assert.True(recorder.WaitUntilClosed(TimeSpan.FromSeconds(10)));
        Assert.Null(recorder.Error);
        Assert.True(File.Exists(file + ".gz") && !File.Exists(file));
    }

    private void Put(string name, string text) => File.WriteAllText(Path.Combine(_folder, name), text);
}
