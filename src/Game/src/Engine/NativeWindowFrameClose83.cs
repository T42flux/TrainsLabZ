namespace TrainzLab.Engine;

/// <summary>Original66fd88 WindowFrame close plan. Caller owns the actual frame,
/// density and input; no dialog lifecycle or OS pointer producer is supplied.</summary>
public readonly record struct NativeWindowFrameCloseQuad83(
    float X,float Y,float W,float H,int SourceX,int SourceY,int SourceW,int SourceH);

public static class NativeWindowFrameClose83
{
    public static NativeWindowFrameCloseQuad83 Plan(
        float frameX,float frameY,float frameWidth,float density,uint pointer)
    {
        // Original frame retains the held appearance outside its hit cell.
        // The native held and inside masks are independent consumer inputs.
        int column=(pointer&2)!=0?64:(pointer&1)!=0?32:0;
        return new(frameX+frameWidth-34*density,frameY+3*density,
            24*density,25*density,3+column,101,24,25);
    }
}
