using System;
using OpenTK.Mathematics;

namespace TrainzLab.Engine.Surveyor.SceneIntegration;

public readonly record struct SurveyorWorldRay(Vector3 Origin,Vector3 Direction)
{
    public SurveyorWorldRay Normalized()
    {
        if(!Finite(Origin)||!Finite(Direction)||!float.IsFinite(Direction.LengthSquared)||Direction.LengthSquared<1e-12f)throw new ArgumentException("Invalid scene pick ray.");
        return new(Origin,Vector3.Normalize(Direction));
    }
    internal static bool Finite(Vector3 p)=>float.IsFinite(p.X)&&float.IsFinite(p.Y)&&float.IsFinite(p.Z);
    /// <summary>Use actual desktop Camera matrices/physical viewport pixels.
    /// No fixed FOV, synthetic world plane or phone coordinate conversion.</summary>
    public static SurveyorWorldRay FromCamera(Camera camera,Vector2 pixel,Vector2 viewportOrigin,Vector2 viewportSize)
    {
        if(!float.IsFinite(pixel.X)||!float.IsFinite(pixel.Y)||!float.IsFinite(viewportOrigin.X)||!float.IsFinite(viewportOrigin.Y)||!float.IsFinite(viewportSize.X)||!float.IsFinite(viewportSize.Y)||viewportSize.X<=0||viewportSize.Y<=0)throw new ArgumentException("Invalid scene viewport.");
        float x=2*(pixel.X-viewportOrigin.X)/viewportSize.X-1,y=1-2*(pixel.Y-viewportOrigin.Y)/viewportSize.Y;
        var inverse=Matrix4.Invert(camera.ViewMatrix*camera.ProjectionMatrix(viewportSize.X/viewportSize.Y));
        var far=Vector4.TransformRow(new Vector4(x,y,1,1),inverse);
        if(!float.IsFinite(far.W)||MathF.Abs(far.W)<1e-10f)throw new ArgumentException("Unprojected point is at infinity.");
        Vector3 world=new(far.X/far.W,far.Y/far.W,far.Z/far.W);
        return new SurveyorWorldRay(camera.Position,world-camera.Position).Normalized();
    }
}
