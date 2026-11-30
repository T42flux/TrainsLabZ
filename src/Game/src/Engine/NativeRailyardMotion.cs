namespace TrainzLab.Engine;

[Flags]
public enum RailyardCameraInput { None=0,RotateLeft=1,RotateRight=2,ZoomIn=4,ZoomOut=8 }

/// <summary>Original MenuCollect37a3ec scalar callbacks and37a6c8 momentum.
/// The desktop pointer feeds the source's held-input flags at the explicit
/// preview task rate. This does not claim the Android IButton repeat lifetime.</summary>
public sealed class NativeRailyardMotion
{
    public float YawFraction {get;private set;}
    public float Zoom {get;private set;}
    public float YawVelocity {get;private set;}
    public float ZoomVelocity {get;private set;}
    public bool Interactive {get;private set;}
    public RailyardCameraInput Held {get;set;}
    public NativeRailyardMotion(float yaw=.7f,float zoom=13,float yawVelocity=0,float zoomVelocity=0,bool interactive=false)
    {
        if(new[]{yaw,zoom,yawVelocity,zoomVelocity}.Any(v=>!float.IsFinite(v)))throw new ArgumentOutOfRangeException(nameof(yaw));
        YawFraction=yaw;Zoom=zoom;YawVelocity=yawVelocity;ZoomVelocity=zoomVelocity;Interactive=interactive;
    }
    public void Press(RailyardCameraInput input)
    {
        if((input&RailyardCameraInput.RotateLeft)!=0&&YawVelocity>-.1f)YawVelocity-=.002f;
        if((input&RailyardCameraInput.RotateRight)!=0&&YawVelocity<.1f)YawVelocity+=.002f;
        if((input&RailyardCameraInput.ZoomIn)!=0)
        {
            if(ZoomVelocity<=-2||Zoom<=1)ZoomVelocity*=.3f;
            else ZoomVelocity-=.05f;
        }
        if((input&RailyardCameraInput.ZoomOut)!=0&&ZoomVelocity<2&&Zoom<20)ZoomVelocity+=.05f;
        if(input!=RailyardCameraInput.None)Interactive=false;
    }
    public void Advance(float dt)
    {
        if(!float.IsFinite(dt)||dt<0)throw new ArgumentOutOfRangeException(nameof(dt));
        // Original keyboard flags are dispatched in1,2,4,8 order before the
        // update. Keep separate callbacks, including their direction gates.
        foreach(var input in new[]{RailyardCameraInput.RotateLeft,RailyardCameraInput.RotateRight,RailyardCameraInput.ZoomIn,RailyardCameraInput.ZoomOut})
            if((Held&input)!=0)Press(input);
        YawFraction=YawFraction+YawVelocity*dt*8f;
        Zoom=Zoom+ZoomVelocity*dt*10f;
        while(YawFraction < -1)YawFraction+=2;
        while(YawFraction > 1)YawFraction-=2;
        Zoom=Math.Clamp(Zoom,1,20);
        ZoomVelocity*=.9f;
        float target;
        if(YawVelocity<=0)
        {
            target=Interactive?-.002f:-0f;
            if(target<YawVelocity)target=-0f;
        }
        else
        {
            target=Interactive?.002f:0f;
            if(YawVelocity<target)target=0f;
        }
        YawVelocity=YawVelocity+(target-YawVelocity)*.1f;
    }
    public void Rotate(float radians)
    {
        if(!float.IsFinite(radians))throw new ArgumentOutOfRangeException(nameof(radians));
        YawFraction+=radians/MathF.PI;
        while(YawFraction < -1)YawFraction+=2;
        while(YawFraction > 1)YawFraction-=2;
    }
    public void AdjustZoom(float delta)
    {
        if(!float.IsFinite(delta))throw new ArgumentOutOfRangeException(nameof(delta));
        Zoom=Math.Clamp(Zoom+delta,1,20);
    }
}
