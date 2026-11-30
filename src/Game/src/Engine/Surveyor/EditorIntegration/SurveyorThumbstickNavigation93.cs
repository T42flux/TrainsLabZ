using System;
using OpenTK.Mathematics;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

/// <summary>Port adapter for the two real UI-owned touch sticks. Axes are
/// normalized producer samples, not inferred mouse input. It owns neither touch
/// capture nor paint, and cannot activate a Driver/F20 camera.</summary>
public static class SurveyorThumbstickNavigation93
{
    public static Vector2 Axes(Vector2 sample)
    {
        if(!float.IsFinite(sample.X)||!float.IsFinite(sample.Y))return Vector2.Zero;
        return sample.LengthSquared>1?Vector2.Normalize(sample):sample;
    }
    // Positive move.Y means forward; positive move.X means right. Look uses
    // positive X=turn right, positive Y=look down, just like ApplyMouseDelta.
    public static Vector3 Movement(Camera camera,Vector2 sample)
    {
        ArgumentNullException.ThrowIfNull(camera);var axes=Axes(sample);
        return camera.Right*axes.X+camera.Forward*axes.Y;
    }
    public static Vector2 LookDelta(Vector2 sample,float seconds)
        =>!float.IsFinite(seconds)||seconds<=0?Vector2.Zero:Axes(sample)*(180f*Math.Clamp(seconds,0,.1f));
}
