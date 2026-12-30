namespace Outrider.Core;

public static class NativeLayers
{
    /// <summary>The game's calm behaviours. Anything else, such as a sound to check, is more important.</summary>
    public static bool IsPatrol(string? layer) => layer is "LootPatrol" or "LootPatrolExtended" or "PatrolAssault" or "PatrolFollower" or "PatrolFollowerExtended";

    /// <summary>The game's behaviours for a bot that heard something but has no enemy. "Simple Target" is what scavs use.</summary>
    public static bool IsNoise(string? layer) => 
        layer is "AdvAssaultTarget" or "AdvAssaultTargetExtended" or "Simple Target" or "Simple Target Extended";

    /// <summary>The game sends a calm squad member to a point, up to 150 m from its leader and for minutes.</summary>
    public static bool IsSent(string? layer) => layer is "PcReq:goToPoint";

    /// <summary>Things a hurt bot can do later: patrolling, looting bodies ("Utility peace"), listening to a noise and going where it is sent.</summary>
    public static bool CanWait(string? layer) => IsPatrol(layer) || IsNoise(layer) || IsSent(layer) || layer is "Utility peace" or "Utility peace Extended";
}

public enum BotGroup
{
    Scav,
    Pmc,
    Raider,
    Other,
}

public static class BotTypes
{
    public static BotGroup GroupOf(string type) => type switch
    {
        "assault" or "assaultGroup" or "cursedAssault" or "crazyAssaultEvent" or "marksman" => BotGroup.Scav,
        "pmcBEAR" or "pmcUSEC" => BotGroup.Pmc,
        "pmcBot" or "exUsec" => BotGroup.Raider,
        _ => BotGroup.Other,
    };

    private static readonly string[] ProtectedPrefixes =
        ["boss", "follower", "sectant", "infected", "shooterBTR", "gifter", "peaceful", "ravangeZryachiy", "marksman"];

    private static readonly string[] ElitePrefixes =
        ["boss", "follower", "sectant", "pmcBot", "exUsec", "blackDivision", "vsRF"];

    /// <summary>Always deadly, whatever the other bots are.</summary>
    public static bool IsElite(string type) =>
        ElitePrefixes.Any(prefix => type.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));

    /// <summary>Bosses and guards whom Outrider helps in the moments when the game lets them run into a gun. Tagilla charges and Zryachiy snipes on purpose.</summary>
    public static bool MayDuel(string type) =>
        (type.StartsWith("boss", StringComparison.OrdinalIgnoreCase) || type.StartsWith("follower", StringComparison.OrdinalIgnoreCase))
        && !type.Contains("Tagilla", StringComparison.OrdinalIgnoreCase) && !type.Contains("Zryachiy", StringComparison.OrdinalIgnoreCase);

    /// <summary>Bots with scripted behaviour stay with the game's own AI.</summary>
    public static bool IsProtected(string type) =>
        ProtectedPrefixes.Any(prefix => type.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
}
