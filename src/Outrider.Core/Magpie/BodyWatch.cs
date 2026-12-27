namespace Outrider.Core;

/// <summary>
/// Notices bots that cannot get away from a body. Measured: the game's own search takes up to 55 s when it takes something, but a
/// second search of the same body never ends by itself, and bots stood there for up to six minutes at a time.
/// </summary>
public sealed class BodyWatch(float longest = BodyWatch.Longest)
{
    /// <summary>Seconds that one bot may spend at one body, all visits together.</summary>
    public const float Longest = 75;

    /// <summary>Distant bots are looked at rarely, so a longer gap is not one visit.</summary>
    private const float LongestGap = 6;
    private readonly Dictionary<int, Dictionary<long, float>> _spent = [];
    private readonly Dictionary<int, (long Body, float Time)> _last = [];

    /// <param name="body">Any number that stands for the body.</param>
    /// <returns>True when the bot has been there long enough.</returns>
    public bool IsEnough(int bot, long body, float now)
    {
        if (!_spent.TryGetValue(bot, out Dictionary<long, float>? bodies))
        {
            _spent.Add(bot, bodies = []);
        }

        float spent = bodies.GetValueOrDefault(body);
        if (_last.TryGetValue(bot, out (long Body, float Time) last) && last.Body == body && now - last.Time <= LongestGap)
        {
            spent += now - last.Time;
        }

        _last[bot] = (body, now);
        bodies[body] = spent;
        return spent >= longest;
    }

    public void Remove(int bot)
    {
        _spent.Remove(bot);
        _last.Remove(bot);
    }
}
