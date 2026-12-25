using System.Text.Json.Serialization;

namespace Outrider.Core;

/// <summary>Numbers that change decisions. Stored in every recording so a replay can use the same ones.</summary>
/// <remarks>Recordings leave out zeros, so numbers that may be zero are marked to be written always.</remarks>
public sealed record EngineSettings
{
    /// <summary>Metres to the nearest human within which a fighting bot gets the highest update rate.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public float HighDistance { get; init; } = 150;

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public float MediumDistance { get; init; } = 200;

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public float LowDistance { get; init; } = 400;

    /// <summary>A bot must be this much farther than a limit before it drops to a slower tier.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public float TierMargin { get; init; } = 15;

    public float HighInterval { get; init; } = 0.2f;

    public float MediumInterval { get; init; } = 0.5f;

    public float LowInterval { get; init; } = 1.5f;

    public float DormantInterval { get; init; } = 5;

    /// <summary>Held bots are always checked this often, because the native brain is paused.</summary>
    public float HeldInterval { get; init; } = 0.1f;

    public float IntervalFor(BotTier tier, bool held) => held ? HeldInterval : tier switch
    {
        BotTier.High => HighInterval,
        BotTier.Medium => MediumInterval,
        BotTier.Low => LowInterval,
        _ => DormantInterval,
    };
}
