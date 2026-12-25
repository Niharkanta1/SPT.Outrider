using System.Text.Json;

namespace Outrider.Core.Recording;

/// <summary>Writes one JSON record per line and stops before the size limit. Not thread-safe.</summary>
public sealed class RecordingWriter(Stream stream, long maxBytes) : IDisposable
{
    /// <summary>Kept free so the closing record always fits.</summary>
    private const int EndReserve = 512;

    private long _written;

    public bool Truncated { get; private set; }

    public void Write(BlackboxRecord record)
    {
        if (Truncated && record is not EndRecord)
        {
            return;
        }

        byte[] line = JsonSerializer.SerializeToUtf8Bytes(record, RecordJson.Options);
        if (record is not EndRecord && _written + line.Length + 1 > maxBytes - EndReserve)
        {
            Truncated = true;
            return;
        }

        stream.Write(line);
        stream.WriteByte((byte)'\n');
        _written += line.Length + 1;
    }

    public void Flush() => stream.Flush();

    public void Dispose() => stream.Dispose();
}
