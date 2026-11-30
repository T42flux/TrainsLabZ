namespace TrainzLab.Engine;

/// <summary>Original534f14 animation receiver for one actual bogie object.
/// The caller supplies original shared physical mode, wheel angle and speed;
/// an absent original animation owner has no phase or rate write.</summary>
public static class NativeBogieAnimation
{
    public const float TwoPi=6.2831854820251465f; // native5352c0
    public static void Publish(NativeAnimationState? animation,byte directDrive,
        float animationDistance,uint mode,float wheelAngle,float speed)
    {
        if(animation is null)return;
        if(directDrive!=0&&mode==2)animation.SetDirectDrivePhase(wheelAngle/TwoPi);
        float rate=(speed*animation.Duration)/animationDistance;
        animation.SetFlag(2,rate<0);animation.SetRate(rate);
    }
}
