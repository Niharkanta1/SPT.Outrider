using Outrider.Core;
using Outrider.Core.Recording;

namespace Outrider.Tools;

/// <summary>Turns a recording into a web page. Pictures of maps lie next to the folder of the page, photos in "maps", realistic ones in "ready" and drawn ones in "paper"; the page links to them.</summary>
internal static class ReportCommand
{
    public static string PageFor(string file) =>
        (file.EndsWith(".gz", StringComparison.OrdinalIgnoreCase) ? file[..^RecordingFile.Packed.Length] : Path.ChangeExtension(file, null)) + ".html";

    public static int Run(string file, string output)
    {
        string folder = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(output))!, "..");
        File.WriteAllText(output, RaidPage.Make(RecordingFile.Load(file), new MapFolder(Path.Combine(folder, "maps"), "../maps"), new MapFolder(Path.Combine(folder, "ready"), "../ready"), new MapFolder(Path.Combine(folder, "paper"), "../paper"), null));
        Console.WriteLine($"Report: {output}");
        return 0;
    }
}
