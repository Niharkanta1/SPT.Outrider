namespace Outrider.Core;

/// <summary>Groups of bots as people know them, for the raid page. How bots fight does not depend on it.</summary>
public enum BotKind
{
    Usec,
    Bear,
    Boss,
    Guard,
    Cultist,
    Raider,
    Scav,
    Special,
}

public static class BotKinds
{
    /// <param name="type">The game's own name of the type, such as followerBully.</param>
    public static BotKind Of(string type) => type switch
    {
        "pmcUSEC" => BotKind.Usec,
        "pmcBEAR" => BotKind.Bear,

        // The Goons are three bosses, although the game calls two of them followers.
        "followerBigPipe" or "followerBirdEye" or "peacefullZryachiyEvent" or "ravangeZryachiyEvent" => BotKind.Boss,
        "bossBoarSniper" or "tagillaHelperAgro" => BotKind.Guard,
        "assault" or "assaultGroup" or "cursedAssault" or "crazyAssaultEvent" or "assaultTutorial" or "marksman" => BotKind.Scav,
        _ when type.StartsWith("boss", StringComparison.Ordinal) => BotKind.Boss,
        _ when type.StartsWith("follower", StringComparison.Ordinal) => BotKind.Guard,
        _ when type.StartsWith("sect", StringComparison.Ordinal) => BotKind.Cultist,
        _ when type.StartsWith("pmcBot", StringComparison.Ordinal) || type.StartsWith("exUsec", StringComparison.Ordinal)
            || type.StartsWith("vsRF", StringComparison.Ordinal) || type == "blackDivision" => BotKind.Raider,
        _ => BotKind.Special,
    };
}
