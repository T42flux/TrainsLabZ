namespace TrainzLab.Engine;

/// <summary>Original HTML slider quantization: style=slider with page-size&gt;0
/// enables IScrollBar+e3 at native0x4a93a4. Setter0x6faf2c rounds half upward,
/// then clamps to the inclusive min/max. This differs from banker's rounding.
/// Source and executed original-byte cases: full-parity-20261023/ui/slider-native.</summary>
public static class NativeSettingsSlider
{
    public static float Quantise(float value,float minimum,float maximum,float pageSize)
    {
        if(!float.IsFinite(value)||!float.IsFinite(minimum)||!float.IsFinite(maximum)||
           !float.IsFinite(pageSize)||maximum<minimum)
            throw new ArgumentOutOfRangeException(nameof(value));
        if(pageSize>0)
        {
            float offset=value-minimum;
            offset+=pageSize*.5f;
            float steps=MathF.Floor(offset/pageSize);
            value=minimum+pageSize*steps;
        }
        return Math.Clamp(value,minimum,maximum);
    }
    public static float SoundVolume(float normalized)
        => Quantise(normalized*100,0,100,10)/100;
    public static int ResolutionSetting(float normalized)
        => (int)Quantise(1+Math.Clamp(normalized,0,1)*2,1,3,1);
}
