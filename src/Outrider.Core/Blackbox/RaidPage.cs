using System.Text.Json;
using System.Text.RegularExpressions;
using Outrider.Core.Recording;

namespace Outrider.Core;

/// <summary>A folder with one folder of pictures for each map.</summary>
/// <param name="Link">The same folder as the page reaches it.</param>
public sealed record MapFolder(string Path, string Link);

/// <summary>Makes the web pages: one raid, and the list of all raids.</summary>
public static partial class RaidPage
{
    private const string Placeholder = "__REPORT_DATA__";
    private const float PointDistance = 1;
    private const float PointSeconds = 5;

    private enum State
    {
        Native,
        Combat,
        Outrider,
    }

    /// <param name="photos">Photos of the maps, made in the game.</param>
    /// <param name="ready">Realistic maps that come with the mod; they go before photos of the same.</param>
    /// <param name="paper">The same maps as drawn sheets, which the reader can choose instead.</param>
    /// <param name="home">Link to the list of raids, or null when there is none.</param>
    /// <param name="other">Link to the same raid in the 3D replay, or null when that mod is missing.</param>
    public static string Make(List<BlackboxRecord> records, MapFolder photos, MapFolder ready, MapFolder paper, string? home, string? other = null)
    {
        string map = ((HeaderRecord)records[0]).Map;
        MapPicture? real = Join(FindPicture(map, ready), FindPicture(map, photos));
        MapPicture? sheets = FindPicture(map, paper);
        return Fill("raid.html", Build(records, real ?? sheets) with { Paper = real is null || sheets is null ? null : sheets.Before(real), Home = home, Other = other });
    }

    private static MapPicture? Join(MapPicture? first, MapPicture? then) => first is not null && then is not null ? first.Before(then) : first ?? then;

    /// <param name="mayDelete">False hides everything that deletes.</param>
    /// <param name="other">Link to the raids of the 3D replay, or null when that mod is missing.</param>
    /// <param name="maps">Folders with pictures of the maps; the first that has one is used.</param>
    public static string MakeList(IReadOnlyList<RaidEntry> raids, bool mayDelete, string? other = null, params MapFolder[] maps)
    {
        var pictures = new Dictionary<string, string>();
        foreach (string map in raids.Select(raid => raid.Map).Distinct())
        {
            if (maps.Select(folder => FindPicture(map, folder)?.Images.FirstOrDefault()?.File).FirstOrDefault(file => file is not null) is { } picture)
            {
                pictures[map] = picture;
            }
        }

        return Fill("raids.html", new { Raids = raids, MayDelete = mayDelete, Other = other, Pictures = pictures });
    }

    private static string Fill(string page, object data)
    {
        using Stream stream = typeof(RaidPage).Assembly.GetManifestResourceStream(page)!;
        using var reader = new StreamReader(stream);

        // The serializer escapes angle brackets, so recorded text cannot end the script block.
        return reader.ReadToEnd().Replace(Placeholder, JsonSerializer.Serialize(data, RecordJson.Options));
    }

    private static MapPicture? FindPicture(string map, MapFolder from)
    {
        string folder = Path.Combine(from.Path, MapPicture.Folder(map));
        string file = Path.Combine(folder, MapPicture.FileName);
        try
        {
            return File.Exists(file) && JsonSerializer.Deserialize<MapPicture>(File.ReadAllText(file), RecordJson.Options) is { } picture
                ? picture with { Images = [.. picture.Images.Where(image => File.Exists(Path.Combine(folder, image.File))).Select(image => image with { File = $"{from.Link}/{MapPicture.Folder(map)}/{image.File}" })] }
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    [GeneratedRegex(@"\(player (\d+)\)")]
    private static partial Regex KillerNumber();

    private static ReportData Build(List<BlackboxRecord> records, MapPicture? picture)
    {
        var players = new SortedDictionary<int, PlayerRow>();
        var squads = new List<SquadRecord>();
        var places = new List<PlaceRecord>();
        var areas = new List<AreaRecord>();
        var shots = new List<ShotRecord>();
        var kills = new List<Kill>();
        var marks = new List<Mark>();
        var bodies = new Dictionary<int, int>();
        var bots = new SortedDictionary<int, BotRow>();
        var perf = new List<PerfRecord>();
        var tiers = new int[4];
        float end = 0;
        foreach (BlackboxRecord record in records)
        {
            end = Math.Max(end, record.Time);
            switch (record)
            {
                case SpawnRecord spawn:
                    if (spawn.Body != 0)
                    {
                        bodies[spawn.Body] = spawn.Bot;
                    }

                    bots[spawn.Bot] = new BotRow(spawn.Bot, spawn.Type, spawn.Protected, spawn.Time, spawn.Name);
                    break;
                case DecisionRecord decision when bots.TryGetValue(decision.In.BotId, out BotRow? bot):
                    bot.Add(decision);
                    break;
                case CharacterRecord character when bots.TryGetValue(character.Bot, out BotRow? bot):
                    bot.Character = character;
                    break;
                case ProfileRecord profile when bots.TryGetValue(profile.Bot, out BotRow? bot):
                    bot.Profile = profile;
                    break;
                case LeaseRecord lease when bots.TryGetValue(lease.Bot, out BotRow? bot):
                    bot.Leave(lease);
                    break;
                case BotEndRecord gone when bots.TryGetValue(gone.Bot, out BotRow? bot):
                    bot.End = gone.Time;
                    bot.Fate = gone.Cause is null ? gone.Reason : $"{gone.Reason}: {gone.Cause}";
                    if (gone.Reason == "died")
                    {
                        Match killer = KillerNumber().Match(gone.Cause ?? "");
                        kills.Add(new Kill(gone.Time, gone.Bot, killer.Success ? int.Parse(killer.Groups[1].Value) : 0, KillerNumber().Replace(gone.Cause ?? "", "").Replace(" ,", ",")));
                    }

                    break;
                case PlayerRecord player:
                    if (!players.TryGetValue(player.Player, out PlayerRow? row))
                    {
                        players[player.Player] = row = new PlayerRow(player.You, player.Name);
                    }

                    row.Points.AddRange([player.Time, player.Position.X, player.Position.Z, player.Position.Y]);
                    break;
                case SquadRecord squad:
                    squads.Add(squad);
                    break;
                case ShotRecord shot:
                    shots.Add(shot);
                    break;
                case AreaRecord area:
                    areas.Add(area);
                    break;
                case PlaceRecord place:
                    places.Add(place);
                    break;
                case LootRecord loot when loot.Took:
                    marks.Add(new Mark(loot.Time, loot.Bot, "loot", $"took loot from a {loot.Kind}"));
                    break;
                case TreatmentRecord treatment:
                    marks.Add(new Mark(treatment.Time, treatment.Bot, "heal", $"{treatment.Kind}, {treatment.Part}{(treatment.Helped ? "" : ", without effect")}"));
                    break;
                case FirstShotRecord first:
                    marks.Add(new Mark(first.Time, first.Bot, "shot", "first shot at a new enemy"));
                    break;
                case PerfRecord sample:
                    perf.Add(sample);
                    tiers[0] += sample.High;
                    tiers[1] += sample.Medium;
                    tiers[2] += sample.Low;
                    tiers[3] += sample.Dormant;
                    break;
            }
        }

        // Until here a kill names the body that did it.
        List<int> people = [.. players.Keys];
        for (int i = 0; i < kills.Count; i++)
        {
            int body = kills[i].By;
            kills[i] = kills[i] with { By = body != 0 ? Who(body, bodies, people) : people.Count == 1 && kills[i].Cause.Contains(" by a human", StringComparison.Ordinal) ? -1 : 0 };
        }

        foreach (BotRow bot in bots.Values.Where(bot => bot.Fate is null))
        {
            bot.End = end;
            bot.Fate = "alive at the end";
        }

        return new ReportData((HeaderRecord)records[0], end, records.OfType<EndRecord>().LastOrDefault()?.Reason ?? "not closed",
            [.. bots.Values], ProblemFinder.Find(records), perf, tiers, Replay.Run(records).Differences.Count,
            picture, [.. players.Values], squads, places, areas, kills, marks, ListShots(shots, bodies, people));
    }

    /// <summary>People have the numbers -1, -2 and so on, as on the page; 0 is nobody known.</summary>
    private static int Who(int body, Dictionary<int, int> bodies, List<int> people) =>
        people.IndexOf(body) is >= 0 and var person ? -1 - person : bodies.GetValueOrDefault(body);

    /// <summary>Time, shooter, X, Z, direction and reach, one after another.</summary>
    private static List<float> ListShots(List<ShotRecord> shots, Dictionary<int, int> bodies, List<int> players)
    {
        var list = new List<float>();
        foreach (ShotRecord shot in shots)
        {
            int shooter = Who(shot.Body, bodies, players);
            if (shooter != 0)
            {
                list.AddRange([shot.Time, shooter, shot.Position.X, shot.Position.Z, shot.Yaw, shot.Reach]);
            }
        }

        return list;
    }

    /// <param name="By">Who did it, or 0 when that is not known. Persons are below zero.</param>
    private sealed record Kill(float Time, int Bot, int By, string Cause);

    private sealed record Mark(float Time, int Bot, string Kind, string Text);

    private sealed record PlayerRow(bool You, string? Name)
    {
        /// <summary>Time, X, Z and height, one after another.</summary>
        public List<float> Points { get; } = [];
    }

    private sealed record ReportData(
        HeaderRecord Raid, float End, string EndReason, List<BotRow> Bots, List<Problem> Problems, List<PerfRecord> Perf,
        int[] Tiers, int ReplayDifferences, MapPicture? Picture, List<PlayerRow> Players, List<SquadRecord> Squads,
        List<PlaceRecord> Places, List<AreaRecord> Areas, List<Kill> Kills, List<Mark> Marks, List<float> Shots, string? Home = null, MapPicture? Paper = null, string? Other = null);

    private sealed class BotRow(int id, string type, bool isProtected, float start, string? name)
    {
        private Vec3 _lastPosition;
        private string? _lastText;

        public int Id => id;

        public string Type => type;

        public string? Name => name;

        public string Kind { get; } = BotKinds.Of(type).ToString();

        public bool Protected => isProtected;

        public float Start => start;

        public float End { get; set; }

        public string? Fate { get; set; }

        /// <summary>Its personality and skill; null when no module changes bots.</summary>
        public CharacterRecord? Character { get; set; }

        /// <summary>Null in recordings before 0.34.0.</summary>
        public ProfileRecord? Profile { get; set; }

        public int Leases { get; private set; }

        public float Distance { get; private set; }

        /// <summary>Time, X, Z, height, state and index into <see cref="Texts"/>, one after another.</summary>
        public List<float> Points { get; } = [];

        public List<string> Texts { get; } = [];

        public void Add(DecisionRecord decision)
        {
            BotSnapshot bot = decision.In;
            Leases += decision.Change is LeaseChange.Grant or LeaseChange.Transfer ? 1 : 0;
            bool held = decision.Owner is not null && decision.Change != LeaseChange.Release;
            State state = held ? State.Outrider : bot.HasEnemy ? State.Combat : State.Native;
            string text = held ? $"{decision.Owner}: {decision.Reason}" : $"{bot.NativeLayer ?? "no behaviour"} / {bot.NativeDecision ?? "none"}";
            float moved = Points.Count == 0 ? 0 : bot.Position.DistanceTo(_lastPosition);
            if (Points.Count > 0 && _lastText == text && Points[^2] == (float)state && moved < PointDistance && bot.Time - Points[^6] < PointSeconds)
            {
                return;
            }

            Distance += moved;
            Append(bot.Time, bot.Position, state, text);
        }

        public void Leave(LeaseRecord lease)
        {
            if (Points.Count > 0)
            {
                Append(lease.Time, _lastPosition, State.Native, $"{lease.Owner} finished: {lease.Reason}");
            }
        }

        private void Append(float time, Vec3 position, State state, string text)
        {
            int index = Texts.IndexOf(text);
            if (index < 0)
            {
                index = Texts.Count;
                Texts.Add(text);
            }

            Points.AddRange([time, position.X, position.Z, position.Y, (float)state, index]);
            _lastPosition = position;
            _lastText = text;
        }
    }
}
