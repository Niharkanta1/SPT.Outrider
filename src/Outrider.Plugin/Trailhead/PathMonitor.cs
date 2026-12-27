using System.Diagnostics;
using Outrider.Core;
using Outrider.Core.Recording;
using UnityEngine;
using UnityEngine.AI;

namespace Outrider.Plugin;

/// <summary>Counts and times native path requests and checks a few failed ones to see why they failed.</summary>
internal sealed class PathMonitor(Action<PathFailRecord> report, Action<string> note, DoorMap doors)
{
    private const int ChecksPerSecond = 5;
    private const float OnMeshDistance = 0.5f;
    private const float DoorRange = 4;
    private const float LongPart = 40;
    private const float SamePlace = 5;
    private const int MaxParts = 8;
    private PathFailRecord? _followed;
    private Vector3 _followedEnd;
    private Vector3 _followedGoal;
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

    /// <summary>Long partial paths that were searched on from their end, by whether that reached the goal.</summary>
    public Dictionary<bool, int> Followed { get; } = [];

    public void EverySecond() => _checksLeft = ChecksPerSecond;

    public void EndFrame()
    {
        FrameMs = FrameRequests = FrameFailures = FrameSkipped = 0;
        _checkedThisFrame = false;
        _bots.Clear();
        Bursts.EndFrame();
    }

    public BurstStats Bursts { get; } = new(note);

    public void Skipped(int bot)
    {
        FrameSkipped++;
        Bursts.Skipped(bot);
    }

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
        Bursts.Searched(bot, found, milliseconds);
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
        Vector3 end = from;
        if (NavMesh.CalculatePath(from, to, NavMesh.AllAreas, _path) && _path.status != NavMeshPathStatus.PathInvalid)
        {
            outcome = _path.status == NavMeshPathStatus.PathComplete ? "Complete" : "Partial";
            var corners = _path.corners;
            if (corners.Length > 0)
            {
                end = corners[corners.Length - 1];
                shortBy = Vector3.Distance(end, to);
            }
        }

        KnownDoor? door = doors.Nearest(end, DoorRange, out float distance);

        var record = new PathFailRecord(time, BotHandle.ToCore(from), BotHandle.ToCore(to), outcome, shortBy, IsOnMesh(from), IsOnMesh(to), bot,
            BotHandle.ToCore(end), door?.State(), distance);
        if (outcome == "Partial" && _followed is null && Vector3.Distance(from, end) >= LongPart)
        {
            _followed = record with { Parts = 1 };
            _followedEnd = end;
            _followedGoal = to;
            return;
        }

        report(record);
    }

    /// <summary>
    /// Searches on from the end of a long partial path. Tells a way that is only too long for one search
    /// from a goal that cannot be reached. One search per frame, out of the same allowance as the checks.
    /// </summary>
    public void FollowPartialPath(float now)
    {
        if (_followed is null || _checksLeft <= 0 || _checkedThisFrame)
        {
            return;
        }

        _checksLeft--;
        _checkedThisFrame = true;
        Vector3 end = _followedEnd;
        bool any = NavMesh.CalculatePath(_followedEnd, _followedGoal, NavMesh.AllAreas, _path);
        bool reached = any && _path.status == NavMeshPathStatus.PathComplete;
        if (any && _path.status == NavMeshPathStatus.PathPartial)
        {
            var corners = _path.corners;
            end = corners.Length > 0 ? corners[corners.Length - 1] : end;
        }

        bool further = Vector3.Distance(end, _followedEnd) >= SamePlace;
        _followed = _followed with { Parts = _followed.Parts + (reached || further ? 1 : 0), Reached = reached };
        _followedEnd = end;
        if (reached || !further || _followed.Parts >= MaxParts)
        {
            Followed[reached] = Followed.GetValueOrDefault(reached) + 1;
            report(_followed with { Time = now });
            _followed = null;
        }
    }

    private static bool IsOnMesh(Vector3 point) =>
        NavMesh.SamplePosition(point, out _, OnMeshDistance, NavMesh.AllAreas);
}
