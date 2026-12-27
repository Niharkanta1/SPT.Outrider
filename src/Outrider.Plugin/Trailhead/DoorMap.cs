using EFT.Interactive;
using Outrider.Core;
using UnityEngine;

namespace Outrider.Plugin;

/// <summary>The doors the game's own navigation knows. Positions are read once; a door's state is read on demand.</summary>
internal sealed class DoorMap
{
    private const int ReadPerSecond = 50;
    private readonly BotDoorsController? _source = UnityEngine.Object.FindAnyObjectByType<BotDoorsController>();
    private readonly List<KnownDoor> _doors = [];
    private int _next;

    public IReadOnlyList<KnownDoor> Doors => _doors;

    /// <summary>Reads the list in parts, so that no frame has to read a whole map.</summary>
    public void EverySecond()
    {
        var links = _source == null ? null : _source._navMeshDoorLinks;
        int end = Math.Min(links?.Count ?? 0, _next + ReadPerSecond);
        for (; _next < end; _next++)
        {
            NavMeshDoorLink link = links![_next];
            if (link != null && link.Door is { } door && door != null)
            {
                _doors.Add(new KnownDoor(door, link.Close1, link.Close2_Normal));
            }
        }
    }

    public KnownDoor? Nearest(Vector3 point, float maxDistance, out float distance)
    {
        KnownDoor? nearest = null;
        float best = maxDistance * maxDistance;
        foreach (KnownDoor door in _doors)
        {
            float squared = (door.Middle - point).sqrMagnitude;
            if (squared <= best)
            {
                best = squared;
                nearest = door;
            }
        }

        distance = nearest is null ? 0 : MathF.Sqrt(best);
        return nearest;
    }
}

internal sealed class KnownDoor(Door door, Vector3 hingeSide, Vector3 handleSide)
{
    /// <summary>The game measures the points about this far above the floor. Its own floor height is not filled in.</summary>
    private const float PointHeight = 1;
    private const float SameFloor = 2;

    private readonly float _x = (hingeSide.x + handleSide.x) / 2;
    private readonly float _z = (hingeSide.z + handleSide.z) / 2;
    private readonly float _floor = hingeSide.y - PointHeight;

    /// <summary>Middle of the closed door, at floor height.</summary>
    public Vector3 Middle { get; } = new((hingeSide.x + handleSide.x) / 2, hingeSide.y - PointHeight, (hingeSide.z + handleSide.z) / 2);

    /// <summary>Horizontal direction through the doorway.</summary>
    public Vector3 Through { get; } = Vector3.Cross(handleSide - hingeSide, Vector3.up).normalized;

    /// <summary>Horizontal distance to the middle, or infinite from another floor.</summary>
    public float DistanceTo(Vector3 point)
    {
        // Plain numbers, because Unity's vector operators can be native calls and this runs thousands of times a second.
        float x = point.x - _x;
        float z = point.z - _z;
        return MathF.Abs(point.y - _floor) > SameFloor ? float.PositiveInfinity : MathF.Sqrt((x * x) + (z * z));
    }

    /// <summary>Everything that may explain why a door does not open. For notes only.</summary>
    public string Details() => door == null ? "gone" : string.Create(System.Globalization.CultureInfo.InvariantCulture,
        $"at {Middle.x:F1}, {Middle.y:F1}, {Middle.z:F1}, {door.DoorState}, angle {door.CurrentAngle:F0} (open {door.OpenAngle:F0}, closed {door.CloseAngle:F0}), operatable {door.Operatable}, key '{door.KeyId}', breach {door.CanBeBreached}, blocks {(door.Collider is { } body && body != null ? body.enabled.ToString() : "unknown")}");

    /// <summary>For example "Shut" or "Locked"; "Gone" when the game removed the door.</summary>
    public string State() => door == null ? "Gone" : door.DoorState.ToString();
}
