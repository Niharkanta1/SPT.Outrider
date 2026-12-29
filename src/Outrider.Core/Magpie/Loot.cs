namespace Outrider.Core;

/// <param name="Farthest">Bodies further away are left alone.</param>
/// <param name="Memory">After this many seconds the bot no longer cares about its kill.</param>
/// <param name="LongestSearch">The game normally needs 10 to 40 s for a body.</param>
/// <param name="FarthestPrize">The same as <paramref name="Farthest"/> for a PMC that the bot killed, whose gear is worth a walk.</param>
/// <param name="HealthNeeded">Badly hurt bots have other worries.</param>
public sealed record LootSettings(
    float Farthest = 60,
    float Memory = 180,
    float LongestSearch = 75,
    float LongestWalk = 90,
    float HealthNeeded = 0.35f,
    float RetryAfter = 15,
    int MostTries = 3,
    float SeesBodyWithin = 30,
    float FarthestPrize = 120,
    float PrizeMemory = 420,
    float PrizeRetryAfter = 4);

/// <summary>What a bot knows about somebody it killed, and about itself.</summary>
/// <param name="Age">Seconds since the kill.</param>
/// <param name="Calm">Seconds without an enemy.</param>
/// <param name="Prize">A PMC that the bot killed itself.</param>
public readonly record struct KillView(float Age, float Calm, float Distance, float Health, bool BodyFree, int Tries, bool Prize = false);

public static class LootRules
{
    /// <summary>Native actions that loot, rest or heal already.</summary>
    private static readonly string[] Busy = ["deadBody", "goToLootPointNode", "heal", "reload", "eat", "drink", "grenade", "run"];

    public static bool IsBusy(string? decision) =>
        decision is not null && Busy.Any(word => decision.Contains(word, StringComparison.OrdinalIgnoreCase));

    /// <summary>Reckless bots go at once, careful ones first watch whether somebody else is there. 5 to 20 s, plus up to 5 s by chance.</summary>
    /// <param name="dice">0 to 1.</param>
    public static float Wait(Personality who, float dice) => who.IsReckless ? 1 + (dice * 2) : 20 - (who.Aggression * 0.15f) + (dice * 5);

    /// <summary>Its own kill: the bot knows who lies there and looks around only for a moment. 2 to 13 s.</summary>
    public static float WaitAtKill(Personality who, float dice) => who.IsReckless ? 1 + (dice * 2) : 10 - (who.Aggression * 0.08f) + (dice * 3);

    public static float Memory(bool prize, LootSettings settings) => prize ? settings.PrizeMemory : settings.Memory;

    /// <summary>Whether the bot can still get there. If not, the next body has its turn.</summary>
    public static bool IsPossible(in KillView kill, LootSettings settings) =>
        kill.Age <= Memory(kill.Prize, settings)
        && kill.Distance <= (kill.Prize ? settings.FarthestPrize : settings.Farthest)
        && kill.BodyFree
        && kill.Tries < settings.MostTries;

    /// <summary>
    /// A PMC with a prize close by does not walk on to its next errand. Not for ever: something may keep it from the body.
    /// </summary>
    public static bool HoldsErrand(in KillView kill, float wait, LootSettings settings) =>
        kill.Prize && kill.Calm <= wait + LongestHold && kill.Health >= settings.HealthNeeded && IsPossible(kill, settings);

    private const float LongestHold = 45;

    /// <summary>Whether a bot cares about a body that somebody else left there. Reckless ones always do.</summary>
    public static bool WantsToCheck(Personality who, bool scav, float dice) => who.IsReckless || dice < (scav ? 0.3f : 0.5f);

    public static bool ShouldGo(in KillView kill, float wait, LootSettings settings) =>
        kill.Calm >= wait && kill.Health >= settings.HealthNeeded && IsPossible(kill, settings);
}
