using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Original rain voice hysteresis and shared weather-event playback.
/// Lightning/cloud selection, event time and RNG belong to WeatherPrecipitation113.
/// The backend's voice classes are a PC admission policy, not native channel5.</summary>
public sealed class WeatherSound113 : IDisposable
{
    public interface IBackend
    {
        bool Available {get;}
        bool Paused {get;}
        bool RainLive {get;}
        bool StartRain(int attackMilliseconds);
        void SetRainGain(float gain);
        void StopRain();
        bool PlayThunder(string sourceKey,Vector3 position,long eventSerial);
        void StopAll();
    }
    private readonly IBackend _backend;
    private bool _disposed,_rain;
    private long _epoch=long.MinValue,_lastSerial;
    private double _lastSeconds=double.NegativeInfinity;
    public int RainStarts {get;private set;}
    public int RainStops {get;private set;}
    public int ThunderStarts {get;private set;}
    public int UnvoicedEvents {get;private set;}
    public long LastConsumedSerial=>_lastSerial;
    public float LastRainGain {get;private set;}
    public WeatherSound113(IBackend backend)=>_backend=backend??throw new ArgumentNullException(nameof(backend));
    public static float RainLevel(float sourceRain)
    {
        if(!float.IsFinite(sourceRain))throw new ArgumentOutOfRangeException(nameof(sourceRain));
        return sourceRain>.2f?(sourceRain-.2f)/.8f:0f;
    }
    /// <summary>Source26cd98 updates volume only above.1; the middle band
    /// [.001,.1] retains the existing voice and its previous gain. No new RNG.</summary>
    public void Update(float sourceRain,double simulationSeconds,long epoch,
        IReadOnlyList<WeatherAudioEvent113> events,bool enabled=true)
    {
        if(_disposed)return;
        ArgumentNullException.ThrowIfNull(events);
        if(!double.IsFinite(simulationSeconds))throw new ArgumentOutOfRangeException(nameof(simulationSeconds));
        float rain=RainLevel(sourceRain);
        if(epoch!=_epoch||simulationSeconds<_lastSeconds)
        {
            _backend.StopAll();_rain=false;_lastSerial=0;LastRainGain=0;_epoch=epoch;
        }
        _lastSeconds=simulationSeconds;
        if(!enabled||!_backend.Available)
        {
            StopOwnedVoices();
            Consume(events,simulationSeconds,false);
            return;
        }
        // The existing AudioEngine pause owner freezes its envelopes and sources.
        // Due shared events remain pending until that owner resumes.
        if(_backend.Paused)return;
        if(_rain&&!_backend.RainLive)_rain=false;
        if(rain>.1f)
        {
            if(!_rain&&_backend.StartRain(500)){_rain=true;RainStarts++;}
            if(_rain){_backend.SetRainGain(rain);LastRainGain=rain;}
        }
        else if(rain<.001f)
        {
            if(_rain||_backend.RainLive){_backend.StopRain();RainStops++;}
            _rain=false;LastRainGain=0;
        }
        Consume(events,simulationSeconds,true);
    }
    private void Consume(IReadOnlyList<WeatherAudioEvent113> events,double seconds,bool play)
    {
        // Producer events have increasing IDs and creation times within an epoch.
        // BirthSeconds is the source sound-creation time, not visual expiry.
        foreach(var ev in events)
        {
            if(ev.Serial<=_lastSerial)continue;
            if(!double.IsFinite(ev.BirthSeconds)||!float.IsFinite(ev.Position.X)||
                !float.IsFinite(ev.Position.Y)||!float.IsFinite(ev.Position.Z))
                throw new InvalidDataException("Nonfinite source weather audio event.");
            if(ev.BirthSeconds>seconds)break;
            _lastSerial=ev.Serial;
            if(!play)continue;
            if(_backend.PlayThunder(ev.SourceKey,ev.Position,ev.Serial))ThunderStarts++;
            else UnvoicedEvents++;
        }
    }
    private void StopOwnedVoices()
    {
        if(_rain||_backend.RainLive)RainStops++;
        _backend.StopAll();_rain=false;LastRainGain=0;
    }
    public void Dispose()
    {if(_disposed)return;StopOwnedVoices();_disposed=true;}
}
