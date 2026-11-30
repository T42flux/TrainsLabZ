using System.Security.Cryptography;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Physical-car SoundScript ownership. Model type0 events retain
/// their source names; physics coupling and animation type4/10 stay separate.
/// Voice admission and persisted backend state are explicit desktop adapters.</summary>
public sealed partial class VehicleSoundScriptSystem : IDisposable
{
    private sealed record Asset(string Kuid,NativeSoundScriptOwner.Group[] Groups);
    private sealed record Recipe(string Owner,string Group,string Sample);
    private sealed class Instance : NativeSoundScriptOwner.IVoices
    {
        public required VehicleSoundScriptSystem System;
        public required TrainVehicle Car;
        public required Asset Asset;
        public required NativeSoundScriptOwner Owner;
        public NativeVehicleAnimationModel? Model;
        public Action<NativeVehicleAnimationModel.AnimationEvent>? Handler;
        public int Generation;
        public string? Start(NativeSoundScriptOwner.Group group,string sample,float gain)
        {
            string id=SampleId(Asset.Kuid,sample);
            if(!System._audio.HasSound(id)){System._audio.OriginalSampleMissing(id);return null;}
            string tag=Prefix(Car.SourceKey)+group.Name+":"+(++Generation);
            if(!System._audio.Play(id,group.Positional?System._position(Car):null,gain,group.RepeatMaximum<=0,
                tag,AudioEngine.VoiceClass.Driving,group.ReferenceDistance,
                group.Positional ? group.SourceMaximumDistance : AudioEngine.HornMaximumDistance,true,1))return null;
            // All currently authored vehicle groups explicitly use nostartdelay1.
            // Do not silently invent a clock-seeded delay for future content.
            if(!group.NoStartDelay)throw new InvalidDataException("Unbound vehicle SoundScript start-delay producer.");
            if(group.RepeatMaximum>0)System._audio.ObserveOneShotCompletion(tag,_=>Owner.Completed(tag,System.Clock));
            System._recipes[tag]=new(Car.SourceKey,group.Name,sample);System.Started++;return tag;
        }
        public void Gain(string voice,float gain)=>System._audio.UpdateVoice(voice,gain:gain);
        public void Release(string voice,int milliseconds)=>System._audio.ReleaseVoice(voice,milliseconds);
        public void Stop(string voice)=>System._audio.Stop(voice);
    }
    private readonly AudioEngine _audio;
    private readonly NativeNormalSession _session;
    private readonly Func<TrainVehicle,Vector3> _position;
    private readonly Func<float> _clock;
    private readonly Dictionary<string,Asset> _assets;
    private readonly Dictionary<TrainVehicle,Instance> _owners=[];
    private readonly Dictionary<string,Recipe> _recipes=new(StringComparer.Ordinal);
    private readonly HashSet<string> _retainedRecipes07 = new(StringComparer.Ordinal);
    private readonly List<string> _expiredRecipes07 = [];
    private readonly string _catalogSha;
    private readonly SceneAssets _source;
    private bool _disposed;
    public int Started {get;private set;}
    public int ModelEvents {get;private set;}
    public int Owners=>_owners.Count;
    private float Clock=>_clock();
    private static string Prefix(string key)=>"vehicle-owner:"+key+":";
    private static string SampleId(string kuid,string sample)=>"vehicle-script:"+kuid+":"+sample;
    private static string CatalogPath(SceneAssets assets)=>Path.Combine(assets.AssetsDir,"sounds","vehicles","catalog.json");
    private static float Number(JsonElement tags,string key,float fallback)
    {
        if(!tags.TryGetProperty(key,out var v))return fallback;
        return v.ValueKind==JsonValueKind.Array?v[0].GetSingle():v.GetSingle();
    }
    private static string Text(JsonElement tags,string key)=>tags.TryGetProperty(key,out var v)?v.GetString()!:"";
    private static Dictionary<string,Asset> ReadAssets(SceneAssets assets,AudioEngine? audio,out string sha)
    {
        byte[] bytes=File.ReadAllBytes(CatalogPath(assets));sha=Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        using var doc=JsonDocument.Parse(bytes);var root=doc.RootElement;
        if(root.GetProperty("schema").GetString()!="original-vehicle-sound-scripts/1")throw new InvalidDataException("Unknown vehicle SoundScript catalogue.");
        var result=new Dictionary<string,Asset>(StringComparer.Ordinal);
        foreach(var entry in root.GetProperty("assets").EnumerateObject())
        {
            var groups=new List<NativeSoundScriptOwner.Group>();
            if(entry.Value.GetProperty("kind").GetString()!="traincar")throw new InvalidDataException("Non-traincar vehicle SoundScript owner.");
            foreach(var g in entry.Value.GetProperty("groups").EnumerateObject())
            {
                var t=g.Value.GetProperty("parameters");float repeat=Number(t,"repeat-delay",0);
                var distance=t.GetProperty("distance");string attachment=Text(t,"attachment");
                if(Number(t,"nostartdelay",0)!=1||attachment.Length!=0||Number(t,"ambient",0)!=0||t.TryGetProperty("value-range",out _))
                    throw new InvalidDataException("Vehicle SoundScript has an unbound authored mode: "+entry.Name+"/"+g.Name);
                groups.Add(new(g.Name,Text(t,"trigger"),g.Value.GetProperty("samples").EnumerateArray().Select(s=>s.GetString()!).ToArray(),
                    repeat,repeat,0,0,Number(t,"volume",1),distance[0].GetSingle(),distance[1].GetSingle(),true,true,
                    (int)Number(t,"priority",1),attachment,Number(t,"trigger-delay",0)));
            }
            foreach(var f in entry.Value.GetProperty("files").EnumerateObject())
                audio?.RegisterOriginalSample(SampleId(entry.Name,f.Name),"vehicles/"+f.Value.GetProperty("file").GetString(),
                    f.Value.GetProperty("source").GetProperty("sha256").GetString()!);
            if(entry.Value.GetProperty("missingSamples").GetArrayLength()!=0)throw new InvalidDataException("Vehicle SoundScript recording is absent.");
            result.Add(entry.Name,new(entry.Name,groups.ToArray()));
        }
        return result;
    }
    public VehicleSoundScriptSystem(SceneAssets assets,AudioEngine audio,NativeNormalSession session,
        Func<TrainVehicle,Vector3> position,Func<float> clock)
    {
        _source=assets;_audio=audio;_session=session;_position=position;_clock=clock;
        _assets=ReadAssets(assets,audio,out _catalogSha);Reconcile();
        session.Audio?.SetAssetSoundScriptHandler(Trigger);
    }
    private Instance NewOwner(TrainVehicle car,Asset asset)
    {
        var instance=new Instance{System=this,Car=car,Asset=asset,Owner=null!};
        instance.Owner=new NativeSoundScriptOwner(asset.Groups,instance,_session.SoundScriptInteger,_session.SoundScriptRange);
        return instance;
    }
    private readonly HashSet<TrainVehicle> _reconcileCars96=new();
    private readonly List<TrainVehicle> _reconcileGone96=new();
    private int _reconcileDepth96;
    private void Reconcile()
    {
        // build96: reuse the per-frame sets (identical contents and order); re-entry gets fresh ones.
        var cars=_reconcileDepth96==0?_reconcileCars96:new HashSet<TrainVehicle>();cars.Clear();
        var gone=_reconcileDepth96==0?_reconcileGone96:new List<TrainVehicle>();gone.Clear();
        _reconcileDepth96++;
        try
        {
        if (_session.World.NativeWorld is { } native)
        {
            foreach (var manager in native.Managers)
                foreach (var vehicle in manager.Members) cars.Add(vehicle);
        }
        else
        {
            foreach (var train in _session.World.Trains)
                if (!train.Consumed)
                    foreach (var vehicle in train.Vehicles) cars.Add(vehicle);
        }
        foreach(var car in _owners.Keys)if(!cars.Contains(car))gone.Add(car);
        foreach(var car in gone)
        {
            Retire(_owners[car]);_owners.Remove(car);
        }
        foreach(var car in cars)
        {
            if(!_assets.TryGetValue(car.Spec.Traincar,out var asset))continue;
            if(!_owners.TryGetValue(car,out var owner)){owner=NewOwner(car,asset);_owners.Add(car,owner);}
            var model=_session.World.VehicleAnimation(car);if(ReferenceEquals(model,owner.Model))continue;
            if(owner.Model is{} old&&owner.Handler is{} oldHandler)old.EventPublished-=oldHandler;
            owner.Model=model;
            owner.Handler=e=>{if(e.Type==0&&e.Name is{} name){ModelEvents++;Trigger(car,name);}};
            if(model is not null)model.EventPublished+=owner.Handler;
        }
        }
        finally{_reconcileDepth96--;}
    }
    private void ReleaseMissingVoiceOwners08(Instance instance)
    {
        foreach (var state in instance.Owner.States)
            if (state.Voice is { } tag && !_audio.IsVoiceCompletionPending(tag) && !_audio.IsPlaying(tag))
                state.Voice = null;
    }

    public bool Trigger(TrainVehicle car,string trigger)
    {
        if(_disposed)return false;Reconcile();
        if(!_owners.TryGetValue(car,out var owner))return false;
        ReleaseMissingVoiceOwners08(owner);
        string name=trigger.StartsWith('/')?trigger[1..]:trigger;
        if(!owner.Asset.Groups.Any(g=>g.Trigger==name))return false;
        owner.Owner.Trigger(trigger,Clock);return true;
    }
    public bool Event(GslSoundEvent message)
    {
        if(message.EventKind!="sound-script"||message.SourceKey is not{} key||message.AssetKuid is not{} kuid)return false;
        Reconcile();var owner=_owners.Values.SingleOrDefault(i=>i.Car.SourceKey==key&&i.Asset.Kuid==kuid);
        return owner is not null&&Trigger(owner.Car,(message.Stop?"/":"")+message.Name);
    }
    public void Tick()
    {
        if(_disposed)return;Reconcile();
        if (_recipes.Count == 0) return;
        _retainedRecipes07.Clear();
        // Triggered groups are not made ambient by polling them. Retain the
        // source voice's gain/clock policy and update only the physical position.
        foreach(var voice in _audio.LiveVoices())
        {
            if(voice.Tag is not{} tag||!tag.StartsWith("vehicle-owner:",StringComparison.Ordinal))continue;
            string original=BaseTag(tag);
            _retainedRecipes07.Add(original);
            if(_recipes.TryGetValue(original,out var recipe)&&_owners.Values.SingleOrDefault(o=>o.Car.SourceKey==recipe.Owner)is{} owner)
                _audio.UpdateVoice(tag,position:_position(owner.Car));
        }
        foreach (var owner in _owners.Values)
            foreach (var state in owner.Owner.States)
                if (state.Voice is { } active) _retainedRecipes07.Add(active);
        _expiredRecipes07.Clear();
        foreach (string tag in _recipes.Keys)
            if (!_retainedRecipes07.Contains(tag)) _expiredRecipes07.Add(tag);
        foreach (string tag in _expiredRecipes07) _recipes.Remove(tag);
        _expiredRecipes07.Clear();
    }
    private static string BaseTag(string tag)
    {int p=tag.LastIndexOf(":release:",StringComparison.Ordinal);return p>=0?tag[..p]:tag;}
    private void Retire(Instance owner)
    {
        if(owner.Model is{} model&&owner.Handler is{} handler)model.EventPublished-=handler;
        owner.Owner.StopAll();_audio.StopVoiceFamily(Prefix(owner.Car.SourceKey));
        foreach(string tag in _recipes.Where(p=>p.Value.Owner==owner.Car.SourceKey).Select(p=>p.Key).ToArray())_recipes.Remove(tag);
    }
    public void Dispose()
    {
        if(_disposed)return;_disposed=true;_session.Audio?.SetAssetSoundScriptHandler(null);
        foreach(var owner in _owners.Values)Retire(owner);_owners.Clear();_recipes.Clear();
    }
}
