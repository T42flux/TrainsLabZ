using OpenTK.Mathematics;

namespace TrainzLab.Engine;

internal static class MapTransitionMath93
{
    // New port interaction, not a recovered original Map transition. Native
    // large-range roaming reaches its top-down pitch at500m; blend after that.
    internal const float TopDownRadius=500f;
    internal const float PortMapRadius=1000f;
    internal static float Opacity(float radius)
    {
        if(!float.IsFinite(radius))return 0;
        float t=Math.Clamp((radius-TopDownRadius)/(PortMapRadius-TopDownRadius),0,1);
        return t*t*(3-2*t);
    }
    internal static float MapScale(float verticalHeight,float effectiveFovDegrees,float uiHeight,float density)
    {
        if(!float.IsFinite(verticalHeight)||verticalHeight<=0||!float.IsFinite(effectiveFovDegrees)||
            effectiveFovDegrees<=0||effectiveFovDegrees>=179||!float.IsFinite(uiHeight)||uiHeight<=0||
            !float.IsFinite(density)||density<=0)throw new ArgumentOutOfRangeException(nameof(verticalHeight));
        float pixelsPerMetre=uiHeight/(2*verticalHeight*MathF.Tan(MathHelper.DegreesToRadians(effectiveFovDegrees)*.5f));
        return pixelsPerMetre*640/density;
    }
    internal static float Height(float scale,float effectiveFovDegrees,float uiHeight,float density)
    {
        if(!float.IsFinite(scale)||scale<=0)throw new ArgumentOutOfRangeException(nameof(scale));
        // Same perspective/map units, inverted without guessed native distance units.
        return MapScale(1,effectiveFovDegrees,uiHeight,density)/scale;
    }
    internal static float Heading(float cameraYaw)=>-cameraYaw;
    internal static float? Terrain(float? actual,float flatPlane,float opacity)
    {
        if(!float.IsFinite(flatPlane))return actual;
        float weight=1-Math.Clamp(float.IsFinite(opacity)?opacity:0,0,1);
        return actual is{} height&&float.IsFinite(height)?flatPlane+(height-flatPlane)*weight:flatPlane;
    }
    internal static float SafeTopDownPitch=>-MathF.PI*.5f+.0001f;
    internal static Matrix4 StableView(Vector3 eye,float yaw,float pitch)
    {
        Vector3 forward=new(MathF.Cos(pitch)*MathF.Cos(yaw),MathF.Sin(pitch),MathF.Cos(pitch)*MathF.Sin(yaw));
        // At large coordinates eye+forward can round away the tiny horizontal
        // component of a top-down view. Build direction at the origin first.
        return Matrix4.CreateTranslation(-eye)*Matrix4.LookAt(Vector3.Zero,forward,Vector3.UnitY);
    }
}
