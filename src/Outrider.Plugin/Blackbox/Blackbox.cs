using BepInEx.Logging;
using Outrider.Core.Recording;

namespace Outrider.Plugin;

/// <summary>Writes one raid to a file. All methods return at once; the file is written on another thread.</summary>
internal sealed class Blackbox
{
    private readonly BackgroundRecorder _recorder;

    private Blackbox(BackgroundRecorder recorder, string file)
    {
        _recorder = recorder;
        File = file;
    }

    public string File { get; }

    public long Dropped => _recorder.Dropped;

    public Exception? Error => _recorder.Error;

    public static Blackbox? Open(HeaderRecord header, string name, long maxBytes, int keep, ManualLogSource log)
    {
        try
        {
            string folder = OutputFolder.Reports;
            foreach (FileInfo old in new DirectoryInfo(folder).GetFiles("*" + RecordingFile.Plain + "*")
                .OrderByDescending(file => file.LastWriteTimeUtc).Skip(keep - 1))
            {
                old.Delete();
            }

            string path = Path.Combine(folder, name + RecordingFile.Plain);
            var box = new Blackbox(new BackgroundRecorder(System.IO.File.Create(path), maxBytes, () => RecordingFile.Pack(path)), path);
            box.Add(header);
            return box;
        }
        catch (Exception error)
        {
            log.LogError($"[Blackbox] Recording is off for this raid: {error.Message}");
            return null;
        }
    }

    public bool Truncated => _recorder.Truncated;

    public void Add(BlackboxRecord record) => _recorder.Add(record);

    public void Close(float time, string reason) => _recorder.Finish(time, reason);
}

internal static class OutputFolder
{
    public static string Root => Path.Combine(BepInEx.Paths.BepInExRootPath, "Outrider");

    public static string Reports => Directory.CreateDirectory(Path.Combine(Root, "reports")).FullName;
}
