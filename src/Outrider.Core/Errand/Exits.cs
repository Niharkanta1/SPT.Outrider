namespace Outrider.Core;

/// <param name="FirstStart">Seconds before the end of the raid at which the first groups set off.</param>
/// <param name="LastStart">Seconds before the end of the raid by which everybody is on the way.</param>
/// <param name="Earliest">Part of the raid before which nobody leaves; counts on short raids.</param>
/// <param name="LeastStay">Seconds that a bot stays at least after it came.</param>
/// <param name="LateWithin">Who comes less than this many seconds before the first groups go home, or later, is late.</param>
/// <param name="LateStay">Seconds that late groups have to loot something before they set off.</param>
public sealed record ExitSettings(float FirstStart = 900, float LastStart = 600, float Earliest = 0.5f, float LeastStay = 60, float ShortestWait = 5, float LongestWait = 30,
    float LateWithin = 300, float LateStay = 180);

/// <summary>When bots go home, and by which exit.</summary>
public static class ExitRules
{
    /// <summary>One way out may be too far or closed, so bots try some others before they stay.</summary>
    public const int MostTries = 3;

    /// <summary>On some maps the ground that bots can walk on ends far before the exit. So far away they still leave there.</summary>
    public const float Farthest = 130;

    private const float FirstFarRing = 40;
    private const float LastFarRing = 100;
    private const float RingStep = 10;
    private const int FarDirections = 24;

    /// <summary>Points around an exit without walkable ground close by, the nearest first.</summary>
    public static IEnumerable<Vec3> FarAround(Vec3 exit)
    {
        for (float ring = FirstFarRing; ring <= LastFarRing; ring += RingStep)
        {
            for (int i = 0; i < FarDirections; i++)
            {
                float angle = i * MathF.PI * 2 / FarDirections;
                yield return new Vec3(exit.X + (MathF.Cos(angle) * ring), exit.Y, exit.Z + (MathF.Sin(angle) * ring));
            }
        }
    }

    /// <summary>Who takes such an exit without a flare is shot from outside the map.</summary>
    public static bool NeedsFlare(string name) =>
        name.Contains("flare", StringComparison.OrdinalIgnoreCase) || name.Contains("sniper", StringComparison.OrdinalIgnoreCase);

    /// <summary>Seconds that a bot works at a switch before it counts as on.</summary>
    public const float SwitchTime = 4;

    /// <summary>Seconds after which an exit opens for bots that wait there, because whoever went to its switch may never get there.</summary>
    public const float LongestForSwitch = 60;

    /// <param name="firstWaited">Raid time at which the first bot came to the closed exit.</param>
    public static bool OpensByItself(float firstWaited, float now) => now - firstWaited >= LongestForSwitch;

    /// <summary>Whether a group goes to the switch before the exit. One is enough: all groups at one switch only shoot each other.</summary>
    /// <param name="open">The exit is open for this bot already.</param>
    /// <param name="othersGo">A living bot of another group is on its way to the switch.</param>
    public static bool GoesToSwitch(bool open, bool othersGo) => !open && !othersGo;

    /// <summary>Whether bots can open such an exit: it waits for a switch and for nothing else.</summary>
    /// <param name="requirements">The game's names, such as "WorldEvent" for a switch or "Train".</param>
    public static bool NeedsOnlySwitch(IReadOnlyCollection<string> requirements, bool hasSwitch, bool alone) =>
        hasSwitch && alone && requirements.Count > 0 && requirements.All(name => name == "WorldEvent");

    /// <summary>Raid time at which the first groups go home. Nobody who would leave again should come after it.</summary>
    public static float Begin(float raidLength, ExitSettings settings) => Math.Max(raidLength - settings.FirstStart, raidLength * settings.Earliest);

    /// <summary>From now on nothing is worth staying for, not even an airdrop.</summary>
    public static bool IsLastCall(float raidLength, float now, ExitSettings settings) => now >= Math.Max(raidLength - settings.LastStart, Begin(raidLength, settings));

    /// <summary>Who comes so late only loots something close by and then goes home.</summary>
    public static bool IsLate(float raidLength, float arrived, ExitSettings settings) => arrived > Begin(raidLength, settings) - settings.LateWithin;

    /// <summary>Whether a bot on its way home turns its back on an enemy that it still remembers. One it sees, or that shoots at it, comes first.</summary>
    /// <param name="sinceSeen">Seconds since the bot or its group saw the enemy.</param>
    /// <param name="distance">Metres to where it believes the enemy is.</param>
    public static bool BreaksOff(bool visible, bool underFire, float sinceSeen, float sinceHit, float distance) =>
        !visible && !underFire && sinceSeen >= LostFor && sinceHit >= LostFor && distance >= TooClose;

    private const float LostFor = 8;
    private const float TooClose = 15;

    /// <param name="dice">0 to 1.</param>
    /// <returns>Raid time at which a group sets off, or null when it came too late to leave at all.</returns>
    public static float? LeaveAt(float raidLength, float arrived, float dice, ExitSettings settings)
    {
        float begin = Begin(raidLength, settings);
        float latest = Math.Max(raidLength - settings.LastStart, begin + ((raidLength - begin) / 4));
        float time = IsLate(raidLength, arrived, settings)
            ? Math.Max(begin, Math.Min(arrived + settings.LateStay, Math.Max(latest, arrived + settings.LeastStay)))
            : begin + ((latest - begin) * Math.Clamp(dice, 0, 1));
        return time >= raidLength ? null : time;
    }

    /// <summary>Seconds at the exit before the bot is gone. It can be shot there, like a player.</summary>
    public static float Wait(float exitTime, ExitSettings settings) => Math.Clamp(exitTime, settings.ShortestWait, settings.LongestWait);

    /// <summary>An exit that is open goes before one that needs a switch first, however far it is.</summary>
    /// <param name="canOpen">Closed exits that the bot can open with a switch.</param>
    /// <returns>Index of the exit, or -1.</returns>
    public static int Choose(IReadOnlyList<Vec3> exits, Func<int, bool> isOpen, Func<int, bool> canOpen, Vec3 from, Func<float> dice)
    {
        int open = Choose(exits, isOpen, from, dice);
        return open >= 0 ? open : Choose(exits, canOpen, from, dice);
    }

    /// <summary>A near exit is likelier, but not certain.</summary>
    /// <returns>Index of the exit, or -1.</returns>
    public static int Choose(IReadOnlyList<Vec3> exits, Func<int, bool> isOpen, Vec3 from, Func<float> dice)
    {
        int best = -1;
        float highest = 0;
        for (int i = 0; i < exits.Count; i++)
        {
            float score = isOpen(i) ? (0.6f + (0.8f * dice())) / (50 + from.DistanceTo(exits[i])) : 0;
            if (score > highest)
            {
                highest = score;
                best = i;
            }
        }

        return best;
    }
}
