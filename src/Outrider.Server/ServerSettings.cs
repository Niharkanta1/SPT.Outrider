using System.Text.Json;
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
    List<string>? MoreGameFolders = null, bool DeleteRaidsFromOtherComputers = false, bool OpenTerminal = false)
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true, AllowTrailingCommas = true, ReadCommentHandling = JsonCommentHandling.Skip, Converters = { new JsonStringEnumConverter() },
    };

    /// <exception cref="JsonException">The file is not valid.</exception>
    public static ServerSettings Read(string file) =>
        File.Exists(file) ? JsonSerializer.Deserialize<ServerSettings>(File.ReadAllText(file), Options) ?? new() : new();
}
