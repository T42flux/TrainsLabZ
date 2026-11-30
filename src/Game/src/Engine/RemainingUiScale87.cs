using System;

namespace TrainzLab.Engine;

/// <summary>Logical UI geometry only. Drawable ray/input samples and native
/// fixed-size window state are not modified by these presentation transforms.</summary>
public static class RemainingUiScale87
{
    public static float FixedWindowScale(float requested,float width,float height,float nativeWidth,float nativeHeight)
    {
        if(!float.IsFinite(requested)||!float.IsFinite(width)||!float.IsFinite(height)||width<=0||height<=0||nativeWidth<=0||nativeHeight<=0)
            return 0;
        return MathF.Max(0,MathF.Min(requested,MathF.Min(width/nativeWidth,height/nativeHeight)));
    }
    public static (float X,float Y,float W,float H) FixedWindow(float x,float y,float nativeWidth,float nativeHeight,
        float scale,float width,float height)
    {
        float w=nativeWidth*scale,h=nativeHeight*scale;
        return(Math.Clamp(x*scale,0,MathF.Max(0,width-w)),Math.Clamp(y*scale,0,MathF.Max(0,height-h)),w,h);
    }
    public static (float X,float Y,float W,float H) TouchPad(float width,float height,float metricHeight,bool rotate)
    {
        float scale=MathF.Max(0,MathF.Min(metricHeight/763f,MathF.Min(width/142f,height/366f)));
        return(61*scale,(rotate?285:163)*scale,81*scale,81*scale);
    }
    public static (float Scale,(float X,float Y,float W,float H) Restore,
        (float X,float Y,float W,float H) Panel,(float X,float Y,float W,float H) Entry) QuickMenu(
        float w,float h,float metricWidth,float metricHeight)
    {
        float s=FixedWindowScale(MathF.Min(metricWidth/3020,metricHeight/1440),w,h,820,226);
        return(s,(w-820*s,12*s,265*s,62*s),(w-440*s,86*s,440*s,140*s),(w-410*s,90*s,390*s,102*s));
    }
}
