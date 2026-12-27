namespace Outrider.Core;

/// <summary>A bot with a clear line of fire to its enemy.</summary>
/// <param name="ClearFor">Seconds since the line became clear.</param>
/// <param name="SinceShot">Seconds since the bot last pulled the trigger.</param>
/// <param name="Courage">0 to 1.</param>
public readonly record struct ShotChance(float ClearFor, float SinceShot, bool UnderFire, float Courage, string? Decision);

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

    /// <summary>Native actions that never shoot.</summary>
    private static readonly string[] Idle =
        ["holdPosition", "goToEnemy", "goToCoverPoint", "goToCoverPointTactical", "goToPoint", "goToPointTactical", "search", "standBy", "followerPatrol", "simplePatrol", "peaceLook"];

    public static bool ShouldShoot(in ShotChance chance, float reactionTime)
    {
        if (chance.ClearFor < reactionTime || chance.SinceShot < Quiet || chance.Decision is not { } decision)
        {
            return false;
        }

        // Under fire, or for a timid bot, cover comes first.
        bool runs = decision is "runToCover" or "runToCoverZigZag";
        return runs ? !chance.UnderFire && chance.Courage >= RunsAnyway : Array.IndexOf(Idle, decision) >= 0;
    }
}
