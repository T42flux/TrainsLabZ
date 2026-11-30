using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>The horizontal snap branch of 0x604308. Its resource/composite
/// owner must explicitly select this branch; track flag 8 alone does not.</summary>
public static class NativePortAdjustment
{
    public const double DiagonalThreshold = 0.4000000059604645;

    public static Vector3 Snap(Vector3 direction)
    {
        direction = NormalizeLength(direction);
        float x = MathF.Abs(direction.X), y = MathF.Abs(direction.Y);
        if (Math.Abs((double)x - y) < DiagonalThreshold)
            return NormalizeReciprocal(new(direction.X < 0 ? -1f : 1f,
                direction.Y < 0 ? -1f : 1f, direction.Z));
        return x < y ? new(0f, direction.Y, direction.Z) : new(direction.X, 0f, direction.Z);
    }

    /// <summary>0x5ff934: positive length, square times reciprocal sqrt, division.</summary>
    public static Vector3 NormalizeLength(Vector3 value)
    {
        float square = value.Y * value.Y;
        square += value.X * value.X;
        square += value.Z * value.Z;
        if (square == 0f) return value;
        float length = square * (1f / MathF.Sqrt(square));
        return length > 0f ? new(value.X / length, value.Y / length, value.Z / length) : value;
    }

    /// <summary>0x25d330: reciprocal sqrt multiplication, including zero vectors.</summary>
    public static Vector3 NormalizeReciprocal(Vector3 value)
    {
        float square = value.Y * value.Y;
        square += value.X * value.X;
        square += value.Z * value.Z;
        float reciprocal = square == 0f ? 0f : 1f / MathF.Sqrt(square);
        return new(value.X * reciprocal, value.Y * reciprocal, value.Z * reciprocal);
    }
}
