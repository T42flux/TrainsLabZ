using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Assets;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Logical animation/event owner for one actual placed industry.
/// Events come from the immutable source KIN and the existing native frame/event
/// arithmetic, never a replacement completion timer.</summary>
internal sealed class IndustryAnimationClock922
{
    internal sealed record State(string Name,string Sha256,uint Flags,float Phase,float End,byte Active,
        float Age,float Rate,uint Previous,uint FrameA,uint FrameB,float Blend);
    internal sealed record Saved(string Kuid,string CatalogSha256,double? Clock,State[] Slots);
    private sealed record Slot(string Name,NativeKinAnimation Resource,float Speed,NativeAnimationState Animation);
    private readonly Dictionary<string,Slot> slots=new(StringComparer.Ordinal);
    private readonly string kuid,sha;
    private readonly bool originalMeshFrameSeek98;
    private double? lastClock;
    internal IndustryAnimationClock922(string assetsDirectory,string kuid)
        : this(assetsDirectory,kuid,false) {}
    internal IndustryAnimationClock922(string assetsDirectory,string kuid,bool northbayWaterProcess)
        : this(assetsDirectory,kuid,northbayWaterProcess,false) {}
    internal IndustryAnimationClock922(string assetsDirectory,string kuid,bool northbayWaterProcess,bool northbayLogDeck)
    {
        this.kuid=kuid;
        originalMeshFrameSeek98=northbayWaterProcess;
        if (northbayLogDeck)
        {
            // The exact static IM has no configured animation slot.
            sha=NorthbayLogDeck98.ConfigSha;
            return;
        }
        if (northbayWaterProcess)
        {
            sha=NativeIndustrySource83.NorthbayWaterAnimationSha98;
            string file=Path.Combine(assetsDirectory,"maps",NorthbayFreeDrive98.MapId,NativeIndustrySource83.NorthbayWaterAnimationFile98);
            var resource=NativeKinAnimation.Read(PreparedLocalVehicleStore98.Read(file,1024*1024,sha),sha);
            AddSlot("default",resource,1);
            // Child Init stops the default mesh. Seed its actual logical slot
            // on both fresh and detached adoption without firing a live scene effect.
            Apply("stop","default");
            return;
        }
        string folder=Path.Combine(assetsDirectory,"catalog");byte[] raw=File.ReadAllBytes(Path.Combine(folder,"industry-animations922.json"));sha=Convert.ToHexString(SHA256.HashData(raw)).ToLowerInvariant();
        if(sha!="59dfe01e21df702fe5cb0773e915b91fc692a677c894fc5c4b716bdd5284c0df")throw new InvalidDataException("Industry animation source catalogue changed.");
        using var doc=JsonDocument.Parse(raw);if(doc.RootElement.GetProperty("schema").GetString()!="original-industry-animation-resources/922")throw new InvalidDataException("Unknown industry animation source schema.");
        var catalogue=doc.RootElement.GetProperty("assets");
        // The USA unloader mesh table contains only static descargador.im.
        if (kuid == IndustryRuntime922.UsaCoalUnloaderKuid98 && !catalogue.TryGetProperty(kuid,out _)) return;
        var asset=catalogue.GetProperty(kuid);
        foreach(var entry in asset.GetProperty("slots").EnumerateArray())
        {
            string name=entry.GetProperty("name").GetString()!,relative=entry.GetProperty("resource").GetString()!;
            string file=Path.GetFullPath(Path.Combine(folder,relative));if(!file.StartsWith(Path.GetFullPath(folder)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Industry animation outside its catalogue.");
            var resource=NativeKinAnimation.Read(File.ReadAllBytes(file),entry.GetProperty("sha256").GetString());float speed=entry.GetProperty("loopSpeed").GetSingle();if(!float.IsFinite(speed))throw new InvalidDataException("Nonfinite source industry animation speed.");
            AddSlot(name,resource,speed);
        }
    }
    private void AddSlot(string name,NativeKinAnimation resource,float speed)
    {
        var animation=new NativeAnimationState{FrameCount=(uint)resource.FrameCount,Fps=resource.FramesPerSecond,Duration=resource.Duration,Rate=speed};
        animation.Interpolate();
        slots.Add(name,new(name,resource,speed,animation));
    }
    internal bool Apply(string operation,string name,float value=0)
    {
        if(!float.IsFinite(value))throw new InvalidDataException("Nonfinite original industry animation input.");
        if(!slots.TryGetValue(name,out var slot))return false; // genuinely absent source animation slot
        var a=slot.Animation;
        switch(operation)
        {
            case "frame":
                var frames=slot.Resource.FrameCount;
                // The original script setter 0x500110 uses count + 1. Frame
                // interpolation still uses count - 1 and seeds the previous
                // frame from the landed frame, before any event selection.
                float phase=originalMeshFrameSeek98 ? value/(frames+1) : frames<=1?0:value/(frames-1);
                a.SetDirectDrivePhase(phase);
                break;
            case "loop":a.SetFlag(1,true);a.SetRate(slot.Speed);a.Active=1;break;
            case "stop":a.Rate=0;a.Active=0;break;
            default:throw new InvalidDataException("Unknown typed industry animation operation.");
        }
        return true;
    }
    internal void Advance(double clock,Action<NativeAnimationEvents.Event> emit)
    {
        if(!double.IsFinite(clock)||clock<0||lastClock is double prior&&clock<prior)throw new InvalidDataException("Industry animation clock rewound without restoration.");
        float elapsed=lastClock is double old?(float)(clock-old):0;lastClock=clock;
        if(elapsed==0)return;
        foreach(var slot in slots.Values)
        {
            var a=slot.Animation;a.Advance(elapsed,p=>NativeAnimationEvents.Publish(a,slot.Resource.Events,p.Previous,p.FrameA,p.Loops,emit));
        }
    }
    internal (NativeKinAnimation Resource,NativeAnimationState State)? SlotState(string name)
        =>slots.TryGetValue(name,out var slot)?(slot.Resource,slot.Animation):null;
    internal Matrix4? Pose(string slotName,string? parent)
    {
        if(!slots.TryGetValue(slotName,out var slot))return null;
        if(parent is null)return Matrix4.Identity;
        var poses=new Matrix4[slot.Resource.Bones.Count];int target=-1;
        for(int i=0;i<poses.Length;i++)
        {
            var bone=slot.Resource.Bones[i];
            // KIN100 has already converted to active, parent-local rotations.
            // ANG1 0x994124 publishes them directly before 0x9f508c composes the hierarchy.
            var local=NativeVehicleAnimationModel.RenderActiveKinMatrix98(slot.Resource.SampleUnbound(i,slot.Animation));
            poses[i]=bone.Parent>=0?local*poses[bone.Parent]:local;if(bone.Name==parent)target=i;
        }
        if(target<0)throw new InvalidDataException("Industry source geometry parent is absent from its actual KIN.");
        return poses[target];
    }
    internal Saved Capture()=>new(kuid,sha,lastClock,slots.Values.Select(s=>{var a=s.Animation;return new State(s.Name,s.Resource.Sha256,a.Flags,a.Phase,a.End,a.Active,a.Age,a.Rate,a.PreviousFrame,a.FrameA,a.FrameB,a.Blend);}).ToArray());
    internal void Restore(Saved saved)
    {
        if(saved is null||saved.Kuid!=kuid||saved.CatalogSha256!=sha||saved.Clock is double time&&(!double.IsFinite(time)||time<0)||saved.Slots is null||saved.Slots.Length!=slots.Count||saved.Slots.Select(s=>s.Name).Distinct(StringComparer.Ordinal).Count()!=slots.Count)throw new InvalidDataException("Foreign industry animation checkpoint.");
        foreach(var s in saved.Slots)
        {
            if(!slots.TryGetValue(s.Name,out var slot)||slot.Resource.Sha256!=s.Sha256||s.FrameA>=slot.Resource.FrameCount||s.FrameB>=slot.Resource.FrameCount||s.Active>1||!float.IsFinite(s.Phase)||s.Phase<0||s.Phase>1||!float.IsFinite(s.End)||s.End<0||s.End>1||!float.IsFinite(s.Age)||!float.IsFinite(s.Rate)||!float.IsFinite(s.Blend))throw new InvalidDataException("Invalid industry animation frame owner.");
        }
        lastClock=saved.Clock;foreach(var s in saved.Slots){var a=slots[s.Name].Animation;a.Flags=s.Flags;a.Phase=s.Phase;a.End=s.End;a.Active=s.Active;a.Age=s.Age;a.Rate=s.Rate;a.PreviousFrame=s.Previous;a.FrameA=s.FrameA;a.FrameB=s.FrameB;a.Blend=s.Blend;}
    }
}

internal sealed class IndustryRuntime922:IIndustryEffects922
{
    internal sealed record Effect(string Operation,string Slot,float Value,string? Payload=null);
    internal sealed record Saved(IndustryScriptState922.Saved Script,IndustryProcesses922.Saved Processes,IndustryAnimationClock922.Saved Animations);
    internal const string UsaCoalUnloaderKuid98 = "86311:45052";
    internal static bool IsUsaCoalUnloader98(NativeIndustrySource83.Industry owner) =>
        owner.Kuid == UsaCoalUnloaderKuid98 && owner.ClassName == "PowerStation";
    internal IndustryScriptState922 Script {get;}
    internal IndustryProcesses922 Processes {get;}
    internal IndustryAnimationClock922 Animations {get;}
    private readonly Action<Effect> effect;
    private readonly Action replay,reenter;
    private readonly (string Queue,string Slot)[] queueVisuals;
    private readonly Func<string,uint> quantity,capacity;
    internal IndustryRuntime922(NativeIndustrySource83.Industry source,string assetsDirectory,Func<string,uint> quantity,
        Func<string,uint> capacity,Action<string,uint> write,Action<Effect> effect,Action replay,Action reenter,bool initialize=true)
    {
        this.effect=effect;this.replay=replay;this.reenter=reenter;this.quantity=quantity;this.capacity=capacity;Script=new(source.ClassName,IsUsaCoalUnloader98(source),source.NorthbayWaterProcess98,source.NorthbayLogDeck98);Animations=new(assetsDirectory,source.HighlandPresentationKuid98??source.Kuid,source.NorthbayWaterProcess98,source.NorthbayLogDeck98);
        queueVisuals=source.Config.GetProperty("queues").EnumerateObject().Where(q=>q.Value.TryGetProperty("animated-mesh",out _)).Select(q=>(q.Name,q.Value.GetProperty("animated-mesh").GetString()!)).ToArray();
        JsonElement defaultRecipes=source.Config.GetProperty("processes");
        JsonElement? placedRecipes=IsUsaCoalUnloader98(source)?ReadPlacedCoalProcesses98(source.Properties):null;
        Processes=new(placedRecipes??defaultRecipes,quantity,capacity,write,
            name=>Script.NotifyStarted(name,this),name=>Script.NotifyFinished(name,this),(major,minor)=>
            {
                Script.Message(major,minor,this);
                if (major is "Process-Start" or "Process-Stop") Post(major,minor);
            },placedRecipes.HasValue?defaultRecipes:null);
        if(initialize)Script.Initialize(this);
    }

    // BaseIndustry.SetProperties clears the configured recipes when the
    // placed IPIC list exists, then restores the duration, enabled flag and
    // input/output bindings from the placed object's process records.
    private static JsonElement? ReadPlacedCoalProcesses98(JsonElement properties)
    {
        static int Number(JsonElement parent,string key,int fallback=0)
        {
            if(!parent.TryGetProperty(key,out var item))return fallback;
            return checked((int)(item.ValueKind==JsonValueKind.Array?item[0]:item).GetDouble());
        }
        int products=Number(properties,"baseindustry.ipiccollectionsize");
        if(products==0)return null;
        int duration=0,enabled=0;
        var inputs=new Dictionary<string,object>(StringComparer.Ordinal);
        var outputs=new Dictionary<string,object>(StringComparer.Ordinal);
        for(int product=0;product<products;product++)
        {
            var block=properties.GetProperty("baseindustry.ipiccollection"+product);
            int processCount=Number(block,"processes.size");
            for(int index=0;index<processCount;index++)
            {
                var process=block.GetProperty("processes"+index);
                if(process.GetProperty("process.name").GetString()!="coal_consumer")continue;
                duration=Number(process,"process.duration");
                enabled=Number(process,"process.startenabled");
                ReadAmount("in",inputs);
                ReadAmount("out",outputs);
                void ReadAmount(string side,Dictionary<string,object> destination)
                {
                    int queueIndex=Number(process,"process."+side+"queueindex",-1);
                    if(queueIndex<0||queueIndex>=Number(block,"queues.size"))return;
                    string queue=block.GetProperty("queues"+queueIndex).GetProperty("queue.queuename").GetString()!;
                    destination[queue]=new{queue,amount=Number(process,"process."+side+"amount")};
                }
            }
        }
        return JsonSerializer.SerializeToElement(new Dictionary<string,object>
        {
            ["coal_consumer"]=new Dictionary<string,object>
            {
                ["duration"]=duration,["start-enabled"]=enabled,["inputs"]=inputs,["outputs"]=outputs
            }
        });
    }
    internal void Tick(double clock,int frame)
    {
        Processes.Tick(clock,frame);Animations.Advance(clock,e=>
        {
            // Original EVNTtype4is a script animation message; type0 names a
            // source sound (including slash-prefixed loop stops). Treating every
            // type0sound as a script event strands the real animstop/animfin gate.
            if(e.Type==4&&e.Name is{}name)Script.Message("Animation-Event",name,this);
            else if(e.Type==0&&e.Name is{}sound)effect(new("sound","",0,sound));
        });
        foreach(var visual in queueVisuals)
            if(Animations.SlotState(visual.Slot)is{}slot)
            {uint size=capacity(visual.Queue);Animations.Apply("frame",visual.Slot,size==0?0:(float)quantity(visual.Queue)/size*(slot.Resource.FrameCount-1));}
    }
    internal void Message(string major,string minor)=>Script.Message(major,minor,this);
    public bool Input(string p)=>Processes.Input(p);public void Started(string p)=>Processes.Started(p);
    public void Output(string p)=>Processes.Output(p);public void Finished(string p)=>Processes.Finished(p);public void Cancelled(string p)=>Processes.Cancelled(p);
    public void Enable(string p,bool enabled)=>Processes.Enable(p,enabled);
    public void Frame(string mesh,float frame){Animations.Apply("frame",mesh,frame);effect(new("frame",mesh,frame));}
    public void Loop(string mesh){Animations.Apply("loop",mesh);effect(new("loop",mesh,0));}
    public void Stop(string mesh){Animations.Apply("stop",mesh);effect(new("stop",mesh,0));}
    public void Particles(string payload)=>effect(new("pfx","",0,payload));
    public void Post(string major,string minor)=>effect(new("post",major,0,minor));
    public void ReplayStopped()=>replay();public void Reenter()=>reenter();
    internal Saved Capture()=>new(Script.Capture(),Processes.Capture(),Animations.Capture());
    internal void Restore(Saved saved)
    {
        ArgumentNullException.ThrowIfNull(saved);var old=Capture();
        try{Script.Restore(saved.Script);Processes.Restore(saved.Processes);Animations.Restore(saved.Animations);}
        catch{Script.Restore(old.Script);Processes.Restore(old.Processes);Animations.Restore(old.Animations);throw;}
    }
}
