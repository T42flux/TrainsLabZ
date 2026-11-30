namespace TrainzLab.Engine;

/// <summary>Original IMiniMap/lyrDriverHUD entry units. The base Map starts at
/// scale160 and heading pi (3c0070); HUD constructors447b40/4467c4 retain a
/// distance1000. SetMapView4430a8 converts that retained distance on entry and
/// stores the inverse conversion on exit. Source conversions3b6f38/3b6fa0
/// query the current logical display height rather than a captured constant.</summary>
public static class NativeMapLifecycle
{
    public const float InitialScale=160f;
    public const float InitialHeading=3.14159274f;
    public const float InitialRetainedDistance=1000f;

    public static float ConvertDistanceScale(float sourceDisplayHeight,float distanceOrScale)
    {
        if(!float.IsFinite(sourceDisplayHeight)||sourceDisplayHeight<=0f)
            throw new ArgumentOutOfRangeException(nameof(sourceDisplayHeight));
        if(!float.IsFinite(distanceOrScale)||distanceOrScale<=0f)
            throw new ArgumentOutOfRangeException(nameof(distanceOrScale));
        // Preserve the original separate binary32 multiply/add/multiply/divide.
        float heightTerm=sourceDisplayHeight*.22f;
        float numerator=(630f+heightTerm)*768f;
        return numerator/distanceOrScale;
    }
}
