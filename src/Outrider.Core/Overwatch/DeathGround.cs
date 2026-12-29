namespace Outrider.Core;

/// <summary>Remembers where bots just died. Somebody has a line of fire to that place, so it is no cover for the next one.</summary>
public sealed class DeathGround
{
    /// <summary>As near as this, a place stands at the same wall.</summary>
    public const float Around = 3;

    /// <summary>The bots that may run there next.</summary>
    public const float Warns = 60;
    public const float Lasts = 45;
    private readonly List<(Vec3 Place, float Time)> _deaths = [];

    public void Add(Vec3 place, float now)
    {
        _deaths.RemoveAll(death => now - death.Time > Lasts);
        _deaths.Add((place, now));
    }

    public bool IsNear(Vec3 place, float now) => _deaths.Exists(death => now - death.Time <= Lasts && death.Place.DistanceTo(place) <= Around);

    /// <summary>The game's actions in which a bot is on its way to a cover place.</summary>
    public static bool IsOnItsWay(string? decision) =>
        decision is not null && (decision.StartsWith("runToCover", StringComparison.Ordinal) || decision.StartsWith("goToCoverPoint", StringComparison.Ordinal));
}
