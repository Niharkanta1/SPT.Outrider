using Outrider.Core;
using SPTarkov.Server.Core.Models.Spt.Mod;

namespace Outrider.Server;

public sealed record ModMetadata : IModMetadata
{
    public string ModGuid { get; init; } = ModInfo.Guid;

    public string Name { get; init; } = ModInfo.Name;

    public string Author { get; init; } = "DeadW0lf";

    public List<string>? Contributors { get; init; }

    public SemanticVersioning.Version Version { get; init; } = new(ModInfo.Version);

    public SemanticVersioning.Range SptVersion { get; init; } = new("~5.0.0");

    public List<string>? Incompatibilities { get; init; }

    public Dictionary<string, SemanticVersioning.Range>? ModDependencies { get; init; }

    public string? Url { get; init; } = "https://github.com/Niharkanta1/SPT.Outrider";

    public string License { get; init; } = "See repository";

    public bool HasPrepatcher { get; init; }
}
