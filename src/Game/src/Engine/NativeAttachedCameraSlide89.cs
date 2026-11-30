namespace TrainzLab.Engine;

/// <summary>Original TrainControls camera carriage traversal (native571274).
/// Coordinates are the current physical consist's along-train metres, not a
/// guessed world point. Selection publishes the desired physical member;
/// presentation advances current separately while retaining the orbit.</summary>
public static class NativeAttachedCameraSlide89
{
    public readonly record struct State(float Current,float Velocity);

    public static State Step(float current,float desired,float velocity,float seconds)
    {
        if(!float.IsFinite(current)||!float.IsFinite(desired)||!float.IsFinite(velocity)||
            !float.IsFinite(seconds)||seconds<=0)return new(current,velocity);
        float difference=desired-current;
        float travel=velocity*seconds;
        if(difference>0?travel>difference:travel<difference)
        {
            // The original overshoot branch passes +difference to CarPosition
            // Advance (whose scalar convention is negative), not -difference.
            // Preserve that source behavior rather than silently snapping.
            current-=difference;
            velocity=0;
        }
        else current+=travel;
        difference=desired-current;
        if(MathF.Abs(difference)<1f)
            return new(current,velocity*MathF.Pow(.001f,seconds));
        float requested=difference*100f;
        float square=MathF.Abs(requested);
        if(square!=0)requested*=1f/MathF.Sqrt(square);
        if(velocity<requested)
            velocity=MathF.Min(velocity+seconds*100f,requested);
        else if(requested<velocity)
            velocity=MathF.Max(velocity+seconds*(-100f),requested);
        return new(current,velocity);
    }
}
