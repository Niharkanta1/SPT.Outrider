namespace Outrider.Core;

/// <summary>Everything a decision may use about one bot. Copied once from the game, then never read again.</summary>
/// <param name="PlayerDistance">Metres to the nearest living human, used only to choose the update rate.</param>
/// <param name="NativeLayer">The behaviour the game is running, or was running when the bot was taken over.</param>
/// <param name="NativeWish">While held: the behaviour the game would run now.</param>
public readonly record struct BotSnapshot(
    float Time,
    int BotId,
    Vec3 Position,
    float PlayerDistance,
    bool HasEnemy,
    bool EnemyVisible,
    bool UnderFire,
    bool Moving,
    bool Protected,
    string? NativeLayer,
    int NativePriority,
    string? NativeDecision,
    string? NativeWish,
    int NativeWishPriority)
{
    /// <summary>Stands for "no human in the raid".</summary>
    public const float NoPlayer = 99999;

    /// <summary>
    /// Rounds numbers to what a recording keeps, so a replay sees exactly what the engine saw.
    /// </summary>
    public BotSnapshot Rounded() => this with
    {
        Time = Round(Time),
        PlayerDistance = float.IsFinite(PlayerDistance) ? Math.Min(Round(PlayerDistance), NoPlayer) : NoPlayer,
        Position = new Vec3(Round(Position.X), Round(Position.Y), Round(Position.Z)),
    };

    private static float Round(float value) => MathF.Round(value, 2);
}
