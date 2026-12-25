using System.Diagnostics;
using Outrider.Core.Recording;
using UnityEngine;
using UnityEngine.AI;

namespace Outrider.Plugin;

/// <summary>Counts and times native path requests and checks a few failed ones to see why they failed.</summary>
internal sealed class PathMonitor(Action<PathFailRecord> report)
{
    private const int ChecksPerSecond = 5;
    private const float OnMeshDistance = 0.5f;
    private readonly NavMeshPath _path = new();
    private readonly HashSet<int> _bots = [];
    private int _checksLeft;
    private bool _checkedThisFrame;

    public long Requests { get; private set; }

    public long Failures { get; private set; }

    public double SearchMs { get; private set; }

    /// <summary>Totals of the frame in progress.</summary>
    public double FrameMs { get; private set; }

    public int FrameRequests { get; private set; }

    public int FrameFailures { get; private set; }

    public int FrameSkipped { get; private set; }

    public int FrameBots => _bots.Count;

    public void EverySecond() => _checksLeft = ChecksPerSecond;

    public void EndFrame()
    {
        FrameMs = FrameRequests = FrameFailures = FrameSkipped = 0;
        _checkedThisFrame = false;
        _bots.Clear();
    }

    public void Skipped() => FrameSkipped++;

    /// <param name="milliseconds">How long the game searched.</param>
    /// <param name="bot">The bot whose brain is running, or zero when the request came from elsewhere.</param>
    /// <returns>Milliseconds Outrider itself spent on checking a failure.</returns>
    public double Found(Vector3 from, Vector3 to, bool found, float time, int bot, double milliseconds)
    {
        FrameMs += milliseconds;
        SearchMs += milliseconds;
        Requests++;
        FrameRequests++;
        _bots.Add(bot);
        if (found)
        {
            return 0;
        }

        Failures++;
        FrameFailures++;

        // A check repeats the search, so never add more than one to a frame that may already be slow.
        if (_checksLeft <= 0 || _checkedThisFrame)
        {
            return 0;
        }

        _checksLeft--;
        _checkedThisFrame = true;
        long start = Stopwatch.GetTimestamp();
        Check(from, to, time, bot);
        return Stopwatch.GetElapsedTime(start).TotalMilliseconds;
    }

    private void Check(Vector3 from, Vector3 to, float time, int bot)
    {
        string outcome = "None";
        float shortBy = Vector3.Distance(from, to);
        if (NavMesh.CalculatePath(from, to, NavMesh.AllAreas, _path) && _path.status != NavMeshPathStatus.PathInvalid)
        {
            outcome = _path.status == NavMeshPathStatus.PathComplete ? "Complete" : "Partial";
            var corners = _path.corners;
            if (corners.Length > 0)
            {
                shortBy = Vector3.Distance(corners[corners.Length - 1], to);
            }
        }

        report(new PathFailRecord(time, BotHandle.ToCore(from), BotHandle.ToCore(to), outcome, shortBy, IsOnMesh(from), IsOnMesh(to), bot));
    }

    private static bool IsOnMesh(Vector3 point) =>
        NavMesh.SamplePosition(point, out _, OnMeshDistance, NavMesh.AllAreas);
}
