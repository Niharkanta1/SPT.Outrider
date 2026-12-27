using Outrider.Core.Recording;

namespace Outrider.Core;

/// <summary>
/// Measures how fair the game's own bots are: what they know about their target while nobody in their
/// group can see it. Feed it the samples of one raid in order.
/// </summary>
public sealed class KnowledgeStats
{
    /// <summary>The group counts as not seeing the target after this many seconds.</summary>
    public const float Unseen = 2;

    /// <summary>A target that moved this far since then should no longer be where the bot last saw it.</summary>
    public const float Moved = 5;

    /// <summary>A belief this close to the truth counts as knowing it.</summary>
    public const float Exact = 2;

    /// <summary>Samples further apart than this belong to different fights.</summary>
    private const float Gap = 10;

    private readonly Dictionary<(int Bot, int Enemy), Track> _tracks = [];

    public int Samples { get; private set; }

    public int Seeing { get; private set; }

    /// <summary>The bot itself cannot see its target, but somebody in its group did a moment ago.</summary>
    public int GroupSees { get; private set; }

    public int NobodySees { get; private set; }

    /// <summary>The bot has this target although it never saw it itself.</summary>
    public int NeverSeenItself { get; private set; }

    /// <summary>Nobody sees the target and it moved away from where it was lost.</summary>
    public int MovedUnseen { get; private set; }

    /// <summary>Of those, how often the bot still knew the exact place. Fair bots stay near zero.</summary>
    public int KnownAnyway { get; private set; }

    /// <summary>How far the belief is off on average in those samples, in metres.</summary>
    public double AverageError => MovedUnseen == 0 ? 0 : _errorSum / MovedUnseen;

    private double _errorSum;

    public void Add(KnowledgeRecord sample)
    {
        Samples++;
        NeverSeenItself += sample.SeenItself ? 0 : 1;
        var key = (sample.Bot, sample.Enemy);
        bool visible = sample.Sight == "Visible";
        if (visible || sample.SinceGroup < Unseen)
        {
            Seeing += visible ? 1 : 0;
            GroupSees += visible ? 0 : 1;
            _tracks.Remove(key);
            return;
        }

        NobodySees++;
        if (!_tracks.TryGetValue(key, out Track track) || sample.Time - track.Last > Gap)
        {
            track = new Track(sample.Real, sample.Time);
        }

        _tracks[key] = track with { Last = sample.Time };
        if (sample.Real.DistanceTo(track.LostAt) >= Moved)
        {
            float error = sample.Real.DistanceTo(sample.Believed);
            MovedUnseen++;
            _errorSum += error;
            KnownAnyway += error <= Exact ? 1 : 0;
        }
    }

    private readonly record struct Track(Vec3 LostAt, float Last);
}
