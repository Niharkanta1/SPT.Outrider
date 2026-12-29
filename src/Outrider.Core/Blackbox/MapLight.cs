namespace Outrider.Core;

/// <summary>
/// Turns the plain colours and the directions of surfaces into a picture with a soft light of our own, so that maps look the
/// same at any time of day and in any weather.
/// </summary>
public static class MapLight
{
    private const float Shade = 0.45f;
    private const float Bright = 175;
    private const float MostGain = 3.5f;
    private const byte Nothing = 18;
    private const float Faint = 0.12f;

    /// <summary>Towards the light: from above and the north-west, as on printed maps.</summary>
    private static readonly (float X, float Y, float Z) Sun = (-0.42f, 0.80f, 0.42f);

    /// <summary>Puts one square tile into the picture. A pixel where nothing was drawn stays black.</summary>
    /// <param name="colours">Red, green, blue and something else for each pixel.</param>
    /// <param name="directions">The direction of the surface, 0 to 255 for -1 to 1, in the same order.</param>
    /// <param name="picture">Red, green and blue for each pixel.</param>
    public static void Place(ReadOnlySpan<byte> colours, ReadOnlySpan<byte> directions, int size, Span<byte> picture, int pictureWidth, int left, int bottom)
    {
        for (int y = 0; y < size; y++)
        {
            int to = ((bottom + y) * pictureWidth + left) * 3;
            for (int from = y * size * 4, end = from + size * 4; from < end; from += 4, to += 3)
            {
                float x = directions[from] / 127.5f - 1, up = directions[from + 1] / 127.5f - 1, z = directions[from + 2] / 127.5f - 1;
                bool empty = directions[from] + directions[from + 1] + directions[from + 2] == 0;
                float light = Shade + (1 - Shade) * Math.Max(0, x * Sun.X + up * Sun.Y + z * Sun.Z);
                for (int c = 0; c < 3; c++)
                {
                    picture[to + c] = empty ? (byte)0 : (byte)Math.Clamp(colours[from + c] * light, 1, 255);
                }
            }
        }
    }

    /// <summary>How much brighter the picture must be. Floors use the number of the picture from outside, so they match.</summary>
    public static float Gain(ReadOnlySpan<byte> picture)
    {
        var counts = new int[256];
        int drawn = 0;
        for (int i = 0; i < picture.Length; i += 3)
        {
            int most = Math.Max(picture[i], Math.Max(picture[i + 1], picture[i + 2]));
            if (most > 0)
            {
                counts[most]++;
                drawn++;
            }
        }

        if (drawn == 0)
        {
            return 1;
        }

        int level = 255;
        for (int above = counts[255]; level > 1 && above < drawn / 10; above += counts[level])
        {
            level--;
        }

        return Math.Clamp(Bright / level, 1, MostGain);
    }

    /// <param name="outside">The finished picture from outside, which shows faintly where a floor has nothing.</param>
    /// <returns>The share of the picture that was drawn, 0 to 1.</returns>
    public static float Finish(Span<byte> picture, float gain, ReadOnlySpan<byte> outside = default)
    {
        var table = new byte[256];
        for (int i = 0; i < 256; i++)
        {
            table[i] = (byte)Math.Min(i * gain, 255);
        }

        int drawn = 0;
        for (int i = 0; i < picture.Length; i += 3)
        {
            bool empty = picture[i] == 0;
            drawn += empty ? 0 : 1;
            for (int c = 0; c < 3; c++)
            {
                picture[i + c] = !empty ? table[picture[i + c]] : outside.IsEmpty ? Nothing : (byte)(Nothing + (outside[i + c] * Faint));
            }
        }

        return picture.Length == 0 ? 0 : drawn / (picture.Length / 3f);
    }
}
