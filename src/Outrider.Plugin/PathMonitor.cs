using Outrider.Core.Recording;
using UnityEngine;
using UnityEngine.AI;

namespace Outrider.Plugin;

/// <summary>Counts failed native path requests and checks a few per second to see why they failed.</summary>
internal sealed class PathMonitor(Action<PathFailRecord> report)
{
    private const int ChecksPerSecond = 5;
    private const float OnMeshDistance = 0.5f;
    private readonly NavMeshPath _path = new();
    private int _checksLeft;

    public long Requests { get; private set; }

    public long Failures { get; private set; }

    public void EverySecond() => _checksLeft = ChecksPerSecond;

    public void Found(Vector3 from, Vector3 to, bool found, float time)
    {
        Requests++;
        if (found)
        {
            return;
        }

        Failures++;
        if (_checksLeft <= 0)
        {
            return;
        }

        _checksLeft--;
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

        report(new PathFailRecord(time, BotHandle.ToCore(from), BotHandle.ToCore(to), outcome, shortBy, IsOnMesh(from), IsOnMesh(to)));
    }

    private static bool IsOnMesh(Vector3 point) =>
        NavMesh.SamplePosition(point, out _, OnMeshDistance, NavMesh.AllAreas);
}
