using Outrider.Core.Recording;

namespace Outrider.Core;

/// <param name="Patience">Wait after the target was last seen.</param>
/// <param name="MostPlaces">How many places a bot looks at before it gives up.</param>
/// <param name="LongestMemory">After this many seconds the last known place is not worth a visit.</param>
/// <param name="LookTime">How long the bot looks around at each place.</param>
/// <param name="NewPlace">When the bot learns that its target is this far from the place it is searching, it starts over there.</param>
/// <param name="SearchersPerTarget">Others keep their positions and cover.</param>
public sealed record SearchSettings(
    float Patience = 7,
    float LongestMemory = 60,
    float Nearest = 4,
    float Farthest = 80,
    float LookTime = 2.5f,
    float LongestSearch = 75,
    float NewPlace = 4,
    float Pause = 30,
    int SearchersPerTarget = 2,
    int MostPlaces = 4);

public enum SearchOrder
{
    /// <summary>Set off to <see cref="SearchPlan.Place"/>.</summary>
    Go,
    Walk,
    LookAround,
    Finished,
}

public static class SearchRules
{
    /// <summary>Native actions that should not be interrupted.</summary>
    private static readonly string[] Busy = ["heal", "reload", "shoot", "suppress", "grenade", "lay", "dogFight", "run", "stationary"];

    /// <summary>Scavs lose patience sooner and come in greater numbers: alone and one by one they are no threat.</summary>
    public static SearchSettings For(BotGroup group, SearchSettings own) =>
        group != BotGroup.Scav ? own : own with { Patience = own.Patience / 2, Pause = own.Pause / 2, SearchersPerTarget = Math.Max(4, own.SearchersPerTarget) };

    public static bool IsBusy(string? decision) =>
        decision is not null && Busy.Any(word => decision.Contains(word, StringComparison.OrdinalIgnoreCase));

    /// <summary>Uses only what the bot itself believes, never where the target really is.</summary>
    public static bool ShouldStart(KnowledgeRecord known, Vec3 position, SearchSettings settings)
    {
        float distance = position.DistanceTo(known.Believed);
        return known.Sight == "NotVisible"
            && known.SinceGroup >= settings.Patience
            && known.SinceGroup <= settings.LongestMemory
            && distance >= settings.Nearest
            && distance <= settings.Farthest;
    }
}

/// <summary>One bot looking for a lost target: first where it was last known, then a few places beyond. Contains no game calls.</summary>
public sealed class SearchPlan(IReadOnlyList<Vec3> places, float time, SearchSettings settings)
{
    private int _next;
    private bool _walking;
    private float? _lookUntil;

    public Vec3 Place => places[Math.Min(_next, places.Count - 1)];

    /// <summary>Places the bot reached and looked at.</summary>
    public int Checked { get; private set; }

    public string Outcome { get; private set; } = "";

    /// <param name="trip">Result of the trip to <see cref="Place"/>.</param>
    public SearchOrder Tick(float now, JourneyResult trip)
    {
        if (Outcome.Length > 0)
        {
            return SearchOrder.Finished;
        }

        if (now - time >= settings.LongestSearch)
        {
            return Finish("took too long");
        }

        if (_walking)
        {
            if (trip == JourneyResult.Pending)
            {
                return SearchOrder.Walk;
            }

            _walking = false;
            if (trip == JourneyResult.Arrived)
            {
                Checked++;
                _lookUntil = now + settings.LookTime;
                return SearchOrder.LookAround;
            }

            return _next == 0 ? Finish("no way there") : GoOn();
        }

        if (_lookUntil is { } until)
        {
            return now < until ? SearchOrder.LookAround : GoOn();
        }

        _walking = true;
        return SearchOrder.Go;
    }

    private SearchOrder GoOn()
    {
        _lookUntil = null;
        if (++_next >= places.Count)
        {
            return Finish("found nothing");
        }

        _walking = true;
        return SearchOrder.Go;
    }

    private SearchOrder Finish(string outcome)
    {
        Outcome = outcome;
        return SearchOrder.Finished;
    }
}
