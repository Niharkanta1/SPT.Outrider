using System.Globalization;
using System.Text.RegularExpressions;
using Outrider.Core.Recording;

namespace Outrider.Core;

/// <summary>One raid with all its files.</summary>
/// <param name="Bytes">Size of all its files together.</param>
/// <param name="Recorded">It has a recording, so there is a page with a map.</param>
/// <param name="Seconds">Length, or 0 when no report tells it.</param>
public sealed record RaidEntry(string Name, DateTime Started, string Map, long Bytes, bool Recorded, float Seconds, int Bots, string Version);

/// <param name="Failed">Raids that still have files, for example because one is being recorded.</param>
public sealed record RaidRemoval(int Deleted, long Bytes, IReadOnlyList<string> Failed);

/// <summary>
/// The files of all raids in the report folders: lists them, finds them and deletes them. It only ever touches files whose
/// name begins with the name of a raid, directly in those folders.
/// </summary>
public sealed partial class RaidShelf(IReadOnlyList<string> folders)
{
    /// <summary>The numbers for the list are in the first lines of a report.</summary>
    private const int HeadLines = 6;

    [GeneratedRegex(@"^(\d{8}-\d{6})-raid\d+-([A-Za-z0-9_]+)(?=[-.])")]
    private static partial Regex Name();

    [GeneratedRegex(@"^\d{8}-\d{6}-raid\d+-[A-Za-z0-9_]+$")]
    private static partial Regex WholeName();

    [GeneratedRegex(@"^# Outrider (\S+): |length: (\d+) s|Bots spawned: (\d+)")]
    private static partial Regex Facts();

    /// <summary>All raids, newest first.</summary>
    public IReadOnlyList<RaidEntry> List() =>
        [.. AllFiles().GroupBy(file => file.Raid).Select(raid => Describe(raid.Key, [.. raid.Select(file => file.File)])).OfType<RaidEntry>().OrderByDescending(raid => raid.Started)];

    /// <returns>The recording of a raid, or null.</returns>
    public string? Recording(string raid) => FilesOf(raid).Find(file => RecordingFile.Is(file.Name))?.FullName;

    /// <returns>The written report of a raid, or null.</returns>
    public string? Report(string raid) => FilesOf(raid).Find(file => file.Extension == ".md")?.FullName;

    /// <summary>Deletes all files of these raids for good.</summary>
    public RaidRemoval Delete(IEnumerable<string> raids)
    {
        int deleted = 0;
        long bytes = 0;
        var failed = new List<string>();
        foreach (string raid in raids.Distinct())
        {
            // The recording goes first: when it is in use, the raid is not over and everything stays.
            List<FileInfo> files = [.. FilesOf(raid).OrderByDescending(file => RecordingFile.Is(file.Name))];
            try
            {
                foreach (FileInfo file in files)
                {
                    long size = file.Length;
                    file.Delete();
                    bytes += size;
                }

                deleted += files.Count > 0 ? 1 : 0;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                failed.Add(raid);
            }
        }

        return new RaidRemoval(deleted, bytes, failed);
    }

    /// <summary>Compresses recordings that are still plain, such as those of older versions or after a crash.</summary>
    /// <returns>How many it compressed, and the bytes this saved.</returns>
    public (int Count, long Saved) Pack()
    {
        int count = 0;
        long saved = 0;
        foreach ((_, FileInfo file) in AllFiles().Where(file => file.File.Extension == RecordingFile.Plain).ToArray())
        {
            try
            {
                long before = file.Length;
                RecordingFile.Pack(file.FullName);
                saved += before - new FileInfo(file.FullName + ".gz").Length;
                count++;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                // It is being written, or somebody reads it. The next start tries again.
            }
        }

        return (count, saved);
    }

    private List<FileInfo> FilesOf(string raid) =>
        WholeName().IsMatch(raid) ? [.. AllFiles().Where(file => file.Raid == raid).Select(file => file.File)] : [];

    private IEnumerable<(string Raid, FileInfo File)> AllFiles() =>
        from folder in folders
        where Directory.Exists(folder)
        from file in new DirectoryInfo(folder).EnumerateFiles()
        let match = Name().Match(file.Name)
        where match.Success
        select (match.Value, file);

    private static RaidEntry? Describe(string name, List<FileInfo> files)
    {
        Match match = Name().Match(name + ".");
        if (!DateTime.TryParseExact(match.Groups[1].Value, "yyyyMMdd-HHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime started))
        {
            return null;
        }

        (string version, float seconds, int bots, long bytes) = ("", 0, 0, 0);
        try
        {
            bytes = files.Sum(file => file.Length);
            if (files.Find(file => file.Extension == ".md") is { } report)
            {
                foreach (Match fact in File.ReadLines(report.FullName).Take(HeadLines).SelectMany(line => Facts().Matches(line)))
                {
                    version = fact.Groups[1].Success ? fact.Groups[1].Value : version;
                    seconds = fact.Groups[2].Success ? float.Parse(fact.Groups[2].Value, CultureInfo.InvariantCulture) : seconds;
                    bots = fact.Groups[3].Success ? int.Parse(fact.Groups[3].Value, CultureInfo.InvariantCulture) : bots;
                }
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // Deleted or being written at this moment: the list then shows less about it.
        }

        return new RaidEntry(name, started, match.Groups[2].Value, bytes, files.Exists(file => RecordingFile.Is(file.Name)), seconds, bots, version);
    }
}
