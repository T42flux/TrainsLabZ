namespace TrainzLab.Engine;

/// <summary>0x57f718..0x57f8fc pending spatial target consumer. A target may
/// refer to an object or area; this is not an invented AI-command queue.
/// Spatial distance and weak-reference release are owned services.</summary>
public sealed class NativeManagerPendingTarget(NativeManagerState? sharedState=null)
{
    private readonly NativeManagerState state=sharedState??new();
    public uint Object { get=>state.TargetObject; set=>state.TargetObject=value; } // +21c
    public uint Area { get=>state.TargetArea; set=>state.TargetArea=value; } // +224
    /// <summary>+0x228: minimum SPEED (native default 3.0).</summary>
    public float MinimumSpeed { get=>state.TargetMinimumSpeed; set=>state.TargetMinimumSpeed=value; }
    /// <summary>+0x22c: minimum DISTANCE (reach applies 2d+1 m).</summary>
    public float MinimumDistance { get=>state.TargetMinimumDistance; set=>state.TargetMinimumDistance=value; }
    /// <summary>The decoded absolute world pose for pose-domain targets (port producer).</summary>
    public NativeSpatialPosition? Pose { get=>state.TargetPose; set=>state.TargetPose=value; }
    public byte ExtraBrake { get=>state.ExtraBrake; set=>state.ExtraBrake=value; } // +238
    public bool Present=>Object!=0||Area!=0||Pose is not null;
    /// <summary>ReachedTarget notifications this consumer posted (verification surface).</summary>
    public long ReachedTargets { get; private set; }
    /// <summary>SlowingForTarget notifications this consumer posted.</summary>
    public long SlowingForTargets { get; private set; }

    public float Apply(float speed,float signedSpeed,NativeManagerDemandProfile profile,
        Func<float> spatialDistance,Action clearWeakReference,
        Func<string,string,bool> create,Action<string> enqueue,Action<string> release,
        Func<float,float>? librarySqrt=null)
    {
        if(!Present)return speed;
        float distance=spatialDistance();
        float threshold=MinimumDistance+1;
        float remaining=distance-MinimumDistance;
        if(!(threshold<remaining))
        {
            Object=0;clearWeakReference();Area=0;ExtraBrake=0;
            Send("ReachedTarget");return speed;
        }
        float approach=profile.ApproachSpeed(remaining,0,librarySqrt);
        // Native LE selects the approach result for equality and unordered.
        float cap=MinimumSpeed>approach?MinimumSpeed:approach;
        if(!(speed>cap))return speed;
        if(signedSpeed+5>cap && ExtraBrake==0)
        {
            ExtraBrake=1;Send("SlowingForTarget");
        }
        return cap;

        void Send(string name)
        {
            if(name=="ReachedTarget")ReachedTargets++;
            else if(name=="SlowingForTarget")SlowingForTargets++;
            bool temporary=create("Train",name);
            enqueue(name);
            if(temporary)release(name);
        }
    }
}
