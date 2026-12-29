namespace Outrider.Core;

/// <summary>A box on the map, turned by its three directions, each of length 1.</summary>
/// <param name="Kind">"mines" or "snipers".</param>
public sealed record DangerBox(Vec3 Centre, Vec3 Right, Vec3 Up, Vec3 Forward, Vec3 Half, string Kind = "mines")
{
    /// <summary>Its corners seen from above, as x and z one after another, always in the same direction of turn.</summary>
    public float[] Outline()
    {
        var corners = new List<(float X, float Z)>();
        for (int i = 0; i < 8; i++)
        {
            float r = (i & 1) == 0 ? -Half.X : Half.X, u = (i & 2) == 0 ? -Half.Y : Half.Y, f = (i & 4) == 0 ? -Half.Z : Half.Z;
            corners.Add((MathF.Round(Centre.X + Right.X * r + Up.X * u + Forward.X * f, 1), MathF.Round(Centre.Z + Right.Z * r + Up.Z * u + Forward.Z * f, 1)));
        }

        // From the leftmost corner always on to the one that has all others on its left.
        corners = [.. corners.Distinct().Order()];
        var outline = new List<(float X, float Z)>();
        (float X, float Z) at = corners[0];
        do
        {
            outline.Add(at);
            (float X, float Z) next = corners.First(corner => corner != at || corners.Count == 1);
            foreach ((float X, float Z) other in corners)
            {
                float turn = (next.X - at.X) * (other.Z - at.Z) - (next.Z - at.Z) * (other.X - at.X);
                if (turn < 0 || (turn == 0 && Far(other) > Far(next)))
                {
                    next = other;
                }
            }

            at = next;
            float Far((float X, float Z) corner) => (corner.X - outline[^1].X) * (corner.X - outline[^1].X) + (corner.Z - outline[^1].Z) * (corner.Z - outline[^1].Z);
        }
        while (at != corners[0] && outline.Count < corners.Count);
        return outline.Count < 3 ? [] : [.. outline.SelectMany(corner => new[] { corner.X, corner.Z })];
    }

    /// <summary>True when any part of the way from one point to the other is in the box or closer to it than <paramref name="margin"/>.</summary>
    public bool Meets(Vec3 from, Vec3 to, float margin)
    {
        Vec3 a = ToBox(from);
        Vec3 b = ToBox(to);
        float enter = 0;
        float leave = 1;
        return Cut(a.X, b.X, Half.X + margin, ref enter, ref leave)
            && Cut(a.Y, b.Y, Half.Y + margin, ref enter, ref leave)
            && Cut(a.Z, b.Z, Half.Z + margin, ref enter, ref leave);
    }

    private Vec3 ToBox(Vec3 point)
    {
        var from = new Vec3(point.X - Centre.X, point.Y - Centre.Y, point.Z - Centre.Z);
        return new Vec3(Dot(from, Right), Dot(from, Up), Dot(from, Forward));
    }

    private static float Dot(Vec3 a, Vec3 b) => (a.X * b.X) + (a.Y * b.Y) + (a.Z * b.Z);

    /// <summary>Shortens the part of the way that is between the two sides of the box.</summary>
    private static bool Cut(float a, float b, float half, ref float enter, ref float leave)
    {
        float along = b - a;
        if (MathF.Abs(along) < 1e-5f)
        {
            return MathF.Abs(a) <= half;
        }

        float first = (-half - a) / along;
        float second = (half - a) / along;
        enter = MathF.Max(enter, MathF.Min(first, second));
        leave = MathF.Min(leave, MathF.Max(first, second));
        return enter <= leave;
    }
}

/// <summary>Minefields and places under fire from the edge of the map. The navigation data leads straight through them.</summary>
public sealed class DangerMap(IReadOnlyList<DangerBox> boxes)
{
    /// <summary>Bots do not walk exactly along their way.</summary>
    public const float WalkMargin = 2;

    public static DangerMap None { get; } = new([]);

    public int Count => boxes.Count;

    public IReadOnlyList<DangerBox> Boxes => boxes;

    public bool IsNear(Vec3 place, float margin) => Meets(place, place, margin);

    public bool Meets(Vec3 from, Vec3 to, float margin)
    {
        foreach (DangerBox box in boxes)
        {
            if (box.Meets(from, to, margin))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>True when a way leads into danger. A bot that already stands in it may walk out.</summary>
    public bool Blocks(IReadOnlyList<Vec3> way)
    {
        bool safe = false;
        for (int i = 0; i < way.Count; i++)
        {
            bool danger = i > 0 && safe ? Meets(way[i - 1], way[i], WalkMargin) : IsNear(way[i], WalkMargin);
            if (safe && danger)
            {
                return true;
            }

            safe = !danger;
        }

        return way.Count > 0 && !safe;
    }
}
