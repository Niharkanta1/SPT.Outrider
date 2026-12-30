using Outrider.Core.Recording;

namespace Outrider.Core;

/// <summary>
/// How far bots hear the steps of a player. The game lets chance decide between a short and a long distance and forgets slow steps,
/// so somebody could walk up to a calm bot from behind.
/// </summary>
public static class FootstepRules
{
    /// <summary>Seconds between two looks at the speed of the players.</summary>
    public const float Interval = 0.5f;

    /// <summary>Seconds after which the same bot is told again.</summary>
    public const float Again = 3;

    /// <summary>The same for a bot that has an enemy but lost sight of it.</summary>
    public const float AgainInFight = 1.5f;

    /// <summary>Metres per second below which somebody stands or only turns.</summary>
    private const float Still = 0.15f;

    /// <summary>Faster than anybody runs: put somewhere else, falling or in a vehicle.</summary>
    private const float Fastest = 9;
    private const float Quietest = 6;
    private const float PerSpeed = 8;
    private const float Loudest = 45;
    private const float Muffled = 0.6f;
    private const float OtherFloor = 2.5f;

    /// <summary>The hearing value of a scav, which counts as normal ears.</summary>
    private const float NormalEars = 1.6f;

    /// <summary>No bot hears steps from farther away.</summary>
    public const float Farthest = Loudest * 1.5f;

    /// <summary>Metres for normal ears without a wall between: about 10 when creeping, 28 when walking, 45 when sprinting.</summary>
    public static float Reach(float speed) => speed is < Still or > Fastest || float.IsNaN(speed) ? 0 : Math.Min(Loudest, Quietest + (PerSpeed * speed));

    /// <param name="ears">The bot's hearing value in the game.</param>
    public static bool Hears(Vec3 bot, Vec3 steps, float speed, float ears, bool wall) =>
        bot.DistanceTo(steps) <= Reach(speed) * Math.Clamp(ears / NormalEars, 0.6f, 1.5f)
            * (wall ? Muffled : 1) * (Math.Abs(bot.Y - steps.Y) > OtherFloor ? Muffled : 1);
}

/// <summary>Steps that a bot heard while it had an enemy it could not see.</summary>
/// <param name="Enemy">The game's number of whoever walked there.</param>
/// <param name="Walk">Metres per second.</param>
public readonly record struct HeardSteps(int Enemy, Vec3 Place, float Time, Vec3 Walk = default);

/// <summary>A bot that lost its enemy goes after the steps it hears instead of holding its position on old news.</summary>
public static class PursuitRules
{
    /// <summary>Seconds in which steps make a bot set off.</summary>
    public const float FreshFor = 12;
    private const float Farthest = 70;

    /// <summary>Steps this young tell where somebody is right now, in seconds.</summary>
    public const float HearsNow = 2;

    /// <summary>What the bot knows, with the place of the steps when they are newer. Steps of somebody else count only while fresh.</summary>
    public static KnowledgeRecord Merge(KnowledgeRecord known, HeardSteps? heard, float now) =>
        heard is { } steps && known.Sight == "NotVisible" && now - steps.Time < known.SinceGroup && (steps.Enemy == known.Enemy || IsFresh(heard, now))
            ? known with { Believed = steps.Place, SinceGroup = now - steps.Time }
            : known;

    public static bool IsFresh(HeardSteps? heard, float now) => heard is { } steps && now - steps.Time <= FreshFor;

    /// <param name="known">As merged above.</param>
    public static bool ShouldFollow(KnowledgeRecord known, HeardSteps? heard, Vec3 position, float now, SearchSettings settings)
    {
        float distance = position.DistanceTo(known.Believed);
        return IsFresh(heard, now) && known.Sight == "NotVisible" && known.Believed == heard!.Value.Place && distance >= settings.Nearest && distance <= Farthest;
    }
}
