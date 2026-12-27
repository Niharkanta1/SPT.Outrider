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
    private const int MostLootPlaces = 60;
    private const int HotLootPlaces = 6;
    private const float OverlookRadius = 120;
    private const float OverlookHeight = 5;
    private const int OverlookTries = 6;
    private const float ViewDistance = 60;

    /// <summary>Searches the whole scene, so call it only while the raid loads.</summary>
    /// <param name="ids">Which task ids belong to which place.</param>
    public static List<ErrandPlace> Find(Dictionary<string, ErrandPlace> ids, CoverMap covers)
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
                places.Add(new ErrandPlace(places.Count, zone.NameZone ?? "zone", BotHandle.ToCore(ground.position)) { Kind = PlaceKind.Zone, Hot = zone.CanSpawnBoss });
            }
        }

        AddOverlooks(places, covers);

        return places;
    }

    /// <summary>
    /// Loot that the game itself has grouped, the richest first. An area's own list of points stays empty in the released game,
    /// so never ask for their number: that fails with a native error.
    /// </summary>
    /// <param name="first">Number of the first new place.</param>
    public static List<(ErrandPlace Place, AILootPointsCluster Cluster)> FindLoot(AICoversData? map, int first)
    {
        var found = new List<(ErrandPlace, AILootPointsCluster)>();
        var all = new List<AILootPointsCluster>();
        var clusters = map?.Patrols?.LootPointClusters;
        for (int i = 0; i < (clusters?.Count ?? 0); i++)
        {
            if (clusters![i] is { Looted: false } cluster)
            {
                all.Add(cluster);
            }
        }

        foreach (AILootPointsCluster cluster in all.OrderByDescending(cluster => cluster.EvaluatedCostRuntime))
        {
            if (found.Count >= MostLootPlaces)
            {
                break;
            }

            if (NavMesh.SamplePosition(cluster.CenterPosition, out NavMeshHit ground, SampleRadius, NavMesh.AllAreas))
            {
                // From 1.6 for the richest down to 0.6 for the poorest.
                float weight = 1.6f - (found.Count / (float)MostLootPlaces);
                found.Add((new ErrandPlace(first + found.Count, $"loot {cluster.ClusterId}", BotHandle.ToCore(ground.position))
                {
                    Kind = PlaceKind.Loot, Weight = weight, Hot = found.Count < HotLootPlaces,
                }, cluster));
            }
        }

        return found;
    }

    /// <summary>For every area the highest cover place that can be reached and has a wide view.</summary>
    private static void AddOverlooks(List<ErrandPlace> places, CoverMap covers)
    {
        var near = new List<int>();
        var path = new NavMeshPath();
        foreach (ErrandPlace zone in places.Where(place => place.Kind == PlaceKind.Zone).ToArray())
        {
            covers.Near(zone.Position, OverlookRadius, near);
            if (near.Count == 0)
            {
                continue;
            }

            float usual = near.Select(place => covers.PositionOf(place).Y).Order().ElementAt(near.Count / 2);
            foreach (Vec3 spot in near.Select(covers.PositionOf).Where(spot => spot.Y >= usual + OverlookHeight).OrderByDescending(spot => spot.Y).Take(OverlookTries))
            {
                Vector3 place = BotHandle.ToUnity(spot);
                if (places.All(other => other.Kind != PlaceKind.Overlook || other.Position.DistanceTo(spot) > OverlookRadius / 2)
                    && HasWideView(place) && NavMesh.SamplePosition(place, out NavMeshHit ground, 1.5f, NavMesh.AllAreas)
                    && NavMesh.CalculatePath(BotHandle.ToUnity(zone.Position), ground.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete)
                {
                    places.Add(new ErrandPlace(places.Count, $"high place at {zone.Name}", BotHandle.ToCore(ground.position)) { Kind = PlaceKind.Overlook });
                    break;
                }
            }
        }
    }

    private static bool HasWideView(Vector3 place)
    {
        int free = 0;
        for (int i = 0; i < 8; i++)
        {
            Vector3 direction = Quaternion.Euler(5, i * 45, 0) * Vector3.forward;
            free += Physics.Raycast(place + (Vector3.up * 1.2f), direction, ViewDistance, LayersMaskController.HighPolyWithTerrainMask.value) ? 0 : 1;
        }

        return free >= 3;
    }

    /// <summary>Items for tasks that lie on this map, if the player needs them.</summary>
    public static List<(string Name, Vec3 Position)> FindTaskItems(HashSet<string> templates)
    {
        var found = new List<(string, Vec3)>();
        if (templates.Count == 0 || Comfort.Common.Singleton<GameWorld>.Instance.QuestItemsList is not { } items)
        {
            return found;
        }

        foreach (LootItem item in items)
        {
            if (item != null && item.TemplateId is { } template && templates.Contains(template)
                && NavMesh.SamplePosition(item.transform.position, out NavMeshHit ground, SampleRadius, NavMesh.AllAreas))
            {
                found.Add(($"task item {template}", BotHandle.ToCore(ground.position)));
            }
        }

        return found;
    }

    /// <param name="Places">Ids of places where the player still has something to do.</param>
    /// <param name="Items">Ids of the kinds of items that the player still has to find.</param>
    public sealed record TaskNeeds(HashSet<string> Places, HashSet<string> Items);

    /// <summary>Only tasks that were accepted.</summary>
    public static TaskNeeds ReadTasks(Player player)
    {
        var ids = new TaskNeeds([], []);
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
    public static IEnumerable<T> All<T>()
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

    private static void AddIds(Condition condition, TaskNeeds needs, int depth)
    {
        if (condition.TryCast<ConditionZone>() is { } zone)
        {
            AddAll(zone.zoneIds, needs.Places);
        }
        else if (condition.TryCast<ConditionInZone>() is { } inside)
        {
            AddAll(inside.zoneIds, needs.Places);
        }
        else if (condition.TryCast<ConditionVisitPlace>() is { target: { Length: > 0 } target })
        {
            needs.Places.Add(target);
        }
        else if (condition.TryCast<ConditionFindItem>() is { } item)
        {
            AddAll(item.target, needs.Items);
        }
        else if (depth < 3 && condition.TryCast<ConditionCounterCreator>()?.Conditions is { } parts)
        {
            for (int i = 0; i < parts.Count; i++)
            {
                if (parts[i] is { } part)
                {
                    AddIds(part, needs, depth + 1);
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
