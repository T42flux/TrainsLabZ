using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Two independent contact leases. UI viewport adapter, not a claim
/// about recovered original input timing. One finger cannot steal the other.</summary>
internal sealed class DualThumbstick93
{
    private int? _moveId,_lookId;
    internal Vector2 Move { get; private set; }
    internal Vector2 Look { get; private set; }
    internal bool Held=>_moveId.HasValue||_lookId.HasValue;
    internal void Cancel(){_moveId=_lookId=null;Move=Look=Vector2.Zero;}
    internal bool Accept(int id,Vector2 point,bool down,bool ended,Vector2 moveCentre,Vector2 lookCentre,float radius)
    {
        if(!float.IsFinite(point.X)||!float.IsFinite(point.Y)||!float.IsFinite(radius)||radius<=0){Cancel();return false;}
        if(ended)
        {
            bool owned=_moveId==id||_lookId==id;
            if(_moveId==id){_moveId=null;Move=Vector2.Zero;}
            if(_lookId==id){_lookId=null;Look=Vector2.Zero;}
            return owned;
        }
        if(down&&_moveId!=id&&_lookId!=id)
        {
            if(!_moveId.HasValue&&(point-moveCentre).Length<=radius)_moveId=id;
            else if(!_lookId.HasValue&&(point-lookCentre).Length<=radius)_lookId=id;
        }
        if(_moveId==id){var axis=Axis(point-moveCentre,radius);Move=new(axis.X,-axis.Y);return true;}
        if(_lookId==id){Look=Axis(point-lookCentre,radius);return true;}
        return false;
    }
    private static Vector2 Axis(Vector2 delta,float radius)
    {
        var axis=delta/radius;float length=axis.Length;
        if(!float.IsFinite(length))return Vector2.Zero;
        if(length<=.12f)return Vector2.Zero;
        return axis/length*Math.Clamp((length-.12f)/.88f,0,1);
    }
}

internal readonly record struct ThumbstickRect93(float X,float Y,float W,float H);
internal readonly record struct ThumbstickPlacementResult93(Vector2 Move,Vector2 Look,float Radius);

/// <summary>Place complete pad circles inside the editor's actual scene area,
/// avoiding every real control rectangle, including disabled controls.</summary>
internal static class ThumbstickPlacement93
{
    internal static ThumbstickPlacementResult93 Place(ThumbstickRect93 scene,ReadOnlySpan<ThumbstickRect93> controls,float preferredRadius)
    {
        if(!Finite(scene)||scene.W<=0||scene.H<=0||!float.IsFinite(preferredRadius)||preferredRadius<=0)return default;
        float gap=Math.Clamp(MathF.Min(scene.W,scene.H)*.012f,4,10);
        float radius=MathF.Min(90,MathF.Min(preferredRadius,MathF.Min((scene.W-3*gap)/4,(scene.H-2*gap)/2)));
        const float minimum=24;
        if(radius<minimum)return default; // Never paint an unusable/overlapping hit area.
        while(true)
        {
            float left=scene.X+gap+radius,right=scene.X+scene.W-gap-radius;
            Vector2 move=default,look=default;bool moveFound=false,lookFound=false;
            float step=MathF.Max(8,radius*.5f),top=scene.Y+gap+radius;
            float bottom=scene.Y+scene.H-gap-radius;
            for(int row=0;row<512;row++)
            {
                float y=bottom-row*step;if(y<top)break;
                if(!moveFound&&Clear(new(left,y),radius,gap,controls)){move=new(left,y);moveFound=true;}
                if(!lookFound&&Clear(new(right,y),radius,gap,controls)){look=new(right,y);lookFound=true;}
                if(moveFound&&lookFound)return new(move,look,radius);
            }
            if(radius==minimum)return default;
            radius=MathF.Max(minimum,radius*.8f);
        }
    }
    private static bool Finite(ThumbstickRect93 r)=>float.IsFinite(r.X)&&float.IsFinite(r.Y)&&float.IsFinite(r.W)&&float.IsFinite(r.H);
    internal static bool Clear(Vector2 centre,float radius,float margin,ReadOnlySpan<ThumbstickRect93> controls)
    {
        foreach(var r in controls)
        {
            if(!Finite(r))return false;
            if(r.W<=0||r.H<=0)continue;
            float x=Math.Clamp(centre.X,r.X,r.X+r.W),y=Math.Clamp(centre.Y,r.Y,r.Y+r.H);
            if((centre-new Vector2(x,y)).LengthSquared<=(radius+margin)*(radius+margin))return false;
        }
        return true;
    }
}
