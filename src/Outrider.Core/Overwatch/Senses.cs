namespace Outrider.Core;

/// <summary>What a bot wears that helps its eyes and ears.</summary>
/// <param name="Zoom">Strongest magnification on the weapon in use; 1 for iron sights and red dots.</param>
public readonly record struct SenseGear(bool Headset, float Zoom)
{
    public static readonly SenseGear None = new(false, 1);
}

/// <summary>
/// Hearing and sight range beyond the skill level. The game gives guards of a boss the poor ears of a PMC and ignores scopes and headsets.
/// </summary>
/// <param name="Hearing">Percent of the extra hearing below; 0 leaves the game's own.</param>
/// <param name="Scopes">Percent of the extra sight with a scope.</param>
public sealed record SenseSettings(int Hearing = 100, int Scopes = 100);

public static class SenseRules
{
    private const float Scav = 1.4f;
    private const float Pmc = 1.5f;
    private const float Headset = 1.35f;

    /// <summary>The game's hearing value that every boss, guard, cultist, raider and rogue has at least. Measured: guards 0.85, a boss 4.8.</summary>
    private const float Elite = 2;

    /// <summary>Extra hearing stops here. Bots that the game itself gives more keep it.</summary>
    private const float Ceiling = 2.5f;

    /// <summary>Largest gain in sight range, however strong the scope.</summary>
    private const float FarthestSight = 1.8f;

    /// <param name="own">The game's hearing value of this bot, before Outrider changes anything.</param>
    /// <returns>Times the bot's hearing; never below 1.</returns>
    public static float Hearing(BotGroup group, bool elite, bool headset, float own, SenseSettings settings)
    {
        if (own <= 0 || own >= Ceiling)
        {
            return 1;
        }

        float wanted = elite ? Math.Max(own, Elite)
            : group == BotGroup.Scav ? own * Scav
            : group == BotGroup.Pmc ? own * Pmc * (headset ? Headset : 1)
            : own;
        return Share(Math.Min(wanted, Ceiling) / own, settings.Hearing);
    }

    /// <returns>Times the bot's sight range; 1 up to a magnification of 1.5.</returns>
    public static float Sight(BotGroup group, bool elite, float zoom, SenseSettings settings) =>
        group != BotGroup.Pmc || elite || zoom < 1.5f || float.IsNaN(zoom) ? 1
            : Share(Math.Min(1 + (0.25f * MathF.Log2(zoom)), FarthestSight), settings.Scopes);

    private static float Share(float factor, int percent) => Math.Max(1, 1 + ((factor - 1) * percent / 100f));
}
