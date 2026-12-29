using EFT.Ballistics;
using UnityEngine;

namespace Outrider.Plugin;

/// <summary>What stands between two points. Glass hides nobody and stops hardly any bullet.</summary>
internal static class Walls
{
    /// <summary>A pane has two sides, and a door may have two panes.</summary>
    private const int MostPanes = 4;
    private const float Step = 0.05f;

    /// <summary>True when something that cannot be looked through stands between the points.</summary>
    public static bool Block(Vector3 from, Vector3 to)
    {
        int mask = LayersMaskController.HighPolyWithTerrainMask.value;
        Vector3 way = (to - from).normalized;
        for (int pane = 0; pane < MostPanes; pane++)
        {
            if (!Physics.Linecast(from, to, out RaycastHit hit, mask))
            {
                return false;
            }

            if (Material(hit) is not (MaterialType.Glass or MaterialType.GlassShattered))
            {
                return true;
            }

            from = hit.point + (way * Step);
            if (Vector3.Dot(to - from, way) <= 0)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>For the recording: the first thing in the way, with its layer and material, or null.</summary>
    public static string? Describe(Vector3 from, Vector3 to) =>
        Physics.Linecast(from, to, out RaycastHit hit, LayersMaskController.HighPolyWithTerrainMask.value) && hit.collider is { } thing && thing != null
            ? $"{thing.name}, {LayerMask.LayerToName(thing.gameObject.layer)}, {Material(hit)?.ToString() ?? "no material"}{(Block(from, to) ? "" : ", see-through")}"
            : null;

    private static MaterialType? Material(RaycastHit hit) =>
        hit.collider is { } thing && thing != null && thing.GetComponent<BallisticCollider>() is { } surface && surface != null ? surface.TypeOfMaterial : null;
}
