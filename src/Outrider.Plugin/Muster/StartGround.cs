using Outrider.Core;
using UnityEngine;
using UnityEngine.AI;

namespace Outrider.Plugin;

/// <summary>
/// Finds the ground next to every start of PMC players from which a bot can walk into the map. At the edge there is often none at the
/// start itself. Looks at one start per call, because path searches cost time.
/// </summary>
internal sealed class StartGround(BotWaves waves, DangerMap dangers, Action<string> note)
{
    private const float SampleRadius = 5;
    private const float WayAtLeast = 60;
    private const int MostWays = 6;

    /// <summary>A group appears spread over several metres and then looks for cover, so the first try keeps well away from mines.</summary>
    private const float DangerMargin = 20;
    private readonly NavMeshPath _way = new();
    private readonly List<Vec3> _places = [];
    private readonly List<float> _moved = [];
    private Queue<Vec3>? _open;
    private int _starts;

    public IReadOnlyList<Vec3> Places => _places;

    public bool Ready => _open is { Count: 0 };

    public void Step()
    {
        if (Ready || waves.Ordinary.Areas.Count == 0)
        {
            return;
        }

        if (_open is null)
        {
            _open = new Queue<Vec3>(waves.Starts.Areas.Select(area => area[0]));
            _starts = _open.Count;
            return;
        }

        Vec3 start = _open.Dequeue();
        if (Find(start) is { } ground)
        {
            _places.Add(ground);
            _moved.Add(ground.DistanceTo(start));
        }

        if (Ready)
        {
            note(FormattableString.Invariant($"Muster: bots can start at {_places.Count} of {_starts} starts of players, on average {(_moved.Count == 0 ? 0 : _moved.Average()):F0} m from them, {(_moved.Count == 0 ? 0 : _moved.Max()):F0} m at most"));
        }
    }

    private Vec3? Find(Vec3 start)
    {
        Vec3? goal = null;
        foreach (Vec3 other in waves.Ordinary.Areas.SelectMany(points => points))
        {
            float distance = other.DistanceTo(start);
            goal = distance >= WayAtLeast && (goal is not { } best || distance < best.DistanceTo(start)) ? other : goal;
        }

        if (goal is not { } end || !NavMesh.SamplePosition(BotHandle.ToUnity(end), out NavMeshHit to, SampleRadius, NavMesh.AllAreas))
        {
            return null;
        }

        return Find(start, to.position, DangerMargin) ?? Find(start, to.position, DangerMap.WalkMargin);
    }

    private Vec3? Find(Vec3 start, Vector3 end, float margin)
    {
        int ways = 0;
        foreach (Vec3 point in StartRules.Around(start))
        {
            if (!NavMesh.SamplePosition(BotHandle.ToUnity(point), out NavMeshHit ground, SampleRadius, NavMesh.AllAreas)
                || dangers.IsNear(BotHandle.ToCore(ground.position), margin))
            {
                continue;
            }

            if (NavMesh.CalculatePath(ground.position, end, NavMesh.AllAreas, _way) && _way.corners is { Length: > 0 } corners
                && MusterPlaces.LeadsOut(_way.status == NavMeshPathStatus.PathComplete, Vector3.Distance(ground.position, corners[corners.Length - 1])))
            {
                return BotHandle.ToCore(ground.position);
            }

            if (++ways >= MostWays)
            {
                return null;
            }
        }

        return null;
    }
}
