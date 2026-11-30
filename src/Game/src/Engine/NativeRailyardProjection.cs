using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Original MenuCollect context3ebc48 passes float45 to9b02a4.
/// That API takes radians and evaluates tanf(angle*.5), not degrees. Preserve
/// the actual source frustum, including this unusual argument convention.</summary>
public static class NativeRailyardProjection
{
    public const float SourceAngle=45f;
    private static readonly float Tangent=MathF.Tan(SourceAngle*.5f);
    public static float VerticalFovDegrees=>MathHelper.RadiansToDegrees(2*MathF.Atan(Tangent));
    public static Matrix4 Create(float aspect,float near,float far)
    {
        if(!float.IsFinite(aspect)||aspect<=0||!float.IsFinite(near)||near<=0||!float.IsFinite(far)||far<=near)
            throw new ArgumentOutOfRangeException(nameof(aspect));
        float height=near*Tangent;height+=height;
        float width=height*aspect;
        return Matrix4.CreatePerspectiveOffCenter(-width*.5f,width*.5f,-height*.5f,height*.5f,near,far);
    }
}
