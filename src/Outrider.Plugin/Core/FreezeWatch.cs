using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Outrider.Plugin;

/// <summary>
/// Notices from another thread that the game no longer draws frames, and writes down where it hangs: a frozen game cannot do that itself.
/// Touches nothing of the game.
/// </summary>
internal sealed class FreezeWatch
{
    private const int CheckEveryMs = 2000;

    /// <summary>Loading may take long, so the first seconds of a raid do not count.</summary>
    private const float WatchAfter = 10;
    private static readonly TimeSpan Frozen = TimeSpan.FromSeconds(20);
    private readonly string _name;
    private readonly uint _mainThread = GetCurrentThreadId();
    private readonly ManualResetEventSlim _end = new();
    private long _lastFrame = Stopwatch.GetTimestamp();
    private float _raidTime;

    /// <summary>What Outrider is doing on the main thread; null while the game itself runs.</summary>
    public volatile string? Inside;

    /// <summary>The last part of Outrider that ended.</summary>
    public volatile string? Before;

    /// <summary>The last bot whose native brain ran.</summary>
    public volatile int Brain;

    public FreezeWatch(string raid)
    {
        _name = raid;
        new Thread(Run) { IsBackground = true, Name = "Outrider freeze watch", Priority = ThreadPriority.BelowNormal }.Start();
    }

    public void Frame(float raidTime)
    {
        _raidTime = raidTime;
        Volatile.Write(ref _lastFrame, Stopwatch.GetTimestamp());
    }

    public void Close() => _end.Set();

    private void Run()
    {
        while (!_end.Wait(CheckEveryMs))
        {
            if (_raidTime < WatchAfter || Stopwatch.GetElapsedTime(Volatile.Read(ref _lastFrame)) < Frozen)
            {
                continue;
            }

            try
            {
                string file = Path.Combine(OutputFolder.Reports, $"{_name}-freeze");
                File.WriteAllText(file + ".txt", FormattableString.Invariant(
                    $"No frame for {Frozen.TotalSeconds:F0} s. Raid time {_raidTime:F1} s. Main thread {_mainThread}. Outrider at work: {Inside ?? "no"}; before that: {Before ?? "nothing"}; last native brain: bot {Brain}.\n"));

                // Holds what every thread is doing. Stays on this computer.
                using FileStream dump = File.Create(file + ".dmp");
                using Process game = Process.GetCurrentProcess();
                bool written = MiniDumpWriteDump(game.Handle, (uint)game.Id, dump.SafeFileHandle, 0, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
                File.AppendAllText(file + ".txt", written ? "The dump next to this file shows where.\n" : $"No dump: error {Marshal.GetLastWin32Error()}.\n");
            }
            catch (Exception)
            {
                // Nobody could read a message now.
            }

            WaitForFrames();

            return;
        }
    }

    /// <summary>A long pause is not a hang. The note says so when the game goes on.</summary>
    private void WaitForFrames()
    {
        long seen = Volatile.Read(ref _lastFrame);
        while (!_end.Wait(CheckEveryMs))
        {
            if (Volatile.Read(ref _lastFrame) == seen)
            {
                continue;
            }

            try
            {
                File.AppendAllText(Path.Combine(OutputFolder.Reports, $"{_name}-freeze.txt"), "The game went on after that.\n");
            }
            catch (Exception)
            {
                // Only a remark.
            }

            return;
        }
    }

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("dbghelp.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool MiniDumpWriteDump(IntPtr process, uint id, SafeHandle file, int type, IntPtr exception, IntPtr user, IntPtr callback);
}
