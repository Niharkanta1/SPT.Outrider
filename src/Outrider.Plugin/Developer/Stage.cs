using Outrider.Core;
using UnityEngine;
using UnityEngine.AI;

namespace Outrider.Plugin;

/// <summary>Finds places for the scenes of the scripted test. Slow, so only for tests.</summary>
internal sealed class Stage(CoverMap covers, DangerMap dangers)
{
    /// <summary>Quiet trips keep at least this far from the player.</summary>
    public const float TripDistance = 60;
    private const float PeekNear = 12;
    private const float PeekFar = 60;
    private const float EyeHeight = 1.5f;
    private const float SampleRadius = 3;

    /// <summary>Bots walk about during a scene, so nothing takes place near a minefield.</summary>
    private const float DangerMargin = 40;
    private const float Spacing = 4;
    private const int Directions = 24;
    private const int Rings = 4;

    /// <summary>A search for a way that does not exist can take many milliseconds.</summary>
    private const int MaxPaths = 8;

    /// <summary>Spots closer together than this offer much the same.</summary>
    private const float SpotSpacing = 25;
    private readonly List<Vector3> _used = [];
    private readonly List<int> _near = [];
    private readonly NavMeshPath _path = new();

    /// <summary>The best spot so far.</summary>
    public (Vector3 Position, StageOffer Offer)? Best { get; private set; }

    public int Tried { get; private set; }

    public void Clear() => _used.Clear();

    /// <summary>
    /// Tries one spot after another for the player to stand on, until one offers everything. Pauses after every small piece of work,
    /// so that the caller can spread it over many frames.
    /// </summary>
    public IEnumerable<bool> Choose(IReadOnlyList<Vector3> spots)
    {
        Best = null;
        Tried = 0;
        var tried = new List<Vector3>();
        foreach (Vector3 spot in spots)
        {
            if (tried.Exists(other => Vector3.Distance(other, spot) < SpotSpacing) || !NavMesh.SamplePosition(spot, out NavMeshHit ground, SampleRadius, NavMesh.AllAreas)
                || dangers.IsNear(BotHandle.ToCore(ground.position), DangerMargin))
            {
                continue;
            }

            tried.Add(spot);
            Tried++;
            Vector3 you = ground.position;
            Clear();
            int open = 0;
            while (open < StageOffer.Needed.Open && FindOpen(you) is not null)
            {
                open++;
                yield return false;
            }

            if (open == 0)
            {
                yield return false;
                continue;
            }

            int hidden = 0;
            while (hidden < StageOffer.Needed.Hidden && FindHidden(you) is not null)
            {
                hidden++;
                yield return false;
            }

            int quiet = 0;
            int trips = 0;
            while (quiet < StageOffer.Needed.Quiet && FindQuiet(you) is { } from)
            {
                quiet++;
                yield return false;
                if (trips < StageOffer.Needed.Trips && Find(from, 75, 105, you, seen: false, you, TripDistance) is not null)
                {
                    trips++;
                }

                yield return false;
            }

            covers.Near(BotHandle.ToCore(you), PeekFar, _near);
            int edges = _near.Where(index => IsPeekPlace(index, you)).Take(StageOffer.Needed.Covers).Count();
            var offer = new StageOffer(open, hidden, quiet, trips, edges);
            if (Best is null || offer.Score > Best.Value.Offer.Score)
            {
                Best = (you, offer);
            }

            yield return false;
            if (offer.Complete)
            {
                yield break;
            }
        }
    }

    /// <summary>In the open, in sight, at a normal fighting distance.</summary>
    public Vector3? FindOpen(Vector3 you) => Find(you, 20, 40, you, seen: true);

    public Vector3? FindHidden(Vector3 you) => Find(you, 25, 55, you, seen: false);

    /// <summary>Far enough that calm bots stay calm.</summary>
    public Vector3? FindQuiet(Vector3 you) => Find(you, 90, 160, you, seen: false, you, 72);

    /// <summary>A place on foot reach of <paramref name="centre"/>, in or out of sight of <paramref name="eyes"/>.</summary>
    /// <param name="awayFrom">The place is at least <paramref name="awayBy"/> from here.</param>
    public Vector3? Find(Vector3 centre, float near, float far, Vector3 eyes, bool seen, Vector3 awayFrom = default, float awayBy = 0, float margin = DangerMargin)
    {
        if (!NavMesh.SamplePosition(centre, out NavMeshHit from, SampleRadius, NavMesh.AllAreas))
        {
            return null;
        }

        int paths = 0;
        int first = UnityEngine.Random.Range(0, Directions);
        for (int i = 0; i < Directions * Rings && paths < MaxPaths; i++)
        {
            // Steps of 7 spread the tries all around instead of walking along one side.
            float angle = (first + (i * 7)) % Directions * Mathf.PI * 2 / Directions;
            float distance = Mathf.Lerp(near, far, (i / Directions + UnityEngine.Random.value) / Rings);
            Vector3 point = from.position + new Vector3(Mathf.Cos(angle) * distance, 0, Mathf.Sin(angle) * distance);
            if (NavMesh.SamplePosition(point, out NavMeshHit ground, SampleRadius, NavMesh.AllAreas)
                && !_used.Exists(other => Vector3.Distance(other, ground.position) < Spacing)
                && (awayBy <= 0 || Vector3.Distance(ground.position, awayFrom) >= awayBy)
                && !dangers.IsNear(BotHandle.ToCore(ground.position), margin)
                && CanSee(eyes, ground.position) == seen
                && ++paths > 0 && NavMesh.CalculatePath(from.position, ground.position, NavMesh.AllAreas, _path) && _path.status == NavMeshPathStatus.PathComplete
                && !dangers.Blocks(_path.corners.Select(BotHandle.ToCore).ToArray()))
            {
                _used.Add(ground.position);
                return ground.position;
            }
        }

        return null;
    }

    /// <summary>One of the game's cover places that a bot can peek from, out of sight of the player.</summary>
    public CustomNavigationPoint? FindPeekPlace(BotHandle bot, Vector3 player)
    {
        covers.Near(BotHandle.ToCore(player), PeekFar, _near);
        foreach (int index in _near)
        {
            Vec3 at = covers.PositionOf(index);
            var place = new Vector3(at.X, at.Y, at.Z);
            if (IsPeekPlace(index, player) && !_used.Exists(other => Vector3.Distance(other, place) < Spacing) && covers.For(bot, index) is { } point)
            {
                _used.Add(place);
                return point;
            }
        }

        return null;
    }

    private bool IsPeekPlace(int index, Vector3 player)
    {
        Vec3 at = covers.PositionOf(index);
        return covers.HasEdge(index) && at.DistanceTo(BotHandle.ToCore(player)) >= PeekNear && !CanSee(player, new Vector3(at.X, at.Y, at.Z));
    }

    private static bool CanSee(Vector3 from, Vector3 to) =>
        !Physics.Linecast(from + (Vector3.up * EyeHeight), to + (Vector3.up * EyeHeight), LayersMaskController.HighPolyWithTerrainMask.value);
}
