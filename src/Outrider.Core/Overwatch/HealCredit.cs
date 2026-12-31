namespace Outrider.Core;

/// <summary>
/// The game's medicine sometimes does nothing although the bot went through the whole treatment. A bot that spent the time gets what
/// the treatment should have given it, never more.
/// </summary>
public static class CreditRules
{
    /// <summary>Measured: first aid that works takes 5.7 to 6.0 s, surgery 18 to 20 s.</summary>
    private const float WholeFirstAid = 5.5f;
    private const float WholeSurgery = 17;

    /// <summary>Seconds. The health can rise a moment after the end.</summary>
    public const float JudgeAfter = 2;

    /// <summary>Health points of one first aid, at most. The kit pays for them.</summary>
    public const float MostHealth = 60;

    /// <summary>What surgery leaves of the most health that a body part can have.</summary>
    public const float LeftBySurgery = 0.6f;

    /// <summary>A kit that is empty would disappear, which only the game itself may do.</summary>
    public const float LeastInKit = 1;

    /// <summary>The bot went through all of it. One that was hit or stopped early gets nothing.</summary>
    public static bool IsSpent(bool surgery, float lasted) => lasted >= (surgery ? WholeSurgery : WholeFirstAid);

    /// <param name="missing">Health points that the part lacks.</param>
    /// <param name="kit">What is left in the kit.</param>
    public static float Health(float missing, float kit) => Math.Clamp(Math.Min(missing, kit - LeastInKit), 0, MostHealth);
}
