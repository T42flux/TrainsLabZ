using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>The original TouchHandler18adcc two-contact summary in normalized
/// surface coordinates. The Move radio still pans with one contact; two contacts
/// tilt, twist and dolly through IDriver3cf55c without changing that radio.</summary>
public readonly record struct MobileRoamingMulti91(float DeltaY,float NativeTwist,float SpanRatio)
{
    public static MobileRoamingMulti91 Between(Vector2 oldA,Vector2 oldB,Vector2 nextA,Vector2 nextB,Vector2 viewport)
    {
        if(!float.IsFinite(viewport.X)||!float.IsFinite(viewport.Y)||viewport.X<=0||viewport.Y<=0)return new(0,0,1);
        oldA/=viewport;oldB/=viewport;nextA/=viewport;nextB/=viewport;
        if(!Finite(oldA)||!Finite(oldB)||!Finite(nextA)||!Finite(nextB))return new(0,0,1);
        Vector2 oldCentre=(oldA+oldB)*.5f,nextCentre=(nextA+nextB)*.5f;
        float oldSpan=(oldA-oldB).Length,nextSpan=(nextA-nextB).Length;
        float ratio=oldSpan>0&&nextSpan>0?oldSpan/nextSpan:1;
        float twist=0;
        if(oldSpan>0.000001f&&nextSpan>0.000001f)
        {
            // Source atan2f takes the X component first. Its signed shortest
            // angle is negated before being added to the native camera yaw.
            float before=MathF.Atan2(oldA.X-oldCentre.X,oldA.Y-oldCentre.Y);
            float after=MathF.Atan2(nextA.X-nextCentre.X,nextA.Y-nextCentre.Y);
            float angle=after-before;
            if(angle>MathF.PI)angle-=MathF.Tau;else if(angle< -MathF.PI)angle+=MathF.Tau;
            twist=-angle;
        }
        float dy=((nextA.Y-oldA.Y)+(nextB.Y-oldB.Y))*.5f;
        return new(dy,twist,float.IsFinite(ratio)&&ratio>0?ratio:1);
    }
    private static bool Finite(Vector2 p)=>float.IsFinite(p.X)&&float.IsFinite(p.Y);
}
