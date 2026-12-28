namespace Outrider.Core;

/// <summary>
/// How far to follow a way that the game could search only in part. Its very end is at the edge of what one search covers, so a
/// second search to exactly that point often fails. A little before it, it works.
/// </summary>
public static class StageRules
{
    private static readonly float[] Shares = [0.85f, 0.6f, 0.35f];

    /// <param name="failures">Times in a row that the game found no way to such a point.</param>
    public static float Share(int failures) => Shares[Math.Clamp(failures, 0, Shares.Length - 1)];

    /// <summary>The point after this share of the way.</summary>
    public static Vec3 PointAt(IReadOnlyList<Vec3> corners, float share)
    {
        float length = 0;
        for (int i = 1; i < corners.Count; i++)
        {
            length += corners[i - 1].DistanceTo(corners[i]);
        }

        float left = length * share;
        for (int i = 1; i < corners.Count; i++)
        {
            Vec3 a = corners[i - 1];
            Vec3 b = corners[i];
            float part = a.DistanceTo(b);
            if (part > 0 && left <= part)
            {
                float t = left / part;
                return new Vec3(a.X + ((b.X - a.X) * t), a.Y + ((b.Y - a.Y) * t), a.Z + ((b.Z - a.Z) * t));
            }

            left -= part;
        }

        return corners[^1];
    }
}
