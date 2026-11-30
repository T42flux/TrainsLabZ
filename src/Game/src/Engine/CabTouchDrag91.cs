using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Touch-only usability adapter over the original one-axis cab operator.
/// Each sample consumes only one axis; clear orthogonal intent can change it.
/// A tiny lateral wobble at Down must not lock out later vertical cab swipes.
/// Mouse input retains its original vertical operator and authored mouse speed.</summary>
public sealed class CabTouchDrag91
{
    private int axis;
    private Vector2 pending;
    public void Begin(){axis=0;pending=Vector2.Zero;}
    public float Consume(Vector2 physicalDelta,bool touch)
    {
        if(!float.IsFinite(physicalDelta.X)||!float.IsFinite(physicalDelta.Y))return 0;
        if(!touch)return physicalDelta.Y;
        if(axis==0)
        {
            pending+=physicalDelta;
            if(pending.LengthSquared<16)return 0;
            axis=MathF.Abs(pending.X)>MathF.Abs(pending.Y)?2:1;
            physicalDelta=pending;pending=Vector2.Zero;
        }
        else if(MathF.Abs(physicalDelta.Y)>MathF.Abs(physicalDelta.X)*1.25f)axis=1;
        else if(MathF.Abs(physicalDelta.X)>MathF.Abs(physicalDelta.Y)*1.25f)axis=2;
        return axis==2?-physicalDelta.X:physicalDelta.Y;
    }
    public static float HitRadius(float viewportHeight)=>float.IsFinite(viewportHeight)&&viewportHeight>0?Math.Clamp(18f*viewportHeight/720f,6f,36f):6f;
}
