using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Original 0x18c698: cap the measured velocity at 27.77, then retain
/// 0.7 of the previous velocity and add 0.3 of the new sample. Used by both
/// original source and listener paths; this is not a pitch multiplier.</summary>
internal struct SpatialMotion93
{
    internal const float MaximumSampleSpeed=27.77f;
    private bool _ready;
    private Vector3 _position;
    internal Vector3 Velocity {get;private set;}

    internal void Reset(Vector3 position)
    {_position=position;Velocity=Vector3.Zero;_ready=Finite(position);}

    internal Vector3 Advance(Vector3 position,float seconds)
    {
        if(!_ready||!Finite(position)||!float.IsFinite(seconds))
        {Reset(position);return Velocity;}
        // The original setters sample the position even when time has not advanced.
        if(seconds>0f)Velocity=Filter(Velocity,_position,position,seconds);
        _position=position;
        return Velocity;
    }

    internal static Vector3 Filter(Vector3 velocity,Vector3 previous,Vector3 position,float seconds)
    {
        if(!Finite(velocity)||!Finite(previous)||!Finite(position)||!float.IsFinite(seconds)||seconds<=0)return Vector3.Zero;
        Vector3 sample=(position-previous)/seconds;
        if(!Finite(sample))return Vector3.Zero;
        // Calculate the norm in double only to keep invalid/overflowing camera
        // input out of OpenAL. Normal finite inputs retain the original float law.
        float squared=sample.LengthSquared;
        if(float.IsFinite(squared))
        {
            float speed=MathF.Sqrt(squared);
            if(speed>MaximumSampleSpeed)sample*=MaximumSampleSpeed/speed;
        }
        else
        {
            double speed=Math.Sqrt((double)sample.X*sample.X+(double)sample.Y*sample.Y+(double)sample.Z*sample.Z);
            sample*=(float)(MaximumSampleSpeed/speed);
        }
        return velocity*.7f+sample*.3f;
    }

    private static bool Finite(Vector3 p)=>float.IsFinite(p.X)&&float.IsFinite(p.Y)&&float.IsFinite(p.Z);
}
