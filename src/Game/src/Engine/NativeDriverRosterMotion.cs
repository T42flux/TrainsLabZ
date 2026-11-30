namespace TrainzLab.Engine;

/// <summary>Original INewDriverBar448ebc position/velocity/float-clock prefix.
/// One update consumes ceil(min(elapsed/.03,10)) displacement steps. It does
/// not substitute a fade, interpolation curve or frame-independent spring.</summary>
public sealed class NativeDriverRosterMotion
{
    public float Position {get;private set;}
    public float Velocity {get;private set;}
    public float Edge {get;private set;}
    public NativeDriverRosterMotion(float position,float velocity,float edge)
    {Position=position;Velocity=velocity;Edge=edge;}
    public void Advance(float clock,float target)
    {
        if(!float.IsFinite(clock)||!float.IsFinite(target))throw new ArgumentOutOfRangeException(nameof(clock));
        float steps=(clock-Edge)/.03f;
        if(steps<=0)return;
        Edge=Edge+steps*.03f;
        if(steps>10)steps=10;
        while(steps>0)
        {
            steps-=1;
            if(target==Position){Velocity=0;continue;}
            float projected=Position+Velocity*MathF.Abs(Velocity);
            if(projected<=target)
            {if(projected<target)Velocity+=1;}
            else Velocity-=1;
            if(Position<=target)
            {Position+=Velocity;if(Position>target)Position=target;}
            else
            {Position+=Velocity;if(Position<target)Position=target;}
        }
    }
}
