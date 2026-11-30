namespace TrainzLab.Engine;

/// <summary>Original IDriverOrderBar662188 residual request and6641b8 travel.
/// Caller supplies the current viewport bound and UI delta. Source hit dispatch,
/// Android cadence and the desktop viewport producer are separate contracts.</summary>
public sealed class NativeDriverOrderScroll(float offset=0,float residual=0)
{
    public float Offset {get;private set;}=offset;
    public float Residual {get;private set;}=residual;
    public const float Rate=250;
    private float rate=Rate;
    internal void PressPage98(int nativeKind, float width)
    {
        rate=1000;
        if(nativeKind==5&&Residual>width*-.25f)Residual-=width;
        else if(nativeKind==6&&Residual<width*.25f)Residual+=width;
    }
    internal int DragThumb98(float pointer,int prior,float contentWidth,float viewWidth)
    {
        Reset(Offset+(pointer-prior)*contentWidth/viewWidth);
        return (int)pointer;
    }
    public void Reset(float offset=0){Offset=offset;Residual=0;}
    public void Press(int nativeKind)
    {
        rate=Rate;
        // Original662188 compares against +/-16, then requests64. The first
        // -100/0/100 source fixtures could not distinguish this from +/-64.
        if(nativeKind==1&&Residual>-16)Residual-=64;
        else if(nativeKind==2&&Residual<16)Residual+=64;
    }
    public void Advance(float dt)
    {
        float step=0;
        if(Residual<0)step=MathF.Max(Residual,-(rate*dt));
        else if(Residual>0)step=MathF.Min(Residual,rate*dt);
        Residual-=step;Offset+=step;
    }
    public void Bound(float maximum)
    {
        if(Offset<0){Offset=0;Residual=0;}
        else if(maximum<Offset){Offset=maximum;Residual=0;}
    }
}
