namespace TrainzLab.Engine;

/// <summary>Original17ca80 constructor and17cb20 weather variation owner.
/// Setters17caf0/17cae8 write current value/rate independently; setting weather
/// does not reset its acceleration, velocity or feedback. The RNG is shared.</summary>
public sealed class NativeWeatherVariation
{
    public sealed record Snapshot(float Acceleration,float Velocity,float Value,float Rate,bool Wrap,float Feedback);
    public float Acceleration{get;private set;}
    public float Velocity{get;private set;}
    public float Value{get;private set;}
    public float Rate{get;private set;}
    public bool Wrap{get;private set;}
    public float Feedback{get;private set;}
    public void SetValue(float value)
    {if(!float.IsFinite(value))throw new InvalidDataException("Non-finite original weather value.");Value=value;}
    public void SetRate(float rate)
    {if(!float.IsFinite(rate))throw new InvalidDataException("Non-finite original weather rate.");Rate=rate;}
    public Snapshot Capture()=>new(Acceleration,Velocity,Value,Rate,Wrap,Feedback);
    public void Restore(Snapshot value)
    {
        if(!float.IsFinite(value.Acceleration)||!float.IsFinite(value.Velocity)||!float.IsFinite(value.Value)||
           !float.IsFinite(value.Rate)||!float.IsFinite(value.Feedback)||MathF.Abs(value.Acceleration)>1||MathF.Abs(value.Velocity)>1)
            throw new InvalidDataException("Invalid original weather continuation.");
        Acceleration=value.Acceleration;Velocity=value.Velocity;Value=value.Value;Rate=value.Rate;Wrap=value.Wrap;Feedback=value.Feedback;
    }
    public void Advance(float dt,NativeOriginalRandom random)=>Advance(dt,random.Range);
    public void Advance(float dt,Func<float,float,float> originalRange)
    {
        if(!float.IsFinite(dt)||dt<0)throw new ArgumentOutOfRangeException(nameof(dt));
        float step=dt*Rate;
        float noise=originalRange(-.5f,.5f)-Feedback;
        Acceleration=Math.Clamp(noise+Acceleration,-1f,1f);
        float velocityDelta=step*Acceleration;
        Velocity=Math.Clamp(Velocity+velocityDelta,-1f,1f);
        float valueDelta=step*Velocity;
        float value=Value+valueDelta;
        if(!Wrap)value=Math.Clamp(value,0f,1f);
        else
        {
            while(value<0)value+=1f;
            while(value>1)value-=1f;
        }
        Value=value;
        float centered=value-.5f;
        float feedback=centered*BitConverter.UInt32BitsToSingle(0x3ba3d70a);
        float retained=Feedback*BitConverter.UInt32BitsToSingle(0x3f7eb852);
        Feedback=feedback+retained;
    }
}
