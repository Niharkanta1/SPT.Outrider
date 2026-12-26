namespace Outrider.Core;

public static class NativeLayers
{
    /// <summary>The game's calm behaviours. Anything else, such as a sound to check, is more important.</summary>
    public static bool IsPatrol(string? layer) => layer is "LootPatrol" or "LootPatrolExtended" or "PatrolAssault";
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

    /// <summary>Bots with scripted behaviour stay with the game's own AI.</summary>
    public static bool IsProtected(string type) =>
        ProtectedPrefixes.Any(prefix => type.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
}
