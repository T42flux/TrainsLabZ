namespace TrainzLab.Engine;

/// <summary>Original spatial position at object +0x68. Sector indices are
/// signed 16-bit values; offsets are binary32, with Z denoting height.</summary>
public readonly record struct NativeSpatialPosition(short SectorX, short SectorY,
    float X, float Y, float Z);

/// <summary>ANG1 0x864878 sector delta, 0x4cd6ac object distance and
/// 0x4cd920 ordered member minimum. Weak/area position owners stay explicit.</summary>
public static class NativeManagerTargetDistance
{
    public static (float X, float Y, float Z) Delta(NativeSpatialPosition target,
        NativeSpatialPosition member)
    {
        float ySector = (float)(member.SectorY - target.SectorY) * 720f;
        float y = member.Y + ySector;
        float xSector = (float)(member.SectorX - target.SectorX) * 720f;
        float x = member.X + xSector;
        float z = member.Z + 0f;
        return (target.X - x, target.Y - y, target.Z - z);
    }

    public static float ObjectDistance(NativeSpatialPosition target,
        NativeSpatialPosition member, Func<float,float>? librarySqrt = null)
    {
        var delta = Delta(target, member);
        float sum = delta.Y * delta.Y;
        float xSquared = delta.X * delta.X;
        sum += xSquared;
        float zSquared = delta.Z * delta.Z;
        sum += zSquared;
        float inverse;
        if (sum == 0) inverse = 0;
        else
        {
            float root = MathF.Sqrt(sum);
            if (float.IsNaN(root)) root = librarySqrt is null
                ? throw new InvalidOperationException("Android sqrtf service required.")
                : librarySqrt(sum);
            inverse = 1f / root;
        }
        return sum * inverse;
    }

    public static float Minimum<T>(IEnumerable<T> orderedMembers, Func<T,float> distance)
    {
        float minimum = -1;
        foreach (T member in orderedMembers)
        {
            float candidate = distance(member);
            if (minimum > candidate || minimum < 0) minimum = candidate;
        }
        return minimum;
    }
}
