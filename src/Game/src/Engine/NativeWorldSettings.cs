using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Values written by the original World setters. These are the source
/// enum values and float state, before presentation or renderer conversion.</summary>
public sealed class NativeWorldSettings
{
    public float TimeFraction {get;private set;}=.5f;
    public int RateIndex {get;private set;}
    public int WeatherKind {get;private set;}
    public int WeatherMode {get;private set;}
    internal Surveyor.Native.SurveyorWorldOrigin98? AuthoredWorldOrigin98 { get; set; }
    private NativeWeatherVariation _rain=new();
    private NativeWeatherVariation _snow=new();
    // FXEnvironmental recreates these variations at world construction. Its
    // environment stream records the separate authored +0xfa8 value.
    private readonly NativeWindField98 _wind = new();
    internal Vector3 WindVector98 => _wind.Vector;
    public float RainValue=>_rain.Value;
    public float SnowValue=>_snow.Value;
    public float RainRate=>_rain.Rate;
    public float SnowRate=>_snow.Rate;
    public sealed record WeatherSnapshot(int Kind,int Mode,NativeWeatherVariation.Snapshot Rain,NativeWeatherVariation.Snapshot Snow);
    public NativeWorldSettings()=>_rain.SetValue(.0001f);
    public WeatherSnapshot CaptureWeather()=>new(WeatherKind,WeatherMode,_rain.Capture(),_snow.Capture());
    public void RestoreWeather(WeatherSnapshot saved)
    {
        var rain=new NativeWeatherVariation();rain.Restore(saved.Rain);
        var snow=new NativeWeatherVariation();snow.Restore(saved.Snow);
        _rain=rain;_snow=snow;WeatherKind=saved.Kind;WeatherMode=saved.Mode;
    }
    /// <summary>Original FXEnvironmental 0x26cd98 advances precipitation before wind.
    /// The caller supplies the shared session RNG.</summary>
    public void AdvanceWeather(float dt,Func<float,float,float> originalRange)
    {
        _rain.Advance(dt,originalRange);
        _snow.Advance(dt,originalRange);
        _wind.Advance(dt,originalRange);
    }
    internal float[][]? LightingKeys97f11 { get; set; }
    internal float[]? WaterColour97f11 { get; set; }
    internal string? SkyAsset97f11 { get; set; }
    internal string? WaterAsset97f11 { get; set; }

    // Original FXEnvironmental constructor 0x26ef30, offsets +0xfa8 and +0xfa4.
    internal const float DefaultWind97f11 = .5f;
    internal const float DefaultSnowLine97f11 = 2000f;
    internal float WindStrength97f11 { get; set; } = DefaultWind97f11;
    internal float SnowLine97f11 { get; set; } = DefaultSnowLine97f11;

    internal void SetSurveyorPrecipitation97f11(float? value)
    {
        if (value is not { } slider) return;
        // Original Surveyor update at ELF 0x46fa78. The middle is dry.
        float offset = slider - .5f;
        float rain = offset < 0 ? slider * -2f : 0;
        _rain.SetValue(offset < 0 ? rain + 1f : 0);
        _snow.SetValue(offset >= 0 ? offset + offset : 0);
        _rain.SetRate(0);
        _snow.SetRate(0);
    }
    public float HelperIconScale98 { get; private set; } = 1f;
    internal void SetHelperIconScale98(float scale)
    {
        if (!float.IsFinite(scale)) throw new InvalidDataException("Invalid helper icon scale.");
        HelperIconScale98 = Math.Clamp(scale,.5f,1f);
    }
    public int DerailLevel {get;set;}

    // 26a7a0 truncates toward zero, including negative fractional values.
    public void SetTime(float value)
    {
        if(!float.IsFinite(value))throw new ArgumentOutOfRangeException(nameof(value));
        TimeFraction=value-MathF.Truncate(value);
    }
    // 410844 uses an unsigned bound; an invalid raw index leaves the owner alone.
    public bool SetRate(int index)
    {
        if((uint)index>=15)return false;
        RateIndex=index;return true;
    }
    // 41364c writes the original cloud/rain and snow interpolation owners.
    public void SetWeather(int kind,int mode)
    {
        ReadOnlySpan<float> rain=[.0001f,.2f,.3f,.6f,1f,0,0,0];
        ReadOnlySpan<float> snow=[0,0,0,0,0,.1f,.5f,1f];
        WeatherKind=kind;WeatherMode=mode;
        _rain.SetValue((uint)kind<8?rain[kind]:0);
        _snow.SetValue((uint)kind<8?snow[kind]:0);
        float rate=mode==1?1f/180f:mode==2?1f/30f:0;
        _rain.SetRate(RainValue>0?rate:0);_snow.SetRate(SnowValue>0?rate:0);
    }
}

public sealed partial class TrainSim
{
    public NativeWorldSettings WorldSettings {get;}=new();
}
