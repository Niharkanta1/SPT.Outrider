namespace Outrider.Core;

public enum PlaceKind
{
    /// <summary>A named area where the game itself places bots.</summary>
    Zone,

    /// <summary>A place that belongs to some task.</summary>
    Task,

    /// <summary>A place of a task that the player is working on.</summary>
    PlayerTask,
}

/// <summary>Somewhere a bot can have a reason to go.</summary>
public sealed class ErrandPlace(int id, string name, Vec3 position)
{
    public int Id { get; } = id;

    public string Name { get; } = name;

    public Vec3 Position { get; } = position;

    public PlaceKind Kind { get; set; }

    /// <summary>Groups on their way or there now.</summary>
    public int Heading { get; internal set; }

    /// <summary>Groups that got there.</summary>
    public int Visits { get; internal set; }

    /// <summary>Bots that found no way there.</summary>
    public int Failures { get; internal set; }

    public float FreshAt { get; internal set; }
}

/// <param name="Nearest">Closer places are no journey.</param>
/// <param name="FreshAfter">After a visit a place is not interesting for this long.</param>
/// <param name="PlayerTaskPull">How much more an unvisited place of the player's tasks attracts, times.</param>
public sealed record ErrandSettings(
    float Nearest = 30,
    float HalfDistance = 200,
    int GroupsPerPlace = 2,
    float FreshAfter = 600,
    float PlayerTaskPull = 6,
    int MostFailures = 3);

/// <summary>Chooses places for bots. Knows where places are and who heads there, never where a player is.</summary>
public sealed class ErrandPlanner(IReadOnlyList<ErrandPlace> places, ErrandSettings settings, Func<float> dice)
{
    private readonly HashSet<(int Bot, int Place)> _blocked = [];

    public IReadOnlyList<ErrandPlace> Places { get; } = places;

    /// <returns>A place, reserved for this bot, or null.</returns>
    public ErrandPlace? Choose(int bot, Vec3 from, float now)
    {
        ErrandPlace? best = null;
        float highest = 0;
        foreach (ErrandPlace place in Places)
        {
            float score = Score(place, bot, from, now);
            if (score > highest)
            {
                highest = score;
                best = place;
            }
        }

        if (best is not null)
        {
            best.Heading++;
        }

        return best;
    }

    /// <summary>The bot is there.</summary>
    public void Arrived(ErrandPlace place) => place.Visits++;

    /// <summary>The bot no longer needs the place.</summary>
    /// <param name="visited">False when it never got there, for example because it died on the way.</param>
    public void Done(ErrandPlace place, float now, bool visited)
    {
        place.Heading = Math.Max(0, place.Heading - 1);
        place.FreshAt = visited ? now + settings.FreshAfter : place.FreshAt;
    }

    /// <summary>The bot found no way there and will not try again.</summary>
    public void Unreachable(ErrandPlace place, int bot)
    {
        place.Heading = Math.Max(0, place.Heading - 1);
        place.Failures++;
        _blocked.Add((bot, place.Id));
    }

    private float Score(ErrandPlace place, int bot, Vec3 from, float now)
    {
        float distance = from.DistanceTo(place.Position);
        bool wanted = place.Kind == PlaceKind.PlayerTask && place.Visits == 0;
        if (distance < settings.Nearest || place.Heading >= settings.GroupsPerPlace || now < place.FreshAt
            || place.Failures >= settings.MostFailures || _blocked.Contains((bot, place.Id)))
        {
            return 0;
        }

        float pull = wanted ? settings.PlayerTaskPull : place.Kind == PlaceKind.Zone ? 0.8f : 1;
        return pull * (0.6f + (0.8f * dice())) / (1 + (distance / settings.HalfDistance)) / (1 + place.Heading);
    }
}

/// <summary>Keeps a bot near the place where it appeared.</summary>
/// <param name="Leash">Metres; 0 lets the bot roam.</param>
public sealed record PostSettings(float Leash)
{
    /// <summary>Places on guard lie within this part of the leash, so that the bot does not stand at its end.</summary>
    public float GuardRadius => Leash * 0.5f;

    /// <summary>A lost target further from home than this is left alone.</summary>
    public float SearchLimit => Leash <= 0 ? float.MaxValue : Leash + 30;

    public bool TooFar(float distance) => Leash > 0 && distance > Leash;
}
