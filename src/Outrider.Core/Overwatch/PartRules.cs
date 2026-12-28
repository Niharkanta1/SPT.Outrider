namespace Outrider.Core;

/// <summary>One body part. The numbers are those of the game: 0 head, 1 chest, 2 stomach, 3 and 4 arms, 5 and 6 legs.</summary>
/// <param name="Health">0 to 1 of what it can have now; surgery lowers that.</param>
public readonly record struct PartHealth(int Part, float Health, bool Destroyed);

/// <summary>
/// Which body part to treat. The game's bots leave out parts above 65 percent and those below 5, which is how every part looks right
/// after surgery. For surgery they always take the first destroyed part, also one that cannot be operated on.
/// </summary>
public static class PartRules
{
    /// <summary>A part above this counts as healed.</summary>
    public const float Healed = 0.95f;

    /// <summary>Hiding from an enemy, only real wounds are worth the time. The game's own limit.</summary>
    public const float WorthHiding = 0.65f;
    private const int Head = 0;
    private const int Chest = 1;
    private const int FirstLeg = 5;
    private const float VitalFirst = 0.5f;

    /// <summary>For first aid: a badly hurt head or chest, then the worst part.</summary>
    /// <param name="canTreat">Asks the game whether the medicine at hand works there.</param>
    public static int? ForFirstAid(IReadOnlyList<PartHealth> parts, float below, Func<int, bool> canTreat) =>
        First(parts.Where(part => !part.Destroyed && part.Health < below)
            .OrderBy(part => part.Part is Head or Chest && part.Health < VitalFirst ? 0 : 1).ThenBy(part => part.Health), canTreat);

    /// <summary>For surgery: legs, then arms, then the stomach.</summary>
    public static int? ForSurgery(IReadOnlyList<PartHealth> parts, Func<int, bool> canTreat) =>
        First(parts.Where(part => part.Destroyed && part.Part > Chest).OrderByDescending(part => part.Part), canTreat);

    /// <summary>A calm bot stops for a wound that somebody would notice, and then treats everything.</summary>
    public static bool IsHurt(IReadOnlyList<PartHealth> parts, float health) =>
        health < Healed || parts.Any(part => part.Part > Chest && part.Destroyed) || parts.Any(part => !part.Destroyed && part.Health < 0.8f);

    /// <summary>On its way out, a bot stops only for what could kill or slow it.</summary>
    public static bool IsBadlyHurt(IReadOnlyList<PartHealth> parts, float health) =>
        health < 0.6f || parts.Any(part => part.Part >= FirstLeg && part.Destroyed);

    private static int? First(IEnumerable<PartHealth> parts, Func<int, bool> canTreat)
    {
        foreach (PartHealth part in parts)
        {
            if (canTreat(part.Part))
            {
                return part.Part;
            }
        }

        return null;
    }
}
