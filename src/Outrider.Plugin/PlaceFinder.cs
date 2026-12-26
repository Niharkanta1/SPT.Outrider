using EFT;
using EFT.Interactive;
using EFT.Quests;
using Outrider.Core;
using UnityEngine;
using UnityEngine.AI;

namespace Outrider.Plugin;

/// <summary>Reads places that the map already has: areas where the game puts bots, and places that belong to tasks.</summary>
internal static class PlaceFinder
{
    private const float SampleRadius = 4;

    /// <summary>Task places this close together are one destination.</summary>
    private const float Together = 20;

    /// <summary>Searches the whole scene, so call it only while the raid loads.</summary>
    /// <param name="ids">Which task ids belong to which place.</param>
    public static List<ErrandPlace> Find(Dictionary<string, ErrandPlace> ids)
    {
        var places = new List<ErrandPlace>();
        foreach (TriggerWithId trigger in All<TriggerWithId>())
        {
            if (trigger == null || trigger.Id is not { Length: > 0 } id || ids.ContainsKey(id)
                || (trigger.TryCast<QuestTrigger>() is null && trigger.TryCast<PlaceItemTrigger>() is null)
                || !NavMesh.SamplePosition(trigger.transform.position, out NavMeshHit ground, SampleRadius, NavMesh.AllAreas))
            {
                continue;
            }

            Vec3 position = BotHandle.ToCore(ground.position);
            ErrandPlace? place = places.Find(other => other.Position.DistanceTo(position) < Together);
            if (place is null)
            {
                places.Add(place = new ErrandPlace(places.Count, id, position) { Kind = PlaceKind.Task });
            }

            ids.Add(id, place);
        }

        foreach (BotZone zone in All<BotZone>())
        {
            if (zone != null && !zone.SnipeZone
                && NavMesh.SamplePosition(zone.CenterOfSpawnPoints, out NavMeshHit ground, SampleRadius * 3, NavMesh.AllAreas))
            {
                places.Add(new ErrandPlace(places.Count, zone.NameZone ?? "zone", BotHandle.ToCore(ground.position)) { Kind = PlaceKind.Zone });
            }
        }

        return places;
    }

    /// <summary>Ids of places where this player still has something to do. Only tasks that were accepted.</summary>
    public static HashSet<string> TaskIds(Player player)
    {
        var ids = new HashSet<string>();
        if (player.QuestController?.Quests is not { } quests)
        {
            return ids;
        }

        for (int i = 0; i < quests.Count; i++)
        {
            Quest quest = quests[i];
            if (quest is null || quest.QuestStatus != EQuestStatus.Started || quest.ProgressCheckers is not { } checkers)
            {
                continue;
            }

            foreach (var pair in checkers)
            {
                if (pair.Key is { } condition && !quest.CompletedConditions.Contains(condition))
                {
                    AddIds(condition, ids, 0);
                }
            }
        }

        return ids;
    }

    /// <summary>The generic search of Unity may be missing from the compiled game, so this uses the plain one.</summary>
    private static IEnumerable<T> All<T>()
        where T : UnityEngine.Object
    {
        foreach (UnityEngine.Object found in UnityEngine.Object.FindObjectsByType(Il2CppInterop.Runtime.Il2CppType.Of<T>(), FindObjectsSortMode.None))
        {
            if (found != null && found.TryCast<T>() is { } item)
            {
                yield return item;
            }
        }
    }

    private static void AddIds(Condition condition, HashSet<string> ids, int depth)
    {
        if (condition.TryCast<ConditionZone>() is { } zone)
        {
            AddAll(zone.zoneIds, ids);
        }
        else if (condition.TryCast<ConditionInZone>() is { } inside)
        {
            AddAll(inside.zoneIds, ids);
        }
        else if (condition.TryCast<ConditionVisitPlace>() is { target: { Length: > 0 } target })
        {
            ids.Add(target);
        }
        else if (depth < 3 && condition.TryCast<ConditionCounterCreator>()?.Conditions is { } parts)
        {
            for (int i = 0; i < parts.Count; i++)
            {
                if (parts[i] is { } part)
                {
                    AddIds(part, ids, depth + 1);
                }
            }
        }
    }

    private static void AddAll(Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStringArray? source, HashSet<string> ids)
    {
        for (int i = 0; i < (source?.Length ?? 0); i++)
        {
            if (source![i] is { Length: > 0 } id)
            {
                ids.Add(id);
            }
        }
    }
}
