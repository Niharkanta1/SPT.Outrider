namespace Outrider.Core;

public enum PeekKind
{
    /// <summary>Leans out carefully and watches.</summary>
    Slow,

    /// <summary>A short look.</summary>
    Quick,

    /// <summary>Several very short looks, to draw a shot or to see without being hit.</summary>
    Jiggle,

    /// <summary>Stands up behind low cover for a moment.</summary>
    Over,
}

public static class PeekRules
{
    public const float SoonestAfterLoss = 2;
    public const float LatestAfterLoss = 15;
    public const float Nearest = 5;
    public const float Farthest = 90;
    public const float HealthNeeded = 0.3f;

    /// <summary>
    /// The bot itself lost sight a moment ago. Friends may still see the enemy: then it is known where to look, and one more gun helps.
    /// </summary>
    /// <param name="sinceOwn">Seconds since the bot saw it; negative when it never did.</param>
    /// <param name="sinceGroup">Seconds since anybody of its group did.</param>
    public static bool IsTime(float sinceOwn, float sinceGroup) =>
        (sinceOwn < 0 ? sinceGroup : sinceOwn) >= SoonestAfterLoss && sinceGroup <= LatestAfterLoss;

    /// <summary>The game's "shootFromCover" goes on without a target in sight; the bot then only waits behind its cover.</summary>
    public static bool IsBusy(string? decision, float sinceShot) =>
        decision == "shootFromCover" ? sinceShot < SoonestAfterLoss : SearchRules.IsBusy(decision);

    /// <param name="side">The cover has an edge to lean around.</param>
    /// <param name="low">The bot can look over the cover.</param>
    /// <param name="dice">0 to 1.</param>
    public static PeekKind? Choose(Personality who, bool side, bool low, float dice)
    {
        if (!side)
        {
            return low ? PeekKind.Over : null;
        }

        // Calm bots watch, bold ones look briefly, nervous ones jiggle.
        float slow = 0.1f + (who.Composure / 250);
        float quick = 0.15f + (who.Aggression / 400);
        return dice < slow ? PeekKind.Slow : dice < slow + quick ? PeekKind.Quick : PeekKind.Jiggle;
    }

    /// <summary>A look helps only when it opens a view that the bot does not have already.</summary>
    /// <param name="now">It sees the place where it believes the enemy to be without leaving its cover.</param>
    /// <param name="aside">It would see it when it leans out.</param>
    /// <param name="over">It would see it when it stands up.</param>
    /// <returns>The kinds of cover edges worth using.</returns>
    public static (bool Side, bool Low) Useful((bool Side, bool Low) edges, bool now, bool aside, bool over) =>
        now ? (false, false) : (edges.Side && aside, edges.Low && over);

    public static float Pause(Personality who, float dice) => 6 + ((100 - who.Aggression) / 10) + (dice * 6);
}

/// <summary>When a bot is out of its cover during one peek. Contains no game calls.</summary>
public sealed class PeekPlan
{
    private readonly float _start;
    private readonly float _out;
    private readonly float _in;
    private readonly int _times;

    public PeekPlan(PeekKind kind, float now)
    {
        Kind = kind;
        _start = now;
        (_times, _out, _in) = kind switch
        {
            PeekKind.Slow => (1, 3.0f, 0.4f),
            PeekKind.Quick => (1, 0.9f, 0.4f),
            PeekKind.Jiggle => (3, 0.5f, 0.6f),
            _ => (1, 1.4f, 0.4f),
        };
    }

    public PeekKind Kind { get; }

    /// <returns>True while out, false while in, null when finished.</returns>
    public bool? IsOut(float now)
    {
        float time = Math.Max(0, now - _start);
        float cycle = _out + _in;
        return time >= cycle * _times ? null : time % cycle < _out;
    }
}
