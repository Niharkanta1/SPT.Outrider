using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Outrider.Core;

namespace Outrider.Server;

public enum HeadlessLevel
{
    Average,
    Highest,
}

public sealed record ServerSettings(
    LoadoutPreset Preset = LoadoutPreset.Fair, bool Scavs = true, bool PmcLevels = true, double BossChancePercent = 40, bool LargerPmcGroups = true, HeadlessLevel HeadlessLevel = HeadlessLevel.Average,
    int LeastMagazines = 3, bool LooseAmmo = true, double SecondGunPercent = 10, List<LevelBand>? PmcLevelBands = null, bool TraderGear = true, int SilencersFromLevel = 20, Dictionary<string, MapStart>? Maps = null,
    bool OpenTerminal = false)
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true, AllowTrailingCommas = true, ReadCommentHandling = JsonCommentHandling.Skip, Converters = { new JsonStringEnumConverter() },
    };

    private static readonly JsonSerializerOptions Written = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, Converters = { new JsonStringEnumConverter() } };

    /// <exception cref="JsonException">The file is not valid.</exception>
    public static ServerSettings Read(string file) => File.Exists(file) ? Parse(File.ReadAllText(file)) : new();

    /// <exception cref="JsonException">The text is not valid.</exception>
    public static ServerSettings Parse(string text) => JsonSerializer.Deserialize<ServerSettings>(text, Options) ?? new();

    /// <summary>All settings with their names in the file, defaults filled in.</summary>
    public JsonObject ToJson() => JsonSerializer.SerializeToNode(new
    {
        Preset, Scavs, PmcLevels, PmcLevelBands = PmcLevelBands is { Count: > 0 } bands ? bands : LevelBand.Defaults, TraderGear, SilencersFromLevel, LeastMagazines, LooseAmmo, SecondGunPercent,
        Maps = (Maps ?? MapStarts.Defaults).ToDictionary(map => map.Key, map => new { Pmcs = new[] { map.Value.FewestPmcs, map.Value.MostPmcs }, map.Value.StartScavs, Bosses = map.Value.Bosses ?? [] }),
        BossChancePercent, LargerPmcGroups, HeadlessLevel, OpenTerminal,
    }, Written)!.AsObject();

    /// <returns>What is wrong with values from outside, or null.</returns>
    public string? Fault()
    {
        static bool Part(double percent) => percent is >= 0 and <= 100;
        if (!Enum.IsDefined(Preset) || !Enum.IsDefined(HeadlessLevel) || !Part(BossChancePercent) || SecondGunPercent is not (>= -1 and <= 100) || LeastMagazines is < 0 or > 10 || SilencersFromLevel is < 1 or > 100)
        {
            return "A value is outside its range.";
        }

        if (PmcLevelBands is { } bands && (bands.Count == 0 || bands.Any(band => band is null || !Part(band.Percent) || band.From > band.To || band.From < -100 || band.To > 100) || Math.Abs(bands.Sum(band => band.Percent) - 100) > 0.01))
        {
            return "The ranges of PMC levels do not fit. Together they must be 100 percent.";
        }

        return Maps?.FirstOrDefault(map => map.Value is not { Pmcs: { Length: 2 } pmcs, StartScavs: >= 0 and <= 30, Bosses: { } bosses } || pmcs[0] < 0 || pmcs[0] > pmcs[1] || pmcs[1] > 30 || !bosses.Values.All(Part)) is { Key: { } wrong }
            ? $"The start on {wrong} does not fit." : null;
    }
}
