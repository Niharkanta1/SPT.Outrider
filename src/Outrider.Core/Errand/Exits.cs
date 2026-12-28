namespace Outrider.Core;

/// <param name="FirstStart">Seconds before the end of the raid at which the first groups set off.</param>
/// <param name="LastStart">Seconds before the end of the raid by which everybody is on the way.</param>
/// <param name="Earliest">Part of the raid before which nobody leaves; counts on short raids.</param>
/// <param name="LeastStay">Seconds that a bot stays at least after it came.</param>
public sealed record ExitSettings(float FirstStart = 900, float LastStart = 600, float Earliest = 0.5f, float LeastStay = 60, float ShortestWait = 5, float LongestWait = 30);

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

    /// <summary>Raid time at which the first groups go home. Nobody who would leave again should come after it.</summary>
    public static float Begin(float raidLength, ExitSettings settings) => Math.Max(raidLength - settings.FirstStart, raidLength * settings.Earliest);

    /// <param name="dice">0 to 1.</param>
    /// <returns>Raid time at which a group sets off, or null when it came too late to leave at all.</returns>
    public static float? LeaveAt(float raidLength, float arrived, float dice, ExitSettings settings)
    {
        float begin = Begin(raidLength, settings);
        float latest = Math.Max(raidLength - settings.LastStart, begin + ((raidLength - begin) / 4));
        float time = Math.Max(begin + ((latest - begin) * Math.Clamp(dice, 0, 1)), arrived + settings.LeastStay);
        return time >= raidLength ? null : time;
    }

    /// <summary>Seconds at the exit before the bot is gone. It can be shot there, like a player.</summary>
    public static float Wait(float exitTime, ExitSettings settings) => Math.Clamp(exitTime, settings.ShortestWait, settings.LongestWait);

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
