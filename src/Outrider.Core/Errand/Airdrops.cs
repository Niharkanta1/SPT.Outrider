namespace Outrider.Core;

/// <summary>Everybody sees an airdrop come down. The PMCs closest to it set out, a few groups at most, so that they meet there.</summary>
public static class AirdropRules
{
    /// <summary>Groups or single PMCs that go to one airdrop.</summary>
    public const int Groups = 2;

    /// <summary>Whoever is farther away has better things to do.</summary>
    public const float Within = 600;

    /// <summary>Seconds after the landing in which PMCs that become free may still set out.</summary>
    private const float Interest = 300;

    /// <param name="heading">Groups on their way or there now.</param>
    /// <param name="visits">Groups that were there.</param>
    /// <returns>How many more groups may set out.</returns>
    public static int Wanted(float sinceLanding, int heading, int visits, bool gone) =>
        gone || sinceLanding > Interest ? 0 : Math.Max(0, Groups - heading - visits);
}
