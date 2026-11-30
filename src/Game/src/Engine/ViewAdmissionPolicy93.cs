using OpenTK.Mathematics;

namespace TrainzLab.Engine;

internal static class ViewAdmissionPolicy93
{
    internal static float Distance(Vector3 eye,Vector3 minimum,Vector3 maximum)
    {
        float x=MathF.Max(MathF.Max(minimum.X-eye.X,0),eye.X-maximum.X);
        float y=MathF.Max(MathF.Max(minimum.Y-eye.Y,0),eye.Y-maximum.Y);
        float z=MathF.Max(MathF.Max(minimum.Z-eye.Z,0),eye.Z-maximum.Z);
        return MathF.Sqrt(x*x+y*y+z*z);
    }
    internal static bool Jump(Vector3 previous,Vector3 current,float drawDistance)
    {
        float limit=MathF.Max(250f,float.IsFinite(drawDistance)&&drawDistance>0?drawDistance*.5f:1000f);
        return (current-previous).LengthSquared>limit*limit;
    }
}
