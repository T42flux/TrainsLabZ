namespace TrainzLab.Engine;

/// <summary>Explicit readable port text sizing in drawable pixels, not a
/// native raster-match claim. Nearby names stay modest; distant names shrink.
/// UI-canvas division must not apply a second unintended scale.</summary>
public static class SwitchLabelLayout921
{
    public static float PhysicalScale(float height,float preference)
    {
        if(!float.IsFinite(height)||height<=0)height=720;
        if(!float.IsFinite(preference)||preference<=0)preference=1;
        return Math.Clamp(height/720f*.9f*Math.Clamp(preference,.75f,1.4f),.75f,1.6f);
    }
    public static float LogicalScale(float height,float preference,float canvasScale)
        =>PhysicalScale(height,preference)/MathF.Max(.1f,canvasScale);
    public static float DistanceScale921(float height,float preference,float canvasScale,float distance)
    {
        if(!float.IsFinite(distance)||distance<0)distance=0;
        float perspective=MathF.Sqrt(45f/(45f+MathF.Max(0,distance-20f)));
        return LogicalScale(height,preference,canvasScale)*perspective;
    }
}
