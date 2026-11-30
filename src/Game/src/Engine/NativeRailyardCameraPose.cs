using System.Numerics;

namespace TrainzLab.Engine;

/// <summary>MenuCollect0x37a6c8 and oCameraExternal0x551458. Source positions
/// use(x,y,z); this renderer uses(x,z,-y). Euler0xb02f9c and vector0x13023c
/// were executed from the original ARM image to verify the offset convention.</summary>
public readonly record struct NativeRailyardCameraPose(Vector3 Target,Vector3 Eye,
    float Yaw,float Pitch,float Distance)
{
    public static NativeRailyardCameraPose Evaluate(float fraction,float zoom,float length)
    {
        if(!float.IsFinite(fraction)||!float.IsFinite(zoom)||!float.IsFinite(length)||length<0)
            throw new ArgumentOutOfRangeException(nameof(fraction));
        while(fraction < -1)fraction+=2;
        while(fraction > 1)fraction-=2;
        zoom=Math.Clamp(zoom,1,20);
        float abs=MathF.Abs(fraction),q=Math.Clamp((abs-.1f)/.8f,0,1);
        // Original multiplies to float before imported cos(double).
        float sourceY=(float)Math.Cos((double)(q*MathF.PI))*length*.5f;
        float folded=abs<.5f?(abs+abs)*.5f:abs==.5f?.5f:
            ((1-abs)+(1-abs))*-.5f+1;
        if(fraction<0)folded=-folded;
        float yaw=(folded+.5f)*MathF.PI,pitch=zoom<6?(6-zoom)*-.19f:0,
            distance=MathF.Max(zoom,6),horizontal=distance*MathF.Cos(pitch);
        Vector3 target=new(0,2,-sourceY);
        Vector3 offset=new(horizontal*MathF.Cos(yaw),-distance*MathF.Sin(pitch),-horizontal*MathF.Sin(yaw));
        return new(target,target+offset,yaw,pitch,distance);
    }
}
