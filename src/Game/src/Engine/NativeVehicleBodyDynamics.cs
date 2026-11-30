using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Speed stores and filtered cabin sway in original 0x547a14.
/// Lifecycle/admission gates and bogie transform production belong to callers.</summary>
public sealed class NativeVehicleBodyDynamics
{
    public float Speed { get; set; }
    public float WheelSpeed { get; set; }
    public float Lateral { get; set; }
    // Original placement precedes the post-tick speed/sway stores.
    public float RenderSpeed { get; set; }
    public float RenderLateral { get; set; }

    /// <summary>Original 0x520ff8, using the local bogie rotation and the
    /// captured (0,1,0) comparison vector. This is not an atan2 heading.</summary>
    public static float BogieHeading(Quaternion local,bool reversed)
    {
        float x2=local.X+local.X,y2=local.Y+local.Y,z2=local.Z+local.Z;
        float xx=local.X*x2,yy=local.Y*y2,zz=local.Z*z2;
        float m0=1f-(yy+zz),m3=local.X*y2-z2*local.W,m6=local.X*z2+y2*local.W;
        float axisX=reversed ? -0f : 0f,axisY=reversed ? -1f : 1f,axisZ=reversed ? -0f : 0f;
        float dot=axisY*m3;dot+=axisX*m0;dot+=axisZ*m6;
        return 0f-dot;
    }

    public void Update(float speed,float frontHeading,float rearHeading,float swayScale,float dt,int bogies=2)
    {
        RenderSpeed=Speed;RenderLateral=Lateral;
        if(MathF.Abs(speed-Speed)>.3f || MathF.Abs(speed)<.1f)
        { Speed=speed;WheelSpeed=MathF.Abs(speed); }
        if(bogies<2)return;
        float target=frontHeading-rearHeading;
        target*=WheelSpeed;target*= -.05f;target*=swayScale;
        if(target>.1f)target=.1f;
        else if(target<-.1f)target=-.1f;
        float blend=dt>1?1:dt;
        float next=(1f-blend)*Lateral;
        next+=target*blend;
        Lateral=next;
    }

    public NativeVehicleBodyDynamics Copy()=>new(){Speed=Speed,WheelSpeed=WheelSpeed,Lateral=Lateral,RenderSpeed=RenderSpeed,RenderLateral=RenderLateral};
    public void Restore(NativeVehicleBodyDynamics? saved)
    {
        if(saved is null){Speed=WheelSpeed=Lateral=RenderSpeed=RenderLateral=0;return;}
        if(!float.IsFinite(saved.Speed)||!float.IsFinite(saved.WheelSpeed)||saved.WheelSpeed<0||
            !float.IsFinite(saved.Lateral)||!float.IsFinite(saved.RenderSpeed)||!float.IsFinite(saved.RenderLateral))throw new InvalidDataException("Invalid saved body dynamics");
        Speed=saved.Speed;WheelSpeed=saved.WheelSpeed;Lateral=saved.Lateral;RenderSpeed=saved.RenderSpeed;RenderLateral=saved.RenderLateral;
    }
}
