namespace Outrider.Core;

/// <summary>How long a bot needs to search something, by the number of cells it holds. The game's own pauses are nearly the same for everything.</summary>
/// <param name="Percent">100 is the normal time, 0 leaves it to the game.</param>
public sealed record LootTime(float Percent = 100)
{
    /// <summary>The game itself waits 3 to 10 s at a loot point with something in it.</summary>
    private const float AtLeast = 2;
    private const float AtMost = 10;
    private const float BodyAtLeast = 8;
    private const float BodyAtMost = 20;
    private const float PerCell = 0.2f;

    public bool IsOn => Percent > 0;

    /// <summary>Seconds before the game's own pause at a container or a single item begins. Together 5 to 20 s.</summary>
    public float BeforePoint(int cells) => Math.Clamp(AtLeast + (cells * PerCell), AtLeast, AtMost) * Percent / 100;

    /// <summary>Seconds that a bot kneels at a body before it takes something. The cells are those of its backpack, rig and pockets.</summary>
    public float AtBody(int cells) => Math.Clamp(BodyAtLeast + (cells * PerCell), BodyAtLeast, BodyAtMost) * Percent / 100;
}

/// <summary>Measures one wait per bot at a loot point.</summary>
public sealed class LootWait
{
    /// <summary>The game asks on every brain update. After a longer silence the bot was away.</summary>
    private const float Away = 1;
    private int _point = -1;
    private float _until;
    private float _asked = float.MinValue;

    /// <summary>True when a new wait began.</summary>
    public bool Began { get; private set; }

    /// <param name="seconds">Asked only when a wait begins.</param>
    /// <returns>True when the bot has waited long enough.</returns>
    public bool Ask(int point, float now, Func<float> seconds)
    {
        Began = point != _point || now - _asked > Away;
        if (Began)
        {
            _point = point;
            _until = now + seconds();
        }

        _asked = now;
        return now >= _until;
    }
}
