namespace Outrider.Core;

/// <param name="NewsWithin">The one who keeps the enemy busy saw it at most this many seconds ago.</param>
/// <param name="LeastWay">Closer than this to the enemy the way is no longer round the side.</param>
public sealed record FlankSettings(
    float Nearest = 20,
    float Farthest = 80,
    float LeastHealth = 0.6f,
    float LeastTactics = 40,
    float NewsWithin = 4,
    float LongestWay = 100,
    float LeastWay = 10,
    float LongestTime = 40,
    float LookTime = 5,
    float Pause = 45);

/// <summary>One member goes round the side while another keeps the enemy busy. Contains no game calls.</summary>
public static class FlankRules
{
    /// <summary>Degrees off the line between the enemy and the one who keeps it busy, the best first.</summary>
    private static readonly float[] Angles = [75, 95, 60, 110];
    private static readonly float[] Distances = [20, 15, 25];

    public static bool Suits(float distance, float health, float tactics, FlankSettings settings) =>
        tactics >= settings.LeastTactics && health >= settings.LeastHealth && distance >= settings.Nearest && distance <= settings.Farthest;

    /// <summary>Places beside the enemy, on the side where the bot already is.</summary>
    /// <param name="dice">Chooses the side when the bot stands in line with the other one.</param>
    public static IEnumerable<Vec3> Places(Vec3 self, Vec3 helper, Vec3 enemy, float dice)
    {
        float x = helper.X - enemy.X;
        float z = helper.Z - enemy.Z;
        float length = MathF.Sqrt((x * x) + (z * z));
        if (length < 1)
        {
            yield break;
        }

        x /= length;
        z /= length;
        float off = (x * (self.Z - enemy.Z)) - (z * (self.X - enemy.X));
        float side = MathF.Abs(off) < 2 ? dice < 0.5f ? -1 : 1 : MathF.Sign(off);
        foreach (float distance in Distances)
        {
            foreach (float angle in Angles)
            {
                (float sin, float cos) = MathF.SinCos(side * angle * MathF.PI / 180);
                yield return new Vec3(enemy.X + (((x * cos) - (z * sin)) * distance), enemy.Y, enemy.Z + (((x * sin) + (z * cos)) * distance));
            }
        }
    }

    /// <summary>Not too long, and never close past the enemy.</summary>
    public static bool IsGoodWay(IReadOnlyList<Vec3> corners, Vec3 enemy, FlankSettings settings)
    {
        float length = 0;
        for (int i = 1; i < corners.Count; i++)
        {
            length += corners[i - 1].DistanceTo(corners[i]);
            if (length > settings.LongestWay || DistanceToLine(enemy, corners[i - 1], corners[i]) < settings.LeastWay)
            {
                return false;
            }
        }

        return corners.Count > 1;
    }

    /// <summary>Seen from above.</summary>
    private static float DistanceToLine(Vec3 point, Vec3 from, Vec3 to)
    {
        float x = to.X - from.X;
        float z = to.Z - from.Z;
        float square = (x * x) + (z * z);
        float along = square < 1e-4f ? 0 : Math.Clamp((((point.X - from.X) * x) + ((point.Z - from.Z) * z)) / square, 0, 1);
        float dx = from.X + (x * along) - point.X;
        float dz = from.Z + (z * along) - point.Z;
        return MathF.Sqrt((dx * dx) + (dz * dz));
    }
}
