namespace TrainzLab.Engine;

/// <summary>Original 0x56b410/4b0/5a0 cached member averages and 0x56b640
/// approach-speed arithmetic. Member order, specification fields and invalidation
/// belong to the caller. This does not substitute a route-wide speed cap.</summary>
public sealed class NativeManagerDemandProfile(NativeManagerState? sharedState=null)
{
    private readonly NativeManagerState state=sharedState??new();
    public float Clearance { get=>state.Clearance; set=>state.Clearance=value; } // +2c4
    public float BrakingSpan { get=>state.BrakingSpan; set=>state.BrakingSpan=value; } // +2c8
    public float SpeedFactor { get=>state.SpeedFactor; set=>state.SpeedFactor=value; } // +2cc
    public double WeightedMass { get=>state.WeightedMass; set=>state.WeightedMass=value; } // +230
    public readonly record struct Member(float Clearance,float BrakingSpan,float SpeedFactor);
    public IReadOnlyList<Member> Members { get; set; }=Array.Empty<Member>();

    private float Average(float cached,int field,float empty)
    {
        // ARM BLE also recomputes an unordered cache (N != V).
        if(cached>0)return cached;
        float sum=0;
        foreach(var m in Members)sum+=field==0?m.Clearance:field==1?m.BrakingSpan:m.SpeedFactor;
        return Members.Count==0?empty:sum/(float)Members.Count;
    }
    public float GetClearance()=>Clearance=Average(Clearance,0,5);
    public float GetBrakingSpan()=>BrakingSpan=Average(BrakingSpan,1,20);
    public float GetSpeedFactor()=>SpeedFactor=Average(SpeedFactor,2,.5f);

    public float ApproachSpeed(float distance,float target,Func<float,float>? librarySqrt=null)
    {
        // HI admits NaN at the entry comparison; GT/MI below remain ordered.
        if(distance<=0)return target;
        float span=GetBrakingSpan();bool minimumOne=false;
        if(distance>span && target<1){distance-=span;minimumOne=true;}
        double deceleration=.5;
        if(WeightedMass>500000d)deceleration=.5/(WeightedMass/500000d);
        float targetSquare=target*target;
        double twice=deceleration+deceleration;
        double squareDistance=(double)targetSquare/twice;
        double total=(double)distance+squareDistance;
        double energy=total*deceleration;
        float radicand=(float)(energy+energy);
        float speed=MathF.Sqrt(radicand);
        if(float.IsNaN(speed) && librarySqrt is not null)speed=librarySqrt(radicand);
        if(minimumOne)return speed<1?1:speed;
        if(!(target<1))return speed;
        return speed>1?1:speed;
    }

    public float AdjustSpeed(float speed)
    {
        float adjusted=GetSpeedFactor()*speed;
        // ARM PL after VCMP selects unordered as well as >=.
        if(!(adjusted<10))return adjusted;
        return !(speed<10)?10:speed;
    }
}
