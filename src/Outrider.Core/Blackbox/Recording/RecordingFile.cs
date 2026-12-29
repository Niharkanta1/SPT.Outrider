using System.IO.Compression;

namespace Outrider.Core.Recording;

/// <summary>Recordings on disk: plain while a raid runs, compressed to about a twentieth afterwards.</summary>
public static class RecordingFile
{
    public const string Plain = ".jsonl";
    public const string Packed = ".jsonl.gz";
    private const string Unfinished = ".tmp";

    public static bool Is(string file) =>
        file.EndsWith(Plain, StringComparison.OrdinalIgnoreCase) || file.EndsWith(Packed, StringComparison.OrdinalIgnoreCase);

    public static List<BlackboxRecord> Load(string file)
    {
        using Stream stream = File.OpenRead(file);
        using Stream plain = file.EndsWith(".gz", StringComparison.OrdinalIgnoreCase) ? new GZipStream(stream, CompressionMode.Decompress) : stream;
        using var reader = new StreamReader(plain);
        return RecordingReader.Read(reader);
    }

    /// <summary>Replaces a plain recording by a compressed one. The plain file goes only when the other one is complete.</summary>
    /// <exception cref="IOException">The recording is in use.</exception>
    public static void Pack(string file)
    {
        string packed = file[..^Plain.Length] + Packed;
        string unfinished = packed + Unfinished;
        using (var source = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None))
        using (var target = new GZipStream(File.Create(unfinished), CompressionLevel.Optimal))
        {
            source.CopyTo(target);
        }

        File.SetLastWriteTimeUtc(unfinished, File.GetLastWriteTimeUtc(file));
        File.Move(unfinished, packed, true);
        File.Delete(file);
    }
}
