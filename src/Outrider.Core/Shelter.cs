namespace Outrider.Core;

public enum ShelterKind
{
    None,

    /// <summary>Get out of the line of fire, then let the game fight on from there.</summary>
    Cover,

    /// <summary>Badly hurt: break contact, then reload and heal.</summary>
    Retreat,
}

/// <summary>What a bot knows about its own trouble.</summary>
/// <param name="Exposed">Seconds under fire or just hit without a break; 0 when neither.</param>
/// <param name="Health">0 to 1.</param>
/// <param name="ThreatDistance">To where the bot believes its target is.</param>
public readonly record struct Danger(
    int Bot,
    float Exposed,
    bool JustHit,
    float Health,
    bool InCover,
    bool Moving,
    bool EnemyVisible,
    float ThreatDistance,
    string? Decision);

/// <param name="Reaction">Shortest time before a bot reacts. Each bot adds its share of <paramref name="ReactionSpread"/>.</param>
/// <param name="TooClose">Turning your back on somebody this near is worse than fighting.</param>
/// <param name="Bold">Bots above this share of boldness stand and fight until they are really hit.</param>
/// <param name="LowHealth">Boldest bots retreat below this; careful ones earlier, by up to <paramref name="LowHealthSpread"/>.</param>
/// <param name="LongestRecovery">Surgery alone can take over 20 s.</param>
/// <param name="SlowDistance">A bot that got less far than this after <paramref name="SlowAfter"/> seconds is only a target, so it fights instead.</param>
/// <param name="RetreatGain">A retreat must end at least this much further from the threat.</param>
public sealed record ShelterSettings(
    float Reaction = 0.3f,
    float ReactionSpread = 0.5f,
    float TooClose = 10,
    float Bold = 0.7f,
    float LowHealth = 0.35f,
    float LowHealthSpread = 0.2f,
    float CoverRange = 20,
    float RetreatRange = 40,
    float RetreatShortest = 12,
    float RetreatGain = 8,
    float LongestRun = 12,
    float LongestRecovery = 45,
    float SlowAfter = 2.5f,
    float SlowDistance = 5,
    float CoverNearest = 2,
    float CoverPause = 15,
    float RetreatPause = 60);

public static class ShelterRules
{
    /// <summary>Already going to or using cover, or doing something that is more urgent.</summary>
    private static readonly string[] NoCover = ["cover", "run", "grenade", "gas", "stationary", "melee", "axe", "dogFight"];
    private static readonly string[] NoRetreat = ["runAway", "runToCover", "runGas", "grenade", "stationary", "melee", "axe", "heal"];

    /// <summary>0 for the most careful bot, 1 for the boldest. Fixed for each bot.</summary>
    public static float Boldness(int bot)
    {
        const float goldenRatio = 0.618034f;
        return bot * goldenRatio % 1;
    }

    public static ShelterKind Choose(in Danger danger, ShelterSettings settings)
    {
        float boldness = Boldness(danger.Bot);
        if (danger.ThreatDistance < settings.TooClose)
        {
            return ShelterKind.None;
        }

        float limit = settings.LowHealth + ((1 - boldness) * settings.LowHealthSpread);
        if (danger.Health < limit && (danger.Exposed > 0 || danger.EnemyVisible) && !IsAny(danger.Decision, NoRetreat))
        {
            return ShelterKind.Retreat;
        }

        // Shooting on the move is how the game's better bots fight, so that is left alone.
        bool fightsMoving = danger.Moving && IsAny(danger.Decision, ["attackMoving"]);
        bool reacts = danger.Exposed >= settings.Reaction + (boldness * settings.ReactionSpread);
        bool standsFirm = boldness > settings.Bold && !danger.JustHit;
        return reacts && !danger.InCover && !fightsMoving && !standsFirm && !IsAny(danger.Decision, NoCover)
            ? ShelterKind.Cover
            : ShelterKind.None;
    }

    /// <summary>
    /// How good a place is by distance and direction alone; lower is better, null is useless.
    /// Whether it really hides the bot is the game's own, slower check, so only the best places get it.
    /// </summary>
    public static float? Score(ShelterKind kind, Vec3 bot, Vec3 threat, Vec3 place, ShelterSettings settings)
    {
        float way = bot.DistanceTo(place);
        float gain = threat.DistanceTo(place) - threat.DistanceTo(bot);
        if (kind == ShelterKind.Cover)
        {
            // Running towards the threat is worth it only for a very near place.
            return way < settings.CoverNearest || way > settings.CoverRange || gain < -way * 0.5f ? null : way - (gain * 0.3f);
        }

        return way < settings.RetreatShortest || way > settings.RetreatRange || gain < settings.RetreatGain ? null : way - gain;
    }

    private static bool IsAny(string? decision, string[] words) =>
        decision is not null && words.Any(word => decision.Contains(word, StringComparison.OrdinalIgnoreCase));
}

public enum ShelterOrder
{
    Run,

    /// <summary>Reload and heal.</summary>
    Recover,
    Finished,
}

/// <summary>One run to shelter and, after a retreat, the recovery there. Contains no game calls.</summary>
public sealed class ShelterPlan(ShelterKind kind, float time, ShelterSettings settings)
{
    private float _arrived = -1;

    public bool Arrived => _arrived >= 0;

    public string Outcome { get; private set; } = "";

    /// <param name="moved">Metres from where the run began.</param>
    /// <param name="left">Metres to the shelter.</param>
    /// <param name="recovered">Nothing is left to reload or heal.</param>
    public ShelterOrder Tick(float now, JourneyResult trip, float moved, float left, bool recovered)
    {
        if (Outcome.Length > 0)
        {
            return ShelterOrder.Finished;
        }

        if (!Arrived)
        {
            if (trip == JourneyResult.Pending)
            {
                bool slow = now - time >= settings.SlowAfter && moved < settings.SlowDistance && left > settings.SlowDistance;
                return slow ? Finish("too slow")
                    : now - time < settings.LongestRun ? ShelterOrder.Run
                    : Finish("took too long");
            }

            if (trip != JourneyResult.Arrived)
            {
                return Finish("no way there");
            }

            _arrived = now;
            return kind == ShelterKind.Cover ? Finish("reached cover") : ShelterOrder.Recover;
        }

        return recovered ? Finish("recovered")
            : now - _arrived >= settings.LongestRecovery ? Finish("recovery took too long")
            : ShelterOrder.Recover;
    }

    private ShelterOrder Finish(string outcome)
    {
        Outcome = outcome;
        return ShelterOrder.Finished;
    }
}
