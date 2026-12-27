using System.Text.Json;

namespace Outrider.Core.Recording;

public static class RecordingReader
{
    /// <summary>Reads a recording. A half-written last line, as left by a crash, is ignored.</summary>
    public static List<BlackboxRecord> Read(TextReader reader)
    {
        var records = new List<BlackboxRecord>();
        string? line = reader.ReadLine();
        while (line is not null)
        {
            string? next = reader.ReadLine();
            if (line.Length > 0)
            {
                try
                {
                    records.Add(JsonSerializer.Deserialize<BlackboxRecord>(line, RecordJson.Options)!);
                }
                catch (JsonException) when (next is null)
                {
                    break;
                }
            }

            line = next;
        }

        if (records.FirstOrDefault() is not HeaderRecord header)
        {
            throw new InvalidDataException("The recording does not start with a raid header.");
        }

        if (header.Format != HeaderRecord.CurrentFormat)
        {
            throw new InvalidDataException($"Recording format {header.Format} is not supported; expected {HeaderRecord.CurrentFormat}.");
        }

        return records;
    }
}
