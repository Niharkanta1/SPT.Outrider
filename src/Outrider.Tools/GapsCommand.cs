using System.Globalization;
using Outrider.Core;
using Outrider.Core.Recording;

namespace Outrider.Tools;

/// <summary>Lists, per map, the places that bots asked for and that no path search reached.</summary>
internal static class GapsCommand
{
    private const float SamePlace = 3;

    /// <summary>The plugin searches on from partial paths of at least this length, so shorter ones are already conclusive.</summary>
    private const float FollowedLength = 40;

    private static readonly Version FirstUseful = new(0, 4, 1);

    public static int Run(IReadOnlyList<string> files)
    {
        var maps = new SortedDictionary<string, (int Recordings, List<Place> Places)>();
        int tooOld = 0;
        foreach (string file in files)
        {
            List<BlackboxRecord> records = RecordingFile.Load(file);
            var header = (HeaderRecord)records[0];
            if (!Version.TryParse(header.Version, out Version? version) || version < FirstUseful)
            {
                tooOld++;
                continue;
            }

            (int count, List<Place> places) = maps.GetValueOrDefault(header.Map, (0, []));
            maps[header.Map] = (count + 1, places);
            foreach (PathFailRecord path in records.OfType<PathFailRecord>())
            {
                Add(places, path, file);
            }
        }

        if (tooOld > 0)
        {
            Console.WriteLine($"Skipped {tooOld} recording(s) older than {FirstUseful}, which cannot tell a long way from a gap.");
        }

        foreach ((string map, (int count, List<Place> places)) in maps)
        {
            Console.WriteLine();
            Console.WriteLine($"## {map}: {count} recording(s)");
            Console.WriteLine();
            Console.WriteLine("| Goal | Failed | Reached | Raids | Nearest end | Short by, m | Of that, up or down, m | Door there |");
            Console.WriteLine("|---|---:|---:|---:|---|---:|---:|---|");
            foreach (Place place in places.Where(place => place.Failed > 0).OrderByDescending(place => place.Failed))
            {
                Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                    $"| {Text(place.Goal)} | {place.Failed} | {place.Reached} | {place.Files.Count} | {Text(place.End)} | {place.ShortBy:F0} | {place.Goal.Y - place.End.Y:F0} | {place.Door} |"));
            }
        }

        return 0;
    }

    private static void Add(List<Place> places, PathFailRecord path, string file)
    {
        if (path.End is not { } end || (path.Parts == 0 && path.From.DistanceTo(end) >= FollowedLength))
        {
            return;
        }

        Place? place = places.FirstOrDefault(known => known.Goal.DistanceTo(path.To) <= SamePlace);
        if (place is null)
        {
            places.Add(place = new Place(path.To));
        }

        if (path.Reached)
        {
            place.Reached++;
            return;
        }

        place.Failed++;
        place.Files.Add(file);
        if (path.ShortBy < place.ShortBy)
        {
            place.ShortBy = path.ShortBy;
            place.End = end;
            place.Door = path.Door;
        }
    }

    private static string Text(Vec3 at) => string.Create(CultureInfo.InvariantCulture, $"{at.X:F0}, {at.Y:F0}, {at.Z:F0}");

    private sealed class Place(Vec3 goal)
    {
        public Vec3 Goal { get; } = goal;

        public int Failed { get; set; }

        public int Reached { get; set; }

        public HashSet<string> Files { get; } = [];

        public Vec3 End { get; set; }

        public float ShortBy { get; set; } = float.MaxValue;

        public string? Door { get; set; }
    }
}
