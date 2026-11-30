using System;

namespace TrainzLab.Engine;

/// <summary>UI-only preference. Does not change world framebuffer, projection,
/// physics or Android's already-drawable pointer samples. HudScale is the
/// existing canonical/profile preference; no duplicate serialized owner.</summary>
public static class MobileUiScale87
{
    public static float Preference(float value) => float.IsFinite(value) ? Math.Clamp(value, .75f, 1.5f) : 1f;
    public static float FromSlider(float value) => NativeSettingsSlider.Quantise(.75f+value*.75f,.75f,1.5f,.05f);
    public static float ToSlider(float value) => (Preference(value) - .75f) / .75f;
    public static float Logical(float drawable, float preference) => drawable / Preference(preference);
    public static float MetricWidth(float logicalWidth,float preference)=>logicalWidth*Preference(preference);
    public static float DialogScale(float logicalWidth,float logicalHeight,float preference,float frameWidth,float frameHeight)
    {
        float metric=Preference(preference);
        float scale=MathF.Min(logicalWidth*metric*.684f/800,logicalHeight*metric*.86f/480);
        return MathF.Min(scale,MathF.Min((logicalWidth-12)/frameWidth,(logicalHeight-12)/frameHeight));
    }
    public static (float X,float Y,float W,float H) MenuTile(int index,float w,float h,float preference,
        (float X,float Y,float W,float H) original)
    {
        float p=Preference(preference);
        if(p==1)return original;
        float gap=w*.02f,d=2.4f*MetricWidth(w,p)/3020f;
        float header=44*d,footer=32*d;
        float factor=MathF.Min(p,MathF.Min((w-4*gap)/(3*original.W),(h-header-footer-gap)/(2*original.H)));
        float width=original.W*factor,height=original.H*factor;
        float left=(w-3*width-2*gap)/2;
        return (left+(index%3)*(width+gap),header+(index/3)*(height+gap),width,height);
    }
    public static (float X,float Y,float W,float H,float Row,float D,int Count) Railyard(float w,float h,float drawableWidth,float drawableHeight)
    {
        float d=2.4f*MathF.Min(drawableWidth/3020f,drawableHeight/1440f);
        float x=108.3333f*d,y=75*d,width=MathF.Max(1,w-x-28*d);
        float height=MathF.Max(32*d,h-y-110*d),row=20.4f*d;
        int count=Math.Max(1,(int)MathF.Floor((height-24*d)/row));
        return(x,y,width,24*d+count*row,row,d,count);
    }
}
