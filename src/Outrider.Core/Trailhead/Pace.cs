namespace Outrider.Core;

/// <param name="Share">Percent of the time on the way that the bot runs; 0 never.</param>
/// <param name="StartsFrom">Part of its stamina that a bot needs to begin a run.</param>
/// <param name="StopsBelow">Below this it walks, so that enough is left for a fight.</param>
/// <param name="Shortest">Seconds of a run, unless the stamina ends it.</param>
/// <param name="LeastWay">Metres before the goal at which it walks.</param>
public sealed record PaceSettings(int Share = 50, float StartsFrom = 0.55f, float StopsBelow = 0.3f, float Shortest = 5, float Longest = 12, float LeastWay = 12);

/// <summary>A calm bot on a longer way runs for a while, then walks until it has its breath back. Contains no game calls.</summary>
/// <param name="dice">0 to 1.</param>
public sealed class Pace(PaceSettings settings, Func<float> dice)
{
    private const float Break = 2;
    private float _last = float.MinValue;
    private float _since;
    private float _until;

    public bool Running { get; private set; }

    /// <summary>Call about ten times a second on the way.</summary>
    /// <param name="stamina">0 to 1.</param>
    /// <param name="left">Metres to the goal.</param>
    /// <param name="keepsUp">Its leader runs or is far ahead, so only its stamina counts.</param>
    /// <returns>True when it should run now.</returns>
    public bool Tick(float now, float stamina, float left, bool keepsUp)
    {
        if (now - _last > Break)
        {
            // It did something else in the meantime.
            Running = false;
        }

        _last = now;
        if (settings.Share <= 0 || left < settings.LeastWay)
        {
            return Running = false;
        }

        if (Running)
        {
            if (stamina < settings.StopsBelow || (now >= _until && !keepsUp))
            {
                Running = false;
                _until = now + ((now - _since) * (100 - settings.Share) / settings.Share);
            }
        }
        else if (stamina >= settings.StartsFrom && (now >= _until || keepsUp))
        {
            Running = true;
            _since = now;
            _until = now + settings.Shortest + ((settings.Longest - settings.Shortest) * dice());
        }

        return Running;
    }
}
