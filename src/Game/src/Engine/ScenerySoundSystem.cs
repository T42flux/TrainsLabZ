using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Original asset-scoped scenery samples and SoundScript owners.
/// The desktop backend admits the nearest8 ambient owners inside each authored
/// distance. This bounded physical voice policy is an explicit PC adapter;
/// original sector/virtual-voice admission is not inferred from this limit.</summary>
public sealed partial class ScenerySoundSystem : IDisposable
{
    public const int AmbientOwnerBudget=8;
    private sealed record Asset(string Kuid,string Kind,NativeSoundScriptOwner.Group[] Groups);
    private sealed class Instance : NativeSoundScriptOwner.IVoices
    {
        public required ScenerySoundSystem System;
        public required string Key;
        public required Asset Asset;
        public required Vector3 Position;
        public int[] Indices=[];
#if TRAINZLAB_SURVEYOR_90S1
        public JsonElement? OriginalRow26;
#endif
        public required NativeSoundScriptOwner Owner;
        public int Generation;
        public string? Start(NativeSoundScriptOwner.Group group,string sample,float gain)
        {
            string id="scenery:"+Asset.Kuid+":"+sample;
            if(!System._audio.HasSound(id)){System._audio.OriginalSampleMissing(id);return null;}
            string tag="scenery-owner:"+Key+":"+group.Name+":"+(++Generation);
            if(!System._audio.Play(id,group.Positional?Position:null,gain,group.RepeatMaximum<=0,tag,
                AudioEngine.VoiceClass.Driving,group.ReferenceDistance,
                group.Positional?group.SourceMaximumDistance:AudioEngine.HornMaximumDistance,true,1))return null; // build97-fix13: fades out where admission ends
            if(group.Positional&&!group.NoStartDelay)
            {
                // Original1e46e8 creates a LOCAL native generator seeded by
                // the host clock+10, then submits an integer0..4000ms start delay.
                var random=new NativeOriginalRandom(unchecked((uint)(int)(System._clock*1000)+10));
                float unit=(float)((double)random.NextWord()/uint.MaxValue);
                System._audio.DelayVoice(tag,(int)(unit*4000f));
            }
            if(group.RepeatMaximum>0)System._audio.ObserveOneShotCompletion(tag,_=>Owner.Completed(tag,System._clock));
            System._voiceRecipes[tag]=new(Key,group.Name,sample);
            System.Started++;return tag;
        }
        // Native1e46e8 updates only gain on an existing voice. Its original
        // positional/nonpositional mode belongs to creation, so a gain update
        // must not turn an ambient listener-relative recording into a3D source.
        public void Gain(string voice,float gain)=>System._audio.UpdateVoice(voice,gain:gain);
        public void Release(string voice,int milliseconds)=>System._audio.ReleaseVoice(voice,milliseconds);
        public void Stop(string voice)=>System._audio.Stop(voice);
    }
    private readonly AudioEngine _audio;
#if TRAINZLAB_SURVEYOR_90S1
    private readonly ScenerySoundRandom27 _soundRandom27;
#else
    private readonly NativeNormalSession _session;
#endif
    private readonly Dictionary<string,Asset> _assets=new(StringComparer.Ordinal);
    private readonly List<Instance> _instances=[];
    private readonly Dictionary<string,Instance> _events=new(StringComparer.Ordinal);
    private readonly HashSet<Instance> _admitted=[];
    private float _clock;
    private double _nextAdmission;
    private string _catalogSha256="";
    private SceneAssets? _sourceAssets;
    public int PlacedOwners=>_instances.Count;
    public int AdmittedOwners=>_admitted.Count;
    public int Started {get;private set;}
    public int SourceMissingSamples {get;private set;}
    public sealed record Source(string Key,string Kuid,Vector3 Position,IReadOnlyList<NativeSoundScriptOwner.Group> Groups);
    public IReadOnlyList<Source> Sources=>_instances.Select(i=>new Source(i.Key,i.Asset.Kuid,i.Position,i.Asset.Groups)).ToArray();
#if TRAINZLAB_SURVEYOR_90S1
    private ScenerySoundSystem(AudioEngine audio,ScenerySoundRandom27 random){_audio=audio;_soundRandom27=random??throw new ArgumentNullException(nameof(random));}
#else
    private ScenerySoundSystem(AudioEngine audio,NativeNormalSession session){_audio=audio;_session=session;}
#endif
    private Instance NewInstance(Asset asset,string key,Vector3 position,int[]? indices=null)
    {
        var instance=new Instance{System=this,Key=key,Asset=asset,Position=position,Indices=indices??[],Owner=null!};
#if TRAINZLAB_SURVEYOR_90S1
        instance.Owner=new NativeSoundScriptOwner(asset.Groups,instance,_soundRandom27.Integer,_soundRandom27.Range);
#else
        instance.Owner=new NativeSoundScriptOwner(asset.Groups,instance,_session.SoundScriptInteger,_session.SoundScriptRange);
#endif
        return instance;
    }
    private static float Number(JsonElement tags,string name,float fallback)
    {
        if(!tags.TryGetProperty(name,out var value))return fallback;
        if(value.ValueKind==JsonValueKind.Array)return value.GetArrayLength()>0?value[0].GetSingle():fallback;
        return value.GetSingle();
    }
    private static (float,float) Pair(JsonElement tags,string name,float first,float second,bool single)
    {
        if(!tags.TryGetProperty(name,out var value)||value.ValueKind!=JsonValueKind.Array||value.GetArrayLength()==0)return(first,second);
        if(value.GetArrayLength()==1)return single?(value[0].GetSingle(),value[0].GetSingle()):(first,second);
        return(value[0].GetSingle(),value[1].GetSingle());
    }
    private static string Text(JsonElement tags,string name)=>tags.TryGetProperty(name,out var value)&&value.ValueKind==JsonValueKind.String?value.GetString()!:"";
    public static ScenerySoundSystem Load(SceneAssets assets,AudioEngine audio,NativeNormalSession session)
#if TRAINZLAB_SURVEYOR_90S1
        =>LoadEnvironment27(assets,audio,new ScenerySoundRandom27(session,session.SoundScriptInteger,session.SoundScriptRange));
    public static ScenerySoundSystem LoadEnvironment27(SceneAssets assets,AudioEngine audio,ScenerySoundRandom27 actualRandom,string? actualSoundAssetsRoot27=null)
    {
        var system=new ScenerySoundSystem(audio,actualRandom);
#else
    {
        var system=new ScenerySoundSystem(audio,session);
#endif
        system._sourceAssets=assets;
        string path=Path.Combine(
#if TRAINZLAB_SURVEYOR_90S1
            actualSoundAssetsRoot27??assets.AssetsDir,
#else
            assets.AssetsDir,
#endif
            "sounds","scenery",NativeRouteContent111.SceneryFile(assets.MapId));
        byte[] catalogue = assets.HighlandStaticExpansion98 is { } highlandSound
            ? PreparedLocalVehicleStore98.Read(path, 4 * 1024 * 1024, highlandSound.SoundCatalogueSha256)
            : File.ReadAllBytes(path);
        using var doc=JsonDocument.Parse(catalogue);var root=doc.RootElement;
        system._catalogSha256=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(catalogue)).ToLowerInvariant();
        if(root.GetProperty("schema").GetString()!="original-placed-sound-scripts/1")throw new InvalidDataException("Unknown scenery sound catalogue.");
        var assetDefinitions = root.GetProperty("assets");
        var soundAssets = assetDefinitions.EnumerateObject().Select(asset => (asset.Name, asset.Value));
#if TRAINZLAB_SURVEYOR_90S1
        if (!assetDefinitions.TryGetProperty(InstalledBrickSound98.Kuid, out _) &&
            InstalledBrickSound98.Read(assets) is { } brick)
            soundAssets = soundAssets.Append((InstalledBrickSound98.Kuid, brick));
        // Claude, 2 Dec 2026: imported Classic scenery SoundScripts (IMPORTER-GENERAL98.md row 4).
        soundAssets = soundAssets.Concat(LocalScenerySounds98.Register(assets, audio, assetDefinitions));
#endif
        foreach (var entry in soundAssets)
        {
            var groups=new List<NativeSoundScriptOwner.Group>();
            foreach(var g in entry.Value.GetProperty("groups").EnumerateObject())
            {
                var tags=g.Value.GetProperty("parameters");var repeat=Pair(tags,"repeat-delay",0,0,true);
                var range=Pair(tags,"value-range",0,0,false);var distance=Pair(tags,"distance",50,150,false);
                string attachment=Text(tags,"attachment");
                bool attachedSource = false;
#if TRAINZLAB_SURVEYOR_90S1
                attachedSource = !assetDefinitions.TryGetProperty(entry.Name, out _) &&
                    assets.LocalAddons98.Sounds98.TryGetValue(entry.Name, out var localSound) &&
                    localSound.AttachmentPosition is not null;
#endif
                if (attachment.Length != 0 && !attachedSource)
                    throw new InvalidDataException("Scenery SoundScript attachment needs its original mesh frame: " + entry.Name + "/" + attachment);
                groups.Add(new(g.Name,Text(tags,"trigger"),g.Value.GetProperty("samples").EnumerateArray().Select(v=>v.GetString()!).ToArray(),
                    repeat.Item1,repeat.Item2,range.Item1,range.Item2,Number(tags,"volume",1),distance.Item1,distance.Item2,
                    Number(tags,"ambient",0)==0,Number(tags,"nostartdelay",0)!=0,(int)Number(tags,"priority",1),attachment,Number(tags,"trigger-delay",0)));
            }
            system._assets.Add(entry.Name,new(entry.Name,entry.Value.GetProperty("kind").GetString()!,groups.ToArray()));
            foreach(var sample in entry.Value.GetProperty("files").EnumerateObject())
                audio.RegisterOriginalSample("scenery:"+entry.Name+":"+sample.Name,"scenery/"+sample.Value.GetProperty("file").GetString(),sample.Value.GetProperty("source").GetProperty("sha256").GetString()!);
            foreach(var sample in entry.Value.GetProperty("missingSamples").EnumerateArray())
            {audio.OriginalSampleMissing("scenery:"+entry.Name+":"+sample.GetProperty("sample").GetString());system.SourceMissingSamples++;}
        }
        foreach(var row in root.GetProperty("placements").GetProperty(assets.MapId).EnumerateArray())
        {
            var asset=system._assets[row.GetProperty("kuid").GetString()!];
            // Crossing closing/raising remains the existing physical-crossing
            // owner. Starting its untriggered group globally would ring forever.
            if(asset.Kind=="mocrossing")continue;
            var p=row.GetProperty("position");int id=row.GetProperty("recordId").GetInt32();
            var instance26=system.NewInstance(asset,"placed:"+id,new(p[0].GetSingle(),p[1].GetSingle(),p[2].GetSingle()),
                row.GetProperty("placementIndices").EnumerateArray().Select(v=>v.GetInt32()).ToArray());
#if TRAINZLAB_SURVEYOR_90S1
            instance26.OriginalRow26=row.Clone();
#endif
            system._instances.Add(instance26);
        }
        if(assets.NativeRemainingPlan93 is{}remaining93)system.AdoptEditedDomains93(remaining93,File.ReadAllBytes(path));
        else if(assets.NativeCompletion93 is{}native93&&native93.Junctions.Current.Count>0)
            system.AdoptNativeJunctions93(native93.Junctions,native93.Snapshot,path);
        return system;
    }
    public void Tick(float clock,double hours,Vector3 listener)
    {
        _clock=clock;
#if TRAINZLAB_SURVEYOR_90S1
        UpdateEditorSoundPoses97f11();
#endif
        if(clock>=_nextAdmission)
        {
            PruneVoiceRecipes98();
            var next=_instances
#if TRAINZLAB_SURVEYOR_90S1
                .Where(i=>!IsDormantEditorSound26(i.Asset.Kuid)&&!IsRecoveredJunctionSound28(i))
#endif
                .Where(i=>!IsEditedDomainSoundHidden93(i))
                .Where(i=>i.Asset.Groups.Any(g=>g.Trigger.Length==0||g.Trigger=="carz"))
                .Select(i=>(Owner:i,Distance:(i.Position-listener).LengthSquared))
                .Where(p=>p.Owner.Asset.Groups.Any(g=>!g.Positional||p.Distance<=g.SourceMaximumDistance*g.SourceMaximumDistance))
                .OrderBy(p=>p.Distance).ThenBy(p=>p.Owner.Key,StringComparer.Ordinal).Take(AmbientOwnerBudget).Select(p=>p.Owner).ToHashSet();
            foreach(var old in _admitted)if(!next.Contains(old))old.Owner.StopAll();
            _admitted.Clear();_admitted.UnionWith(next);_nextAdmission=clock+.2;
        }
        // TimeRateRule's environmental clock has phase0 at noon. Feeding wall
        // clock hours/24 inverted night-only sound groups into daytime ones.
        double wrappedHours=EnvironmentClock.Wrap(hours);
        float phase=(float)((wrappedHours<12?wrappedHours+12:wrappedHours-12)/24);
        float value=NativeSoundScriptValue.EnvironmentValue(phase);
        foreach(var owner in _admitted.Concat(_events.Values).Distinct())
        {
#if TRAINZLAB_SURVEYOR_90S1
            if(!AutomaticSoundUpdate26(owner))continue;
#endif
            ReleaseMissingSceneryVoices11(owner);
            owner.Owner.Tick(clock,value);
        }
    }
    private void ReleaseMissingSceneryVoices11(Instance instance)
    {
        foreach (var state in instance.Owner.States)
            if (state.Voice is { } tag && !_audio.HasSceneryVoiceOwner11(tag))
                state.Voice = null;
    }

    private void TriggerSceneryVoice11(Instance instance, string trigger)
    {
        ReleaseMissingSceneryVoices11(instance);
        instance.Owner.Trigger(trigger, _clock);
    }

    public bool Event(GslSoundEvent message)
    {
        if(TryEditedDomainSoundEvent93(message))return true;
        if(message.EventKind!="sound-script"||message.AssetKuid is not{} kuid||!_assets.TryGetValue(kuid,out var asset))return false;
#if TRAINZLAB_SURVEYOR_90S1
        if(IsDormantEditorSound26(kuid)||RefuseJunctionEditorEvent28(message,asset))return false; // Metadata retained; this editor has no activation authority.
#endif
        if(asset.Kind=="mocrossing")return true; // Existing physical crossing seam is the single owner.
        string key=message.SourceKey??message.Source??throw new InvalidDataException("SoundScript event has no canonical receiver.");
        if(!_events.TryGetValue(key,out var instance))
        {
            int marker=key.LastIndexOf(":scenery:",StringComparison.Ordinal);
            if(marker>=0&&int.TryParse(key[(marker+9)..],out int index))
                instance=_instances.SingleOrDefault(i=>i.Asset.Kuid==kuid&&i.Indices.Contains(index));
            instance??=NewInstance(asset,key,message.Position??throw new InvalidDataException("SoundScript receiver has no actual position."));
            _events.Add(key,instance);
        }
        TriggerSceneryVoice11(instance,(message.Stop?"/":"")+message.Name);return true;
    }
    public void Dispose()
    {
#if TRAINZLAB_SURVEYOR_90S1
        RetireEditorLayers26();
#endif
        foreach(var i in _instances.Concat(_events.Values).Distinct())i.Owner.StopAll();
        _audio.StopVoiceFamily("scenery-owner:");_admitted.Clear();_events.Clear();
    }
}
