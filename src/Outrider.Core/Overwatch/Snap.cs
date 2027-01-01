namespace Outrider.Core;

/// <summary>A bot with a clear line of fire to its enemy.</summary>
/// <param name="ClearFor">Seconds since the line became clear.</param>
/// <param name="SinceShot">Seconds since the bot last pulled the trigger.</param>
/// <param name="Courage">0 to 1.</param>
/// <param name="Distance">Metres to the enemy.</param>
public readonly record struct ShotChance(float ClearFor, float SinceShot, bool UnderFire, float Courage, string? Decision, float Distance = 1000);

/// <summary>
/// The game's bots can look straight at an enemy without shooting: its actions for holding a position, walking and running
/// contain no shooting at all. These rules find such moments.
/// </summary>
public static class SnapRules
{
    /// <summary>A bot that shot this recently is fighting already.</summary>
    public const float Quiet = 1;

    /// <summary>Then the game's own combat gets another chance.</summary>
    public const float Longest = 4;

    /// <summary>A short break in the line of fire, such as a tree trunk, does not end it.</summary>
    public const float LostFor = 0.7f;
    public const float Pause = 1;
    public const float PauseAfterFailure = 6;
    private const float RunsAnyway = 0.35f;

    /// <summary>Its bots shoot while they walk, but some walk on in full view for seconds without a shot.</summary>
    private const string Walks = "attackMoving";
    private const float WalkedPast = 0.6f;
    private const float WalkQuiet = 2.5f;

    /// <summary>Behind cover the game leans out before it shoots, which takes a moment. Sometimes it never does.</summary>
    private const string FromCover = "shootFromCover";
    private const float Leaning = 1.2f;

    /// <summary>The game runs up to an enemy in full view without a shot. Far away that is an attack, close by it is suicide.</summary>
    private const string Charges = "runToEnemy";
    private const float ChargesFrom = 30;

    /// <summary>The game runs to a mounted gun, or waits for it, and lets the enemy walk up to it meanwhile (Customs, 2027-01-01).</summary>
    private const string ToMountedGun = "runToStationary";

    /// <summary>Native actions that never shoot.</summary>
    private static readonly string[] Idle =
        ["holdPosition", "goToEnemy", "goToCoverPoint", "goToCoverPointTactical", "goToPoint", "goToPointTactical", "search", "standBy", "followerPatrol", "simplePatrol", "peaceLook"];

    public static bool ShouldShoot(in ShotChance chance, float reactionTime)
    {
        if (chance.ClearFor < reactionTime || chance.SinceShot < Quiet || chance.Decision is not { } decision)
        {
            return false;
        }

        if (decision.StartsWith(Walks, StringComparison.Ordinal))
        {
            return chance.ClearFor >= reactionTime + WalkedPast && chance.SinceShot >= WalkQuiet;
        }

        if (decision == FromCover)
        {
            return chance.ClearFor >= reactionTime + Leaning && chance.SinceShot >= WalkQuiet;
        }

        if (decision.StartsWith(Charges, StringComparison.Ordinal) || decision == ToMountedGun)
        {
            return chance.Distance <= ChargesFrom;
        }

        // Under fire, or for a timid bot, cover comes first.
        bool runs = decision is "runToCover" or "runToCoverZigZag";
        return runs ? !chance.UnderFire && chance.Courage >= RunsAnyway : Array.IndexOf(Idle, decision) >= 0;
    }
}
