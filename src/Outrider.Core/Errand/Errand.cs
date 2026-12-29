namespace Outrider.Core;

public enum PlaceKind
{
    /// <summary>A named area where the game itself places bots.</summary>
    Zone,

    /// <summary>A place that belongs to some task.</summary>
    Task,

    /// <summary>A place of a task that the player is working on.</summary>
    PlayerTask,

    /// <summary>Several containers or items close together.</summary>
    Loot,

    /// <summary>Where a boss of this raid lives. Not where he is now.</summary>
    Boss,

    /// <summary>An airdrop that came down.</summary>
    Airdrop,

    /// <summary>A high place with a wide view.</summary>
    Overlook,

    /// <summary>A hot zone that the user has marked.</summary>
    Favourite,

    /// <summary>An exit. The planner never chooses it as a goal.</summary>
    Exit,
}

/// <summary>Somewhere a bot can have a reason to go.</summary>
public sealed class ErrandPlace(int id, string name, Vec3 position)
{
    public int Id { get; } = id;

    public string Name { get; } = name;

    public Vec3 Position { get; } = position;

    public PlaceKind Kind { get; set; }

    /// <summary>How much it attracts, times.</summary>
    public float Weight { get; init; } = 1;

    /// <summary>Weight of the strongest hot zone close by; 0 without one.</summary>
    public float HotZoneNear { get; internal set; }

    /// <summary>Known for fights.</summary>
    public bool Hot { get; init; }

    /// <summary>Where people meet: hot zones, the richest loot and homes of bosses.</summary>
    public bool IsBusy => Kind is PlaceKind.Favourite or PlaceKind.Boss || (Kind == PlaceKind.Loot && Hot);

    /// <summary>Nothing is left there, or it is no longer interesting.</summary>
    public bool Gone { get; set; }

    /// <summary>Groups on their way or there now.</summary>
    public int Heading { get; set; }

    /// <summary>Groups that got there.</summary>
    public int Visits { get; internal set; }

    /// <summary>Bots that found no way there.</summary>
    public int Failures { get; internal set; }

    public float FreshAt { get; internal set; }
}

/// <param name="Nearest">Closer places are no journey.</param>
/// <param name="FreshAfter">After a visit a place is not interesting for this long.</param>
/// <param name="HotFreshAfter">The shortest such time for a hot zone. The more it attracts, the sooner somebody may come again.</param>
/// <param name="HotZoneReach">Loot within this distance of a hot zone attracts more.</param>
/// <param name="InwardHalfDistance">The same as <paramref name="HalfDistance"/> for groups that come from the edge of the map. They mind long ways less.</param>
/// <param name="HeatReach">At this distance from the middle of a busy place it is still half as busy.</param>
/// <param name="PlayerTaskPull">How much more an unvisited place of the player's tasks attracts, times.</param>
public sealed record ErrandSettings(
    float Nearest = 30,
    float HalfDistance = 200,
    int GroupsPerPlace = 2,
    float FreshAfter = 600,
    float HotFreshAfter = 200,
    float HotZoneReach = 50,
    float PlayerTaskPull = 6,
    float InwardHalfDistance = 600,
    float HeatReach = 100,
    int MostFailures = 3);

/// <summary>Chooses places for bots. Knows where places are and who heads there, never where a player is.</summary>
public sealed class ErrandPlanner(List<ErrandPlace> places, ErrandSettings settings, Func<float> dice)
{
    /// <summary>What a place far from everything still counts for a group on its way inwards.</summary>
    private const float Cold = 0.1f;
    private readonly HashSet<(int Bot, int Place)> _blocked = [];

    public IReadOnlyList<ErrandPlace> Places { get; } = places;

    /// <summary>For places that show up during the raid.</summary>
    public void Add(ErrandPlace place)
    {
        places.Add(place);
        foreach (ErrandPlace other in places)
        {
            (ErrandPlace zone, ErrandPlace loot) = place.Kind == PlaceKind.Favourite ? (place, other) : (other, place);
            if (zone.Kind == PlaceKind.Favourite && loot.Kind == PlaceKind.Loot && zone.Position.DistanceTo(loot.Position) <= settings.HotZoneReach)
            {
                loot.HotZoneNear = Math.Max(loot.HotZoneNear, zone.Weight);
            }
        }
    }

    /// <param name="inwards">The bot comes from the edge of the map and heads for the busy places, also when they are far away.</param>
    /// <summary>A place for this goal, or for any other one when there is none. No bot should stand around without a goal.</summary>
    public (ErrandPlace Place, Goal Goal)? Choose(int bot, Vec3 from, float now, Goal goal, bool inwards = false)
    {
        foreach (Goal wanted in new[] { goal, Goal.Quest, Goal.Loot, Goal.Hunt }.Distinct())
        {
            if (Choose(bot, from, now, place => GoalRules.Fit(wanted, place) * (inwards ? Cold + Heat(place.Position) : 1), inwards) is { } place)
            {
                return (place, wanted);
            }
        }

        return Choose(bot, from, now, place => place.Kind == PlaceKind.Zone ? 1 : 0, inwards) is { } zone ? (zone, Goal.Quest) : null;
    }

    /// <param name="fit">How much the bot wants such a place; 0 not at all.</param>
    /// <returns>A place, reserved for this bot, or null.</returns>
    public ErrandPlace? Choose(int bot, Vec3 from, float now, Func<ErrandPlace, float> fit, bool inwards = false)
    {
        ErrandPlace? best = null;
        float highest = 0;
        foreach (ErrandPlace place in Places)
        {
            float score = fit(place) is > 0 and var wish ? wish * Score(place, bot, from, now, inwards ? settings.InwardHalfDistance : settings.HalfDistance) : 0;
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

    /// <summary>How busy the surroundings of a point are, 0 to 1: hot zones, the richest loot, homes of bosses. 1 everywhere on a map without any.</summary>
    public float Heat(Vec3 point)
    {
        float nearest = float.MaxValue;
        foreach (ErrandPlace place in Places)
        {
            if (place.IsBusy)
            {
                nearest = Math.Min(nearest, place.Position.DistanceTo(point));
            }
        }

        float share = nearest / settings.HeatReach;
        return nearest == float.MaxValue ? 1 : 1 / (1 + (share * share));
    }

    /// <summary>The bot is there.</summary>
    public void Arrived(ErrandPlace place) => place.Visits++;

    /// <summary>The bot no longer needs the place.</summary>
    /// <param name="visited">False when it never got there, for example because it died on the way.</param>
    public void Done(ErrandPlace place, float now, bool visited)
    {
        place.Heading = Math.Max(0, place.Heading - 1);
        place.FreshAt = visited ? now + Rest(place) : place.FreshAt;
    }

    private float Rest(ErrandPlace place) => place.Kind == PlaceKind.Favourite
        ? Math.Clamp(settings.FreshAfter / Math.Max(place.Weight, 0.1f), settings.HotFreshAfter, settings.FreshAfter)
        : settings.FreshAfter;

    /// <summary>The bot found no way there and will not try again.</summary>
    public void Unreachable(ErrandPlace place, int bot)
    {
        place.Heading = Math.Max(0, place.Heading - 1);
        place.Failures++;
        _blocked.Add((bot, place.Id));
    }

    private float Score(ErrandPlace place, int bot, Vec3 from, float now, float halfDistance)
    {
        float distance = from.DistanceTo(place.Position);
        bool wanted = place.Kind == PlaceKind.PlayerTask && place.Visits == 0;
        if (place.Gone || distance < settings.Nearest || place.Heading >= settings.GroupsPerPlace || now < place.FreshAt
            || place.Failures >= settings.MostFailures || _blocked.Contains((bot, place.Id)))
        {
            return 0;
        }

        float pull = wanted ? settings.PlayerTaskPull : 1;
        return pull * (0.6f + (0.8f * dice())) / (1 + (distance / halfDistance)) / (1 + place.Heading);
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
