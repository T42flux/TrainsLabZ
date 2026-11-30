using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public readonly record struct NativeSectorPoint(uint Sector, Vector3 Position);

/// <summary>Ordinary port bisector 0x5ffad8 and normalization 0x5ff9d4.
/// Inputs are native (east, north, height) vectors in one coordinate sector.
/// Port selection and special bridge/control branches belong to the caller.</summary>
public static class NativePortDirection
{
    public const float MinimumNormalizationLength = .1f;

    public static Vector3 FromPoints(Vector3 port, Vector3 own, Vector3 other)
        => Normalize(Normalize(other - own) + Normalize(own - port));

    public static Vector3 FromPoints(NativeSectorPoint port, NativeSectorPoint own, NativeSectorPoint other)
        => Normalize(Normalize(Difference(other, own)) + Normalize(Difference(own, port)));

    /// <summary>0x864878: shift the second local point into the first sector
    /// before subtraction, preserving the original binary32 rounding order.</summary>
    public static Vector3 Difference(NativeSectorPoint a, NativeSectorPoint b)
    {
        const float sectorSize = 720f;
        int east = (short)b.Sector - (short)a.Sector;
        int north = (short)(b.Sector >> 16) - (short)(a.Sector >> 16);
        float x = b.Position.X + east * sectorSize;
        float y = b.Position.Y + north * sectorSize;
        float z = b.Position.Z + 0f;
        return new(a.Position.X - x, a.Position.Y - y, a.Position.Z - z);
    }

    private static Vector3 Normalize(Vector3 vector)
    {
        float square = vector.Y * vector.Y;
        square += vector.X * vector.X;
        square += vector.Z * vector.Z;
        if (square == 0f) return vector;
        float length = square * (1f / MathF.Sqrt(square));
        if (!(length > MinimumNormalizationLength)) return vector;
        return new(vector.X / length, vector.Y / length, vector.Z / length);
    }
}
