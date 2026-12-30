using Outrider.Core;
using SPTarkov.Server.Core.Models.Spt.Mod;
using SPTarkov.Server.Web;

namespace Outrider.Server;

public sealed record ModMetadata : IModMetadata, IModBlazorMetadata
{
    public string ModGuid { get; init; } = ModInfo.Guid;

    public string Name { get; init; } = ModInfo.Name;

    public string Author { get; init; } = "DeadW0Lf";

    public List<string>? Contributors { get; init; }

    public SemanticVersioning.Version Version { get; init; } = new(ModInfo.Version);

    public SemanticVersioning.Range SptVersion { get; init; } = new("~5.0.0");

    public List<string>? Incompatibilities { get; init; }

    public Dictionary<string, SemanticVersioning.Range>? ModDependencies { get; init; }

    public string? Url { get; init; } = "https://github.com/Niharkanta1/SPT.Outrider";

    public string License { get; init; } = "MIT";

    public bool HasPrepatcher { get; init; }

    public string? WWWRootUrl { get; init; }

    /// <summary>SIC, the control page of the server, shows a card with this link.</summary>
    public string? HomePage { get; init; } = SettingsPage.Root;

    public string? HomePageDescription { get; init; } = "Settings: loadouts, PMC levels, and who is on each map. Export and import presets.";
}
