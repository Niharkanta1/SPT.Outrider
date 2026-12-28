namespace Outrider.Core;

public enum HostilityChoice
{
    AsSpt,
    Balanced,
    Wiki,
    Custom,
}

/// <summary>How many bots a map should have.</summary>
/// <param name="LeastPmcs">PMCs that should always be alive.</param>
/// <param name="LeastScavs">Living scavs below which a new group comes.</param>
/// <param name="MostBots">Living bots of all kinds, bosses included. Above it distant scavs leave.</param>
/// <param name="Distance">Metres that a new bot keeps from every player.</param>
public sealed record MapPlan(int LeastPmcs, int LeastScavs, int MostBots, float Distance)
{
    private const int SmallestWithReserve = 3;

    /// <summary>
    /// PMCs that refills keep alive. A replacement takes a minute or more, so on all but the smallest maps one more than the least
    /// lives; otherwise every death would leave too few.
    /// </summary>
    public int KeptPmcs => LeastPmcs >= SmallestWithReserve ? LeastPmcs + 1 : LeastPmcs;

    /// <returns>Null for maps with their own rules, such as the Lab. Muster leaves those alone.</returns>
    public static MapPlan? For(string map, MusterSettings settings)
    {
        (float size, float distance) = map.ToLowerInvariant() switch
        {
            "factory4_day" or "factory4_night" => (0.4f, 40),
            "sandbox" or "sandbox_high" => (0.64f, 80),
            "rezervbase" => (0.9f, 80),
            "bigmap" or "interchange" => (1, 80),
            "shoreline" or "woods" or "lighthouse" => (1, 120),
            "tarkovstreets" => (1.1f, 80),
            _ => (0f, 0f),
        };
        if (size == 0)
        {
            return null;
        }

        int pmcs = Share(settings.LeastPmcs);
        int scavs = Share(settings.LeastScavs);
        return new MapPlan(pmcs, scavs, Math.Min(Share(settings.MostBots), settings.MostBots), distance);

        int Share(float count) => (int)MathF.Round(count * size, MidpointRounding.AwayFromZero);
    }
}

/// <summary>Living bots for a large map. Smaller maps get their share. Scavs fill up what PMCs and bosses leave of the limit.</summary>
public sealed record MusterSettings(int LeastPmcs = 5, int LeastScavs = 20, int MostBots = 25);

/// <summary>Who is in the raid now. Bots on their way count as living.</summary>
/// <param name="Slow">The game has been too slow for a while.</param>
public readonly record struct MusterView(float Time, int Pmcs, int Scavs, int All, bool Slow);

/// <param name="PlayerScavs">Scavs that stand for players: they go where they like instead of guarding a post.</param>
public readonly record struct MusterOrder(BotGroup Kind, int Size, string Reason, bool PlayerScavs = false);

/// <summary>
/// Keeps the map filled by counting: when fewer PMCs or scavs live than the map should have, new groups come until the number
/// is right again. Groups have pauses between them, so that a refill is neither a burst of work nor a horde. It knows no positions.
/// </summary>
/// <param name="playerScavs">How many of the later scav groups are player scavs, in percent.</param>
public sealed class MusterPlanner(MapPlan map, float raidLength, Func<float> dice, int playerScavs = 0)
{
    /// <summary>The game itself fills the map first.</summary>
    private const float Start = 60;
    private const float LastBeforeEnd = 300;

    /// <summary>Player scavs join from this part of the raid on, alone or in pairs.</summary>
    private const float PlayerScavsFrom = 0.25f;
    private const int MostPlayerScavs = 2;
    private static readonly float[] ScavSizes = [0.35f, 0.35f, 0.30f];

    /// <summary>From here on PMCs go to the exits, so new ones would turn round at once.</summary>
    private readonly float _goingHome = ExitRules.Begin(raidLength, new ExitSettings());
    private readonly Refill _pmcs = new(BotGroup.Pmc, map.KeptPmcs, PmcGroups.Shares, 30, 60, "too few PMCs", whole: true);
    private readonly Refill _scavs = new(BotGroup.Scav, map.LeastScavs, ScavSizes, 15, 30, "too few scavs");

    /// <returns>One group to bring now, or null.</returns>
    public MusterOrder? Next(in MusterView view)
    {
        if (view.Slow || view.Time < Start || view.Time > raidLength - LastBeforeEnd)
        {
            return null;
        }

        int free = map.MostBots - view.All;
        return (view.Time < _goingHome ? _pmcs.Next(view.Time, view.Pmcs, free, dice) : null)
            ?? (_scavs.Next(view.Time, view.Scavs, free - Math.Max(MissingPmcs(view), WantedPmcs(view)), dice) is { } scavs ? AsPlayers(scavs, view.Time) : null);
    }

    /// <summary>Scavs that should leave: those above the limit, and those that take the place of a PMC.</summary>
    public int Surplus(in MusterView view) => Math.Max(0, view.All + (view.Time < Start ? 0 : Math.Max(Math.Min(1, MissingPmcs(view)), WantedPmcs(view))) - map.MostBots);

    /// <summary>Room for the whole group that comes next.</summary>
    private int WantedPmcs(in MusterView view) => MissingPmcs(view) > 0 ? _pmcs.Wanted : 0;

    private int MissingPmcs(in MusterView view) => view.Time < _goingHome ? Math.Max(0, map.KeptPmcs - view.Pmcs) : 0;

    private MusterOrder AsPlayers(MusterOrder scavs, float now) => playerScavs > 0 && now >= raidLength * PlayerScavsFrom && now < _goingHome && dice() * 100 < playerScavs
        ? scavs with { Size = Math.Min(scavs.Size, MostPlayerScavs), Reason = "player scavs", PlayerScavs = true } : scavs;

    private sealed class Refill(BotGroup kind, int least, float[] sizes, float shortest, float longest, string reason, bool whole = false)
    {
        /// <summary>A whole group waits this long for room, then it comes smaller.</summary>
        private const float Patience = 60;
        private bool _low;
        private float _next;

        /// <summary>Size of the next group when groups come whole, even if fewer are missing. 0 when nobody is.</summary>
        public int Wanted { get; private set; }

        public MusterOrder? Next(float now, int living, int free, Func<float> dice)
        {
            int missing = least - living;
            if (missing <= 0)
            {
                _low = false;
                Wanted = 0;
                return null;
            }

            if (!_low)
            {
                // A kill is not replaced in the same moment.
                _low = true;
                _next = Math.Max(_next, now + Pause(dice));
            }

            if (whole && Wanted == 0)
            {
                Wanted = Math.Min(least, Draw(sizes, dice()));
            }

            if (now < _next || free <= 0 || (free < Wanted && now < _next + Patience))
            {
                return null;
            }

            // Fewer than half are left: do not wait as long for the next group.
            _next = now + (Pause(dice) * (living * 2 < least ? 0.5f : 1));
            int size = Math.Min(free, whole ? Wanted : Math.Min(missing, Draw(sizes, dice())));
            Wanted = 0;
            return new MusterOrder(kind, size, reason);
        }

        private float Pause(Func<float> dice) => shortest + ((longest - shortest) * dice());

        private static int Draw(float[] chances, float roll)
        {
            for (int i = 0; i < chances.Length; i++)
            {
                roll -= chances[i];
                if (roll < 0)
                {
                    return i + 1;
                }
            }

            return chances.Length;
        }
    }
}

/// <summary>Decides once per pair of groups whether the first attacks the second on sight.</summary>
public sealed class HostilityDice(HostilityPlan plan, Func<float> dice)
{
    private readonly Dictionary<(long From, long To), bool> _pairs = [];

    /// <summary>Pairs decided and pairs that became enemies.</summary>
    public (int Decided, int Enemies) Pmcs { get; private set; }

    public (int Decided, int Enemies) Scavs { get; private set; }

    public bool Attacks(bool pmcs, long from, long to)
    {
        if (_pairs.TryGetValue((from, to), out bool enemies))
        {
            return enemies;
        }

        enemies = dice() * 100 < (pmcs ? plan.PmcsAttackScavs : plan.ScavsAttackPmcs);
        _pairs.Add((from, to), enemies);
        if (pmcs)
        {
            Pmcs = (Pmcs.Decided + 1, Pmcs.Enemies + (enemies ? 1 : 0));
        }
        else
        {
            Scavs = (Scavs.Decided + 1, Scavs.Enemies + (enemies ? 1 : 0));
        }

        return enemies;
    }
}

/// <summary>
/// Decides whether two PMC squads of the same side fight. The larger one sets the chance: the more people there are,
/// the less likely all of them let the others pass.
/// </summary>
public sealed class SquadDice(Func<float> dice)
{
    private readonly Dictionary<long, int> _sizes = [];
    private readonly Dictionary<(long, long), (float Roll, bool Enemies)> _pairs = [];

    public (int Decided, int Enemies) Pairs => (_pairs.Count, _pairs.Values.Count(pair => pair.Enemies));

    /// <summary>Percent.</summary>
    public static int Chance(int largerSquad) => largerSquad switch
    {
        <= 1 => 85,
        <= 3 => 95,
        _ => 100,
    };

    /// <summary>A squad arrives one by one and loses people later, so its largest size counts.</summary>
    public void See(long squad, int size) => _sizes[squad] = Math.Max(size, _sizes.GetValueOrDefault(squad));

    /// <summary>
    /// The same answer both ways. One roll per pair is kept, so squads that let each other pass can only
    /// turn into enemies when one of them grows, never back.
    /// </summary>
    public bool AreEnemies(long one, long other)
    {
        if (one == other)
        {
            return false;
        }

        (long, long) key = one < other ? (one, other) : (other, one);
        float roll = _pairs.TryGetValue(key, out var known) ? known.Roll : dice() * 100;

        // The game's random number can be exactly 1.
        int chance = Chance(Math.Max(_sizes.GetValueOrDefault(one), _sizes.GetValueOrDefault(other)));
        bool enemies = chance >= 100 || roll < chance;
        _pairs[key] = (roll, enemies);
        return enemies;
    }
}

/// <summary>Judges a spawn point by distances alone. Whether a player sees it is the caller's check.</summary>
public static class MusterPlaces
{
    private const float FromAnyBot = 30;
    private const float FromPmcs = 100;
    private const float NormalDistance = 80;
    private const float Empty = 200;

    /// <returns>Higher is better; null means not allowed.</returns>
    /// <param name="uses">Groups that this area already got in this raid.</param>
    public static float? Score(Vec3 point, float distance, IReadOnlyList<Vec3> players, IReadOnlyList<Vec3> pmcs, IReadOnlyList<Vec3> others, Func<float> dice, int uses = 0)
    {
        // Small maps have no room for the full distances.
        float scale = Math.Min(1, distance / NormalDistance);
        float toPmc = Nearest(point, pmcs);
        float toOther = Nearest(point, others);
        if (players.Count == 0 || Nearest(point, players) < distance || toPmc < FromPmcs * scale || toOther < FromAnyBot * scale)
        {
            return null;
        }

        // Empty parts of the map come first, but not always the same ones.
        return Math.Min(Math.Min(toPmc, toOther), Empty) * (0.3f + dice()) / (1 + uses);
    }

    public static float Nearest(Vec3 point, IReadOnlyList<Vec3> others)
    {
        float nearest = float.MaxValue;
        for (int i = 0; i < others.Count; i++)
        {
            nearest = Math.Min(nearest, point.DistanceTo(others[i]));
        }

        return nearest;
    }
}

/// <summary>How often PMCs and scavs are enemies, in percent. The game draws it once per pair of groups.</summary>
public sealed record HostilityPlan(int PmcsAttackScavs, int ScavsAttackPmcs)
{
    /// <returns>Null when SPT's own values stay.</returns>
    public static HostilityPlan? For(HostilityChoice choice, int pmcs, int scavs) => choice switch
    {
        HostilityChoice.AsSpt => null,
        HostilityChoice.Wiki => new(100, 100),
        HostilityChoice.Custom => new(pmcs, scavs),
        _ => new(95, 95),
    };
}
