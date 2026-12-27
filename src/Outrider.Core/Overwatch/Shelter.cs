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
/// <param name="Courage">0 for the most careful bot, 1 for the boldest.</param>
/// <param name="Exposed">Seconds under fire or just hit without a break; 0 when neither.</param>
/// <param name="Health">0 to 1.</param>
/// <param name="ThreatDistance">To where the bot believes its target is.</param>
public readonly record struct Danger(
    float Courage,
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
/// <param name="LongestRecovery">Measured: first aid takes 6 s per wound with 5 s between two, surgery 33 s.</param>
/// <param name="UselessPause">Wait after a retreat that found nothing to reload or treat, so that the bot does not run off for nothing again.</param>
/// <param name="SlowDistance">A bot that got less far than this after <paramref name="SlowAfter"/> seconds is only a target, so it fights instead.</param>
/// <param name="HideTime">A bot that just arrived still has to duck, and the game keeps an enemy "visible" for a moment.</param>
/// <param name="FoundPause">Wait before a bot whose shelter was found tries another one.</param>
/// <param name="RetreatGain">A retreat must end at least this much further from the threat. The way counts most: bots that ran 20 to 40 m were shot or seen on the way.</param>
public sealed record ShelterSettings(
    float Reaction = 0.3f,
    float ReactionSpread = 0.5f,
    float TooClose = 10,
    float Bold = 0.7f,
    float LowHealth = 0.3f,
    float LowHealthSpread = 0.35f,
    float CoverRange = 20,
    float RetreatRange = 28,
    float RetreatShortest = 3,
    float RetreatGain = 0,
    float LongestRun = 12,
    float LongestRecovery = 90,
    float SlowAfter = 3.5f,
    float SlowDistance = 5,
    float CoverNearest = 2,
    float CoverPause = 15,
    float RetreatPause = 60,
    float UselessPause = 240,
    float HideTime = 3,
    float FoundPause = 15);

public enum HealStep
{
    /// <summary>Nothing left that the bot can treat.</summary>
    Done,

    /// <summary>First aid is needed, but the game does not allow it yet.</summary>
    Wait,
    FirstAid,
    Surgery,
}

public static class HealRules
{
    /// <summary>
    /// First aid goes first, one wound at a time. Surgery takes half a minute, in which a bleeding bot loses more than it gains.
    /// </summary>
    /// <param name="wounds">A wound or bleeding that the bot has first aid for.</param>
    /// <param name="ready">The game's pause between two first aids is over.</param>
    /// <param name="surgery">A destroyed body part that the bot has a kit for.</param>
    public static HealStep Next(bool wounds, bool ready, bool surgery) =>
        wounds ? ready ? HealStep.FirstAid : HealStep.Wait
        : surgery ? HealStep.Surgery
        : HealStep.Done;
}

/// <summary>When a calm bot stops to treat itself.</summary>
public static class TendRules
{
    public const float CheckEvery = 3;

    /// <summary>First aid takes 6 s per wound with 5 s between two, surgery 33 s.</summary>
    public const float Longest = 240;

    /// <summary>Looting and trips wait this long for a treatment that is due.</summary>
    public const float OthersWait = CheckEvery + 2;
    private const float PauseAfterSuccess = 20;
    private const float PauseAfterFailure = 90;
    private const float LongestPause = 600;
    private const float QuietFor = 5;

    /// <summary>Somebody else interrupted, so the treatment itself did not fail. A bot that then waits long bleeds to death.</summary>
    /// <param name="useless">Times in a row, this one included, that nothing helped.</param>
    public static float PauseAfter(string ended, bool helped, int useless = 1) =>
        ended is "met an enemy" or "hit" or "no longer requested" || ended.StartsWith("native ", StringComparison.Ordinal) ? CheckEvery
        : helped ? PauseAfterSuccess
        : Math.Min(PauseAfterFailure * MathF.Pow(2, Math.Clamp(useless - 1, 0, 4)), LongestPause);

    /// <summary>The fight is over: before anything else, the bot treats its wounds.</summary>
    public static bool IsQuiet(float sinceHit, float sinceEnemy) => sinceHit >= QuietFor && sinceEnemy >= QuietFor;
}

/// <summary>Finds bots whose treatment does not end by itself.</summary>
public sealed class StuckWatch(float patience)
{
    /// <summary>A normal cancel needs a moment, because the bot puts the medicine away first.</summary>
    public const float CancelPatience = 2;

    /// <summary>Measured: every first aid that worked took 5.7 to 6.0 s.</summary>
    public const float FirstAidPatience = 9;

    /// <summary>Measured: the longest surgery that worked took 35 s. One that hung took 281 s.</summary>
    public const float SurgeryPatience = 50;
    private readonly Dictionary<int, float> _since = [];

    /// <returns>True when it is time to end the treatment. Starts counting again afterwards.</returns>
    public bool IsStuck(int bot, bool running, float now)
    {
        if (!running)
        {
            _since.Remove(bot);
            return false;
        }

        if (!_since.TryGetValue(bot, out float since))
        {
            _since.Add(bot, now);
            return false;
        }

        if (now - since < patience)
        {
            return false;
        }

        _since.Remove(bot);
        return true;
    }

    public void Remove(int bot) => _since.Remove(bot);
}

public static class ShelterRules
{
    /// <summary>Already going to or using cover, or doing something that is more urgent.</summary>
    private static readonly string[] NoCover = ["cover", "run", "grenade", "gas", "stationary", "melee", "axe", "dogFight"];
    private static readonly string[] NoRetreat = ["runAway", "runToCover", "runGas", "grenade", "stationary", "melee", "axe", "heal"];

    public static ShelterKind Choose(in Danger danger, ShelterSettings settings)
    {
        float boldness = danger.Courage;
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

        return way < settings.RetreatShortest || way > settings.RetreatRange || gain < settings.RetreatGain ? null : way - (gain * 0.4f);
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

    /// <returns>Why the shelter is worth nothing any more, or null.</returns>
    public string? Exposure(float now, bool enemyVisible, float sinceHit) =>
        !Arrived ? null
        : enemyVisible && now - _arrived >= settings.HideTime ? "found by the enemy"
        : sinceHit < Math.Min(0.5f, now - _arrived) ? "hit in shelter"
        : null;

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
