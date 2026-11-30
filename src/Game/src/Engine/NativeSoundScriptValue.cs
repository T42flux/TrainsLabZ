namespace TrainzLab.Engine;

/// <summary>Original SoundScriptObject voice update0x1e46e8. Values and
/// authored endpoints are float32. Reversed endpoints are intentional.</summary>
public static class NativeSoundScriptValue
{
    public const int ValueReleaseMilliseconds=500;
    /// <summary>FXEnvironmental0x26a7bc publishes this binary32 day value at
    /// +0x8c; world0x43c014 supplies it to every scenery SoundScriptObject.
    /// Original constants are retained as bits, including the asymmetric dusk end.</summary>
    public static float EnvironmentValue(float dayFraction)
    {
        if(!float.IsFinite(dayFraction))
            throw new ArgumentOutOfRangeException(nameof(dayFraction));
        float C(uint bits)=>BitConverter.UInt32BitsToSingle(bits);
        if(dayFraction>C(0x3e851eb8)&&dayFraction<C(0x3ea3d70a))
            return (dayFraction-C(0x3e851eb8))/C(0x3d75c28f);
        if(dayFraction>C(0x3f2e147b)&&dayFraction<C(0x3f3d70a3))
            return (dayFraction-C(0x3f2e147b))/C(0xbd75c28f)+1;
        return dayFraction<C(0x3e947ae1)||dayFraction>C(0x3f35c28f)?0:1;
    }
    public static float Scale(float value,float minimum,float maximum)
    {
        if(!float.IsFinite(value)||!float.IsFinite(minimum)||!float.IsFinite(maximum))
            throw new ArgumentOutOfRangeException(nameof(value));
        float scale=minimum==maximum?1:(value-minimum)/(maximum-minimum);
        return MathF.Min(scale,1);
    }
    public static float Gain(float value,float minimum,float maximum,float volume)
    {
        if(!float.IsFinite(volume))throw new ArgumentOutOfRangeException(nameof(volume));
        float scale=Scale(value,minimum,maximum);
        return scale<=0?0:scale*volume;
    }
}
