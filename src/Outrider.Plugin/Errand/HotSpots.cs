using System.Text.Json;
using Outrider.Core;
using UnityEngine;
using UnityEngine.AI;

namespace Outrider.Plugin;

/// <summary>The file with the user's hot zones.</summary>
internal static class HotSpots
{
    private static readonly string[] Maps =
        ["bigmap", "factory4_day", "factory4_night", "Interchange", "laboratory", "Lighthouse", "RezervBase", "Sandbox", "Sandbox_high", "Shoreline", "TarkovStreets", "Woods"];

    private static string FilePath => Path.Combine(BepInEx.Paths.ConfigPath, "Outrider.hotzones.json");

    /// <summary>Makes an empty file when there is none, so that it can be edited.</summary>
    public static HotSpotFile Read(Action<string> note)
    {
        try
        {
            if (File.Exists(FilePath))
            {
                return HotSpotFile.Parse(File.ReadAllText(FilePath));
            }

            var file = new HotSpotFile();
            foreach (string map in Maps)
            {
                file.Maps[map] = [];
            }

            File.WriteAllText(FilePath, file.Write());
            return file;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            note($"Errand: hot zones not read: {error.Message}");
            return new HotSpotFile();
        }
    }

    /// <summary>Adds a place to the file. A file that cannot be read is left as it is.</summary>
    public static HotSpot Add(string map, Vec3 place)
    {
        HotSpotFile file = File.Exists(FilePath) ? HotSpotFile.Parse(File.ReadAllText(FilePath)) : new HotSpotFile();
        HotSpot spot = file.Add(map, place);
        File.WriteAllText(FilePath, file.Write());
        return spot;
    }

    /// <returns>Walkable ground at the place. The height may be missing in a file written by hand.</returns>
    public static Vector3? Ground(HotSpot spot)
    {
        if (NavMesh.SamplePosition(new Vector3(spot.X, spot.Y, spot.Z), out NavMeshHit ground, 5, NavMesh.AllAreas))
        {
            return ground.position;
        }

        for (int height = -60; spot.Y == 0 && height <= 200; height += 5)
        {
            if (NavMesh.SamplePosition(new Vector3(spot.X, height, spot.Z), out ground, 5, NavMesh.AllAreas))
            {
                return ground.position;
            }
        }

        return null;
    }
}
