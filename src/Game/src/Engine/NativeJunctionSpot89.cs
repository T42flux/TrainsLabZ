using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Native3660dc spot tint. Active means the original MapObjectInteriorCameraTarget
/// byte+8, never hover, selected branch, lock state or a fabricated expiry timer.</summary>
public static class NativeJunctionSpot89
{
    public static Vector4 Tint(float objectVisibility,bool cameraTargetActive,float sourceClock)
    {
        if(!cameraTargetActive)return new(1,0,0,.1f*objectVisibility);
        float pulse = Pulse(sourceClock);
        return new(.3f*pulse,1,.3f*pulse,(.1f+.5f*pulse)*objectVisibility);
    }

    internal static Vector4 RasterSelectedArrowTint98(float objectVisibility, float sourceClock)
    {
        float pulse = Pulse(sourceClock);
        return Pack(new(.3f * pulse, 1f, .3f * pulse, (.25f + .5f * pulse) * objectVisibility));
    }

    private static float Pulse(float sourceClock) => (float)System.Math.Sin(sourceClock * 4f) * .5f + .5f;
    /// <summary>Originala5c100 packs before the source draw. Channel order1/2
    /// differs by renderer, but each logical channel truncates to its byte.</summary>
    public static Vector4 RasterTint(float objectVisibility,bool cameraTargetActive,float sourceClock)
    {
        return Pack(Tint(objectVisibility,cameraTargetActive,sourceClock));
    }

    private static Vector4 Pack(Vector4 value)
    {
        static float Byte(float v)
        {
            float clamped=v>0?(v<1?v:1):0;
            return (int)(clamped*255f)/255f;
        }
        return new(Byte(value.X),Byte(value.Y),Byte(value.Z),Byte(value.W));
    }
}
