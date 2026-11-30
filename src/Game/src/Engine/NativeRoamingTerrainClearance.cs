using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Original 0x862448 bounds and 0x103d48 terrain maximum: an exact
/// lower-corner 5m lattice over a square, with missing boards omitted. Sector
/// normalization precedes each offset, rather than folding into global floats.</summary>
public static class NativeRoamingTerrainClearance
{
    public static IEnumerable<(uint Sector, Vector3 Local)> Points(
        uint sector, Vector3 local, float radius)
    {
        if (!float.IsFinite(radius) || radius < 0f ||
            !float.IsFinite(local.X) || !float.IsFinite(local.Y)) yield break;
        float lowerX=local.X-radius,lowerY=local.Y-radius;
        float width=(local.X+radius)-lowerX,depth=(local.Y+radius)-lowerY;
        var lower=NativeTerrainProjection.Normalize(sector,new(lowerX,lowerY,0f));
        for(float y=0f;y<=depth;y+=5f)
            for(float x=0f;x<=width;x+=5f)
                yield return NativeTerrainProjection.Normalize(lower.Sector,
                    new(lower.Local.X+x,lower.Local.Y+y,0f));
    }

    public static float? Maximum(uint sector, Vector3 local, float radius,
        Func<uint,Vector3,float?> height)
    {
        float? maximum=null;
        foreach(var point in Points(sector,local,radius))
            if(height(point.Sector,point.Local) is float value && float.IsFinite(value))
                maximum=maximum is float previous?MathF.Max(previous,value):value;
        return maximum;
    }

    public static (uint Sector,Vector3 Local) FromRenderer(Vector3 eye)
        => NativeTerrainProjection.Normalize(0,new(eye.X,-eye.Z,eye.Y));
}
