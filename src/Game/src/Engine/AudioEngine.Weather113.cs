using System.Security.Cryptography;
using System.Text.Json;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class AudioEngine
{
    private WeatherSound113? _weatherOwner113;
    private long _weatherHostSerial113;
    /// <summary>Separate source weather catalogue; the existing manifest and its
    /// checkpoint identity stay unchanged. Each owning world disposes this owner.</summary>
    public WeatherSound113 CreateWeatherSound113(string catalogPath)
    {
        string fullCatalog=Path.GetFullPath(catalogPath);
        string folder=Path.GetDirectoryName(fullCatalog)!;
        using var doc=JsonDocument.Parse(File.ReadAllBytes(fullCatalog));
        if(doc.RootElement.GetProperty("schema").GetString()!="trainzlab-original-weather-audio/1")
            throw new InvalidDataException("Unsupported original weather audio catalogue.");
        var ids=new Dictionary<string,string>(StringComparer.Ordinal);
        foreach(var row in doc.RootElement.GetProperty("sounds").EnumerateArray())
        {
            string key=row.GetProperty("sourceKey").GetString()!,id=row.GetProperty("id").GetString()!;
            string file=Path.GetFullPath(Path.Combine(folder,row.GetProperty("file").GetString()!));
            if(!file.StartsWith(folder+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Weather sample escaped its catalogue directory.");
            string sha=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file))).ToLowerInvariant();
            if(sha!=row.GetProperty("sha256").GetString())throw new InvalidDataException("Weather source PCM file hash differs: "+key);
            if(!id.StartsWith("weather113-",StringComparison.Ordinal)||!ids.TryAdd(key,id))
                throw new InvalidDataException("Duplicate or invalid weather source identity.");
            if(_files.TryGetValue(id,out var existing)&&existing!=file)
                throw new InvalidDataException("Weather sound identity already names another file.");
            _files[id]=file;_gains[id]=1;_logical[id]=id;
        }
        if(!ids.ContainsKey("sounds/rain/idle 2.wav")||ids.Count!=7)
            throw new InvalidDataException("Original weather catalogue must contain rain and six thunder recordings.");
        _weatherOwner113?.Dispose();
        return _weatherOwner113=new WeatherSound113(new WeatherBackend113(this,ids,"weather113:"+(++_weatherHostSerial113)+":"));
    }
    private sealed class WeatherBackend113(AudioEngine audio,Dictionary<string,string> ids,string prefix):WeatherSound113.IBackend
    {
        private string RainTag=>prefix+"rain";
        public bool Available=>audio.Enabled;
        public bool Paused=>audio.HornPaused;
        public bool RainLive=>audio.ReadVoiceState(RainTag) is (int)OpenTK.Audio.OpenAL.ALSourceState.Playing or (int)OpenTK.Audio.OpenAL.ALSourceState.Paused;
        public bool StartRain(int attackMilliseconds)
        {
            // OriginalRainSound creates gain0/loop1 then requests500ms attack.
            // Its channel5 receiver is BX LR, not a decoded category-volume map.
            if(!audio.PlayDrivingLoop(ids["sounds/rain/idle 2.wav"],RainTag,null,0,
                referenceDistance:1,maxDistance:10000,rolloff:1,
                voiceClass:VoiceClass.Driving,absoluteGain:true))return false;
            audio.FadeInVoice(RainTag,attackMilliseconds);return true;
        }
        public void SetRainGain(float gain)=>audio.UpdateVoice(RainTag,gain);
        public void StopRain()=>audio.Stop(RainTag);
        public bool PlayThunder(string sourceKey,Vector3 position,long eventSerial)
        {
            if(!sourceKey.StartsWith("sounds/thunder/",StringComparison.Ordinal)||!ids.TryGetValue(sourceKey,out string? id))
            {audio.Stub(sourceKey,"source weather event has no original recording in its separate catalogue");return false;}
            // Original requests1200/2000; shared backend18b5ec ignores the
            // second argument, so actual OpenAL max remains10000, gain1.
            return audio.Play(id,position,1,instanceKey:prefix+"thunder:"+eventSerial,
                voiceClass:VoiceClass.Event,referenceDistance:1200,maxDistance:10000,
                absoluteGain:true,rolloff:1);
        }
        public void StopAll()=>audio.StopVoiceFamily(prefix);
    }
}
