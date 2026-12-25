using Outrider.Core.Recording;

namespace Outrider.Tools;

internal static class Recordings
{
    public static List<BlackboxRecord> Load(string file)
    {
        using StreamReader reader = File.OpenText(file);
        return RecordingReader.Read(reader);
    }
}
