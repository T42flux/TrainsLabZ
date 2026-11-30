namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    internal readonly record struct SettingsSliderPaint(float Value,float ThumbCentre,int Part,bool Down,bool Less,bool More);
    private SettingsSliderPaint _settingsSliderPaint;
    // Original IScrollBar6faa00/6fabbc/6fad04. The tick marks have their own
    //20..180 law; pointer conversion and thumb motion use16..184 before the
    //thumb's centre is clamped to20..180. Keep these distinct at intermediate
    //values. Source fixtures execute the original pure bodies without callbacks.
    internal static float SettingsSourceSliderCoordinate(float localX)
        => (localX-16f)/168f;

    internal static float SettingsSourceSliderThumbCentre(float value)
        => Math.Clamp(16f+168f*value,20f,180f);

    internal static int SettingsSourceSliderPart(float localX,float value)
    {
        if(localX<16f)return -2;
        if(localX>184f)return 1;
        float centre=SettingsSourceSliderThumbCentre(value);
        if(localX<centre-8f)return -1;
        if(localX>centre+8f)return 2;
        return 0;
    }

    // Actual standard-slider slots2/3 and4/5 in original6fb3b4. Arrow hover
    //uses the on art; the adjacent track uses that art only while held.
    internal static (bool Less,bool More) SettingsSourceSliderFeedback(int part,bool down)
        => (part==-2 || down&&part==-1,part==1 || down&&part==2);

    internal (float X,float Y,float W,float H) SettingsSourceSliderRect(float w,float h)
    {
        var p=SettingsSourceTextPoint(w,h,586f,123f);
        return (p.X,p.Y,200f*p.Density,20f*p.Density);
    }

    internal (float X,float Y,float W,float H) SettingsSourceCheckboxRect(float w,float h)
    {
        var p=SettingsSourceTextPoint(w,h,586f,147f);
        return (p.X,p.Y,24f*p.Density,24f*p.Density);
    }
}
