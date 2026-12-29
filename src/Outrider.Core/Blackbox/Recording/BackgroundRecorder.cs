using System.Threading.Channels;

namespace Outrider.Core.Recording;

/// <summary>
/// Moves records to a file on its own thread. <see cref="Add"/> never waits: when the queue is full
/// the record is dropped and counted.
/// </summary>
public sealed class BackgroundRecorder
{
    private const int QueueSize = 8192;
    private static readonly TimeSpan FlushEvery = TimeSpan.FromSeconds(1);
    private readonly Channel<BlackboxRecord> _queue = Channel.CreateBounded<BlackboxRecord>(
        new BoundedChannelOptions(QueueSize) { SingleReader = true, SingleWriter = true });
    private readonly RecordingWriter _writer;
    private readonly Thread _thread;
    private readonly Action? _closed;
    private long _dropped;

    /// <param name="closed">Runs on the thread of the recorder once the file is closed.</param>
    public BackgroundRecorder(Stream stream, long maxBytes, Action? closed = null)
    {
        _closed = closed;
        _writer = new RecordingWriter(stream, maxBytes);
        _thread = new Thread(Run) { IsBackground = true, Name = "Outrider Blackbox", Priority = ThreadPriority.BelowNormal };
        _thread.Start();
    }

    public long Dropped => Interlocked.Read(ref _dropped);

    /// <summary>The recording reached its size limit, so the rest of the raid is missing.</summary>
    public bool Truncated => _writer.Truncated;

    /// <summary>Set when writing failed. Recording has then stopped.</summary>
    public volatile Exception? Error;

    public void Add(BlackboxRecord record)
    {
        if (!_queue.Writer.TryWrite(record))
        {
            Interlocked.Increment(ref _dropped);
        }
    }

    /// <summary>Asks the thread to write what is queued, add the closing record and close the file.</summary>
    public void Finish(float time, string reason)
    {
        _end = (time, reason);
        _queue.Writer.TryComplete();
    }

    /// <summary>For tests and tools.</summary>
    public bool WaitUntilClosed(TimeSpan limit) => _thread.Join(limit);

    private (float Time, string Reason) _end;

    private void Run()
    {
        try
        {
            ChannelReader<BlackboxRecord> reader = _queue.Reader;
            DateTime flushed = DateTime.UtcNow;
            while (reader.WaitToReadAsync().AsTask().GetAwaiter().GetResult())
            {
                while (reader.TryRead(out BlackboxRecord? record))
                {
                    _writer.Write(record);
                }

                if (DateTime.UtcNow - flushed >= FlushEvery)
                {
                    _writer.Flush();
                    flushed = DateTime.UtcNow;
                }
            }

            _writer.Write(new EndRecord(_end.Time, _end.Reason, Dropped, _writer.Truncated));
        }
        catch (Exception error)
        {
            Error = error;
            _queue.Writer.TryComplete();
        }
        finally
        {
            _writer.Dispose();
        }

        try
        {
            _closed?.Invoke();
        }
        catch (Exception error)
        {
            Error ??= error;
        }
    }
}
