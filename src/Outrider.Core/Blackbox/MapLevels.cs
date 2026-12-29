namespace Outrider.Core;

/// <summary>
/// Makes one floor stand out in its picture: whatever lies below it gets darker with every metre, and a thin line runs along the
/// edge where the floor ends.
/// </summary>
public static class MapLevels
{
    /// <summary>Steps, kerbs and ramps up to this many metres below still belong to the floor.</summary>
    public const float Same = 1;
    private const float OneFloor = 4;
    private const float Deep = 12;
    private const float OneFloorDown = 0.35f;
    private const float Deepest = 0.15f;

    /// <summary>A drop of this many metres from one pixel to the next is an edge. A slope is not.</summary>
    private const float Drop = 1.2f;
    private const int LineWidth = 2;
    private const float Line = 215;

    /// <summary>How bright a surface is drawn, 0 to 1.</summary>
    /// <param name="below">Metres below the floor; negative above it.</param>
    public static float Light(float below) =>
        below <= Same ? 1
        : below < OneFloor ? 1 - ((1 - OneFloorDown) * (below - Same) / (OneFloor - Same))
        : below < Deep ? OneFloorDown - ((OneFloorDown - Deepest) * (below - OneFloor) / (Deep - OneFloor))
        : Deepest;

    /// <summary>Works on one tile that is already in the picture.</summary>
    /// <param name="below">Metres below the floor for each pixel of the tile.</param>
    /// <param name="gain">The picture gets this much brighter later, and the line should not.</param>
    public static void Apply(ReadOnlySpan<float> below, int size, Span<byte> picture, int pictureWidth, int left, int bottom, float gain)
    {
        var line = (byte)Math.Clamp(Line / gain, 1, 255);
        for (int y = 0; y < size; y++)
        {
            int to = ((bottom + y) * pictureWidth + left) * 3;
            for (int x = 0; x < size; x++, to += 3)
            {
                if (picture[to] == 0)
                {
                    continue;
                }

                float own = below[y * size + x];
                if (own <= Same && IsEdge(below, size, x, y, own))
                {
                    picture[to] = picture[to + 1] = picture[to + 2] = line;
                    continue;
                }

                float light = Light(own);
                for (int c = 0; c < 3 && light < 1; c++)
                {
                    picture[to + c] = (byte)Math.Max(picture[to + c] * light, 1);
                }
            }
        }
    }

    /// <summary>Where nothing was drawn, the distance is that of the end of the view, so it counts as a drop too.</summary>
    private static bool IsEdge(ReadOnlySpan<float> below, int size, int x, int y, float own)
    {
        for (int step = 1; step <= LineWidth; step++)
        {
            if ((x >= step && below[y * size + x - step] - own > Drop && below[y * size + x - step] > Same)
                || (x + step < size && below[y * size + x + step] - own > Drop && below[y * size + x + step] > Same)
                || (y >= step && below[(y - step) * size + x] - own > Drop && below[(y - step) * size + x] > Same)
                || (y + step < size && below[(y + step) * size + x] - own > Drop && below[(y + step) * size + x] > Same))
            {
                return true;
            }
        }

        return false;
    }
}
