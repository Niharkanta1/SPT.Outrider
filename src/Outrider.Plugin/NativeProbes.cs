using System.Diagnostics;
using BepInEx.Logging;
using Unity.Collections;
using UnityEngine;
using UnityEngine.AI;

namespace Outrider.Plugin;

/// <summary>
/// Checks engine calls we want later. A broken native call can crash the process, so each step is
/// logged before it runs and the last logged step identifies the culprit.
/// </summary>
internal static class NativeProbes
{
    private const int RayCount = 64;
    private const float RayLength = 50f;

    public static List<string> Run(Vector3 origin, ManualLogSource log)
    {
        var results = new List<string>();
        Step("NavMesh.Raycast", () =>
        {
            bool blocked = NavMesh.Raycast(origin, origin + (Vector3.forward * RayLength), out _, NavMesh.AllAreas);
            return $"returned {blocked}";
        });
        Step("NavMesh add and remove", () =>
        {
            NavMeshDataInstance instance = NavMesh.AddNavMeshData(new NavMeshData());
            bool valid = instance.valid;
            NavMesh.RemoveNavMeshData(instance);
            return $"instance valid: {valid}";
        });
        // The first run includes one-time setup, so only the second is reported.
        Step("64 single raycasts", () =>
        {
            TimeSingle(origin);
            return TimeSingle(origin);
        });
        Step("64 batched raycasts", () =>
        {
            TimeBatch(origin);
            return TimeBatch(origin);
        });
        return results;

        void Step(string name, Func<string> probe)
        {
            log.LogWarning($"[Probe] Starting {name}.");
            string result;
            try
            {
                result = probe();
            }
            catch (Exception error)
            {
                result = $"failed: {error.GetType().Name}: {error.Message}";
            }

            log.LogWarning($"[Probe] {name}: {result}");
            results.Add($"{name}: {result}");
        }
    }

    private static string TimeSingle(Vector3 origin)
    {
        Vector3 eye = origin + Vector3.up;
        int hits = 0;
        long start = Stopwatch.GetTimestamp();
        for (int i = 0; i < RayCount; i++)
        {
            hits += Physics.Raycast(eye, Direction(i), RayLength) ? 1 : 0;
        }

        return $"{Stopwatch.GetElapsedTime(start).TotalMicroseconds:F0} us, {hits} hits";
    }

    private static string TimeBatch(Vector3 origin)
    {
        Vector3 eye = origin + Vector3.up;
        var commands = new NativeArray<RaycastCommand>(RayCount, Allocator.TempJob, NativeArrayOptions.ClearMemory);
        var results = new NativeArray<RaycastHit>(RayCount, Allocator.TempJob, NativeArrayOptions.ClearMemory);
        try
        {
            long start = Stopwatch.GetTimestamp();
            for (int i = 0; i < RayCount; i++)
            {
                commands[i] = new RaycastCommand(eye, Direction(i), QueryParameters.Default, RayLength);
            }

            double fill = Stopwatch.GetElapsedTime(start).TotalMicroseconds;
            RaycastCommand.ScheduleBatch(commands, results, 8).Complete();
            double total = Stopwatch.GetElapsedTime(start).TotalMicroseconds;
            int hits = 0;
            for (int i = 0; i < RayCount; i++)
            {
                hits += results[i].distance > 0 ? 1 : 0;
            }

            return $"{total:F0} us including {fill:F0} us to fill, {hits} hits";
        }
        finally
        {
            commands.Dispose();
            results.Dispose();
        }
    }

    private static Vector3 Direction(int index)
    {
        float angle = index * Mathf.PI * 2 / RayCount;
        return new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
    }
}
