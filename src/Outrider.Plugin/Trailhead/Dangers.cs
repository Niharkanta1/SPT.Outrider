using EFT.Interactive;
using Outrider.Core;
using UnityEngine;

namespace Outrider.Plugin;

/// <summary>Reads the map's minefields and sniper zones.</summary>
internal static class Dangers
{
    /// <summary>Searches the whole scene, so call it only while the raid loads.</summary>
    public static DangerMap Read()
    {
        var boxes = new List<DangerBox>();
        foreach (BorderZone zone in PlaceFinder.All<BorderZone>())
        {
            BoxCollider? box = zone.Collider != null ? zone.Collider : zone.GetComponent<BoxCollider>();
            if (box == null)
            {
                continue;
            }

            Transform place = box.transform;
            Vector3 scale = place.lossyScale;
            Vector3 size = box.size;
            boxes.Add(new DangerBox(
                BotHandle.ToCore(place.TransformPoint(box.center)), BotHandle.ToCore(place.right), BotHandle.ToCore(place.up), BotHandle.ToCore(place.forward),
                new Vec3(Mathf.Abs(size.x * scale.x) / 2, Mathf.Abs(size.y * scale.y) / 2, Mathf.Abs(size.z * scale.z) / 2),
                zone.TryCast<SniperFiringZone>() is not null ? "snipers" : "mines"));
        }

        return new DangerMap(boxes);
    }
}
