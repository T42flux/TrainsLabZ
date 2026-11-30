using System.Text.Json;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>The map asset's original, listener-relative SoundScript. This is
/// separate from placed scenery and must not compete for its nearest-owner slots.</summary>
public sealed class RouteAmbientSoundSystem : IDisposable, NativeSoundScriptOwner.IVoices
{
    private readonly AudioEngine _audio;
    private readonly NativeSoundScriptOwner _owner;
    private readonly string _prefix;
    private readonly IReadOnlyDictionary<string,string> _samples;
    private float _clock;
    private int _generation;
    public string MapId {get;}
    public int Started {get;private set;}
    public IReadOnlyList<NativeSoundScriptOwner.Group> Groups=>_owner.Groups;
    public float Value=>_owner.Value;

    private RouteAmbientSoundSystem(AudioEngine audio,string mapId,
        IReadOnlyDictionary<string,string> samples,IReadOnlyList<NativeSoundScriptOwner.Group> groups,
        Func<int, int, int> integer, Func<float, float, float> range)
    {
        _audio=audio;MapId=mapId;_samples=samples;_prefix="route-ambience:"+mapId+":";
        _owner=new(groups,this,integer,range);
    }

    public static RouteAmbientSoundSystem? Load(string assetsRoot,string mapId,AudioEngine audio,NativeNormalSession session)
        => Load(assetsRoot, mapId, audio, session.SoundScriptInteger, session.SoundScriptRange);

    internal static RouteAmbientSoundSystem? Load(string assetsRoot, string mapId, AudioEngine audio,
        Func<int, int, int> integer, Func<float, float, float> range)
    {
        string path=Path.Combine(assetsRoot,"sounds","route-ambience","catalog.json");
        if(!File.Exists(path))return null; // Older content packages predate the additive map sound bank.
        using var doc=JsonDocument.Parse(File.ReadAllBytes(path));var root=doc.RootElement;
        if(root.GetProperty("schema").GetString()!="original-route-sound-scripts/1")
            throw new InvalidDataException("Unknown original map ambience catalogue.");
        if(!root.GetProperty("routes").TryGetProperty(mapId,out var route))return null;
        var groups=new List<NativeSoundScriptOwner.Group>();
        var samples=new Dictionary<string,string>(StringComparer.Ordinal);
        foreach(var item in route.GetProperty("samples").EnumerateObject())
        {
            string file=item.Value.GetProperty("file").GetString()!;
            if(file!=Path.GetFileName(file)||file.Contains('\\')||file.Contains('/'))
                throw new InvalidDataException("Map ambience sample escaped its bank.");
            string id="route-ambience-sample:"+mapId+":"+item.Name;
            audio.RegisterOriginalSample(id,"route-ambience/"+file,item.Value.GetProperty("sha256").GetString()!);
            samples.Add(item.Name,id);
        }
        foreach(var group in route.GetProperty("groups").EnumerateArray())
        {
            var names=group.GetProperty("samples").EnumerateArray().Select(s=>s.GetString()!).ToArray();
            if(names.Any(n=>!samples.ContainsKey(n)))throw new InvalidDataException("Map ambience group has an absent original sample.");
            // These authored map groups are ambient=1 and repeat-delay=0,0.
            // Fail visibly if a future import needs a different receiver; don't silently reinterpret it.
            if(!group.GetProperty("ambient").GetBoolean()||group.GetProperty("repeatMinimum").GetSingle()!=0||
                group.GetProperty("repeatMaximum").GetSingle()!=0)
                throw new InvalidDataException("Map ambience requires an unsupported positional/repeat owner.");
            groups.Add(new(group.GetProperty("name").GetString()!,"",names,0,0,
                group.GetProperty("valueMinimum").GetSingle(),group.GetProperty("valueMaximum").GetSingle(),
                group.GetProperty("volume").GetSingle(),group.GetProperty("referenceDistance").GetSingle(),
                group.GetProperty("maximumDistance").GetSingle(),false,false,1,"",0));
        }
        return groups.Count==0?null:new(audio,mapId,samples,groups,integer,range);
    }

    public void Tick(float clock,double hours)
    {
        _clock=clock;
        double wrapped=EnvironmentClock.Wrap(hours);
        float phase=(float)((wrapped<12?wrapped+12:wrapped-12)/24);
        foreach (var state in _owner.States)
            if (state.Voice is { } tag && !_audio.HasSceneryVoiceOwner11(tag))
                state.Voice = null;
        _owner.Tick(clock,NativeSoundScriptValue.EnvironmentValue(phase));
    }
    string? NativeSoundScriptOwner.IVoices.Start(NativeSoundScriptOwner.Group group,string sample,float gain)
    {
        string tag=_prefix+group.Name+":"+(++_generation);
        if(!_audio.Play(_samples[sample],null,gain,true,tag,AudioEngine.VoiceClass.Driving,
            group.ReferenceDistance,group.SourceMaximumDistance,true,1))return null;
        Started++;return tag;
    }
    void NativeSoundScriptOwner.IVoices.Gain(string voice,float gain)=>_audio.UpdateVoice(voice,gain:gain);
    void NativeSoundScriptOwner.IVoices.Release(string voice,int milliseconds)=>_audio.ReleaseVoice(voice,milliseconds);
    void NativeSoundScriptOwner.IVoices.Stop(string voice)=>_audio.Stop(voice);
    public void Dispose(){_owner.StopAll();_audio.StopVoiceFamily(_prefix);}
}
