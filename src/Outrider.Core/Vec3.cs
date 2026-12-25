namespace Outrider.Core;

/// <summary>Position value that keeps Unity types out of Core.</summary>
public readonly record struct Vec3(float X, float Y, float Z)
{
    public float DistanceTo(Vec3 other)
    {
        float x = X - other.X;
        float y = Y - other.Y;
        float z = Z - other.Z;
        return MathF.Sqrt((x * x) + (y * y) + (z * z));
    }
}
