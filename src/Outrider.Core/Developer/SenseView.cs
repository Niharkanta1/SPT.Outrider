using System.Globalization;
using System.Text;

namespace Outrider.Core;

/// <summary>How well a bot is aware of the person at this machine.</summary>
public enum Awareness
{
    None,

    /// <summary>It remembers them, but neither sees nor senses them now.</summary>
    Knows,

    /// <summary>The game counts them as noticed without a line of sight, for example because its group sees them.</summary>
    Senses,

    Sees,
}

/// <param name="Sight">Metres in the present light and weather.</param>
/// <param name="Hearing">The bot's own hearing value.</param>
/// <param name="GunFactor">What the game multiplies the range of gunshots with.</param>
/// <param name="NearView">Within this distance the bot also notices what is behind it; 0 when it does not.</param>
public readonly record struct SenseState(float Sight, float Hearing, float GunFactor, float NearView, Awareness You, float LostFor);

/// <summary>What the debug view shows about one bot.</summary>
public sealed record SenseCard(
    int Bot, string Type, float Distance, SenseState Senses, float? StepPower, float? ShotPower, float? HeardAgo, string Doing, float Health);

/// <summary>Ranges and words of the debug view of senses. The formulas are those of the game.</summary>
public static class SenseView
{
    /// <summary>Metres within which the bot hears a sound of this loudness. Walls make no difference to the game here.</summary>
    public static float HearingRange(SenseState senses, float power, bool gunshot) =>
        Math.Max(0, senses.Hearing * power * (gunshot ? senses.GunFactor : 1));

    public static string Describe(SenseCard card)
    {
        SenseState senses = card.Senses;
        var text = new StringBuilder();
        text.Append(CultureInfo.InvariantCulture, $"{card.Bot} {card.Type}  {card.Distance:F0} m  health {card.Health * 100:F0} %\n");
        text.Append(senses.You switch
        {
            Awareness.Sees => "SEES YOU",
            Awareness.Senses => "senses you",
            Awareness.Knows => string.Create(CultureInfo.InvariantCulture, $"remembers you, {senses.LostFor:F0} s"),
            _ => "does not know you",
        });
        if (card.HeardAgo is { } ago)
        {
            text.Append(CultureInfo.InvariantCulture, $", heard you {ago:F0} s ago");
        }

        text.Append(CultureInfo.InvariantCulture, $"\n{card.Doing}\nsees {senses.Sight:F0} m");
        if (card.StepPower is { } step)
        {
            text.Append(CultureInfo.InvariantCulture, $", hears your step {HearingRange(senses, step, false):F0} m");
        }

        if (card.ShotPower is { } shot)
        {
            text.Append(CultureInfo.InvariantCulture, $", your shot {HearingRange(senses, shot, true):F0} m");
        }

        return text.ToString();
    }
}
