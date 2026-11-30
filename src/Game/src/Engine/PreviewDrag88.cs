using System;
namespace TrainzLab.Engine;

// Physical surface coordinates only. The caller resolves UI ownership once at DOWN.
public sealed class PreviewDrag88
{
    private bool captured;
    private float lastX;
    private object? owner;
    public void Cancel(){captured=false;owner=null;}
    public bool Accept(object current,bool eligible,bool pressed,bool down,float x,float width,Action<float> rotate)
    {
        if(!float.IsFinite(x)||!float.IsFinite(width)||width<=0){Cancel();return false;}
        if(captured&&!ReferenceEquals(owner,current)){Cancel();return false;}
        if(pressed){Cancel();if(!eligible)return false;captured=true;owner=current;lastX=x;}
        if(!captured)return false;
        // A lift retires ownership; its coordinates are not a new drag sample.
        if(!down){Cancel();return true;}
        float delta=x-lastX;lastX=x;
        if(delta!=0)rotate(delta/width*(2f*MathF.PI));
        return true;
    }
}
