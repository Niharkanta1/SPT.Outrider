namespace Outrider.Core;

/// <param name="Earliest">Part of the raid before which nobody leaves.</param>
/// <param name="LastStart">Seconds before the end of the raid by which everybody who can is on the way.</param>
/// <param name="LeastStay">Seconds that a bot stays at least after it came.</param>
public sealed record ExitSettings(float Earliest = 0.3f, float LastStart = 480, float LeastStay = 720, float ShortestWait = 5, float LongestWait = 30);

/// <summary>When bots go home, and by which exit.</summary>
public static class ExitRules
{
    /// <summary>One way out may be too far or closed, so bots try some others before they stay.</summary>
    public const int MostTries = 3;

    /// <param name="dice">0 to 1. More bots leave late than early.</param>
    /// <returns>Raid time at which a group sets off, or null when it came too late to leave at all.</returns>
    public static float? LeaveAt(float raidLength, float arrived, float dice, ExitSettings settings)
    {
        float earliest = Math.Max(raidLength * settings.Earliest, arrived + settings.LeastStay);
        float latest = raidLength - settings.LastStart;
        return earliest > latest ? null : earliest + ((latest - earliest) * MathF.Sqrt(Math.Clamp(dice, 0, 1)));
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
