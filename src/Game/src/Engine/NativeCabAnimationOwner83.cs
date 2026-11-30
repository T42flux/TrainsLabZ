using System.Security.Cryptography;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public enum NativeCabAnimationOperation83 { SetSpeed,StartLoop,Stop,SetFrame922 }

/// <summary>Original DD40 interior KIN slots on their own SKEL/ATCH receivers.
/// Source clocks and poses are per vehicle; a shared rendered cab is only a view.
/// GPU admission is supplied by that actual view and never inferred from a file.</summary>
public sealed class NativeCabAnimationOwner83
{
    public sealed record Bone(string Name,int Parent,Vector3 Translation,Quaternion Rotation);
    public sealed record Part(int MeshId,string? Parent,int Vertices);
    public sealed record AnimationClock(uint Flags,byte ResourceFlags,float Phase,float End,byte Active,float Age,float Rate,
        uint Previous,uint FrameA,uint FrameB,float Blend,float Period);
    public sealed record SlotSnapshot(string Name,string ResourceSha,float Speed,float FixedFrame,float Remaining,float Slope,
        bool Initialized,bool Pending,bool LoopRequested,AnimationClock Clock);
    public sealed record Snapshot(string Vehicle,string Interior,string MetadataSha,double? LastClock,SlotSnapshot[] Slots);
    public sealed record PublishedEvent(string Slot,string? Name,uint Type,uint Frame);
    private sealed class Slot
    {
        internal required string Name;
        internal required NativeKinAnimation Resource;
        internal required Bone[] Bones;
        internal required Part[] Parts;
        internal required Matrix4 Attachment;
        internal required NativeMeshSlotAnimation Holder;
        internal required NativeKinPose[] Rest;
        internal required NativeKinPose[][] Frames;
        internal required Matrix4[] World;
        internal bool Initialized,LoopRequested;
    }
    public string VehicleKey {get;}
    public string Interior {get;}
    public string MetadataSha256 {get;}
    private string? _catalogDirectory922,_metadataFile922;
    private readonly Dictionary<string,Slot> slots=new(StringComparer.Ordinal);
    private readonly Dictionary<int,Matrix4> partPoses=[];
    private double? lastClock;
    public bool Admitted {get;private set;}
    public int SourcePartCount=>slots.Values.Sum(s=>s.Parts.Length);
    public long Publications {get;private set;}
    private NativeCabAnimationOwner83(string vehicle,string interior,string hash)
    {VehicleKey=vehicle;Interior=interior;MetadataSha256=hash;}
    private bool AcceptsMetadata922(string previous)
        =>_catalogDirectory922 is{}folder&&_metadataFile922 is{}file&&SourceCatalogueLineage922.ResourceHeaderOnly(folder,file,MetadataSha256,previous);
    public static NativeCabAnimationOwner83 Load(string assetsDir,string vehicle,string interior)
    {
        bool class47=interior=="79563:1205";
        string folder=Path.Combine(assetsDir,"catalog");string path=Path.Combine(folder,class47?"cab_animation_resources922-class47.json":"cab_animation_resources83.json");
        byte[] bytes=File.ReadAllBytes(path);using var document=JsonDocument.Parse(bytes);var root=document.RootElement;
        if(root.GetProperty("schema").GetString()!="trainzlab-original-cab-animation-resources/1"||root.GetProperty("interior").GetString()!=interior)
            throw new InvalidDataException("Original interior animation source differs from its actual receiver.");
        void Check(string file,string property)
        {if(!Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(folder,file)))).Equals(root.GetProperty(property).GetString(),StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Original interior animation binding changed: "+file);}
        Check("cab_control_sources.json","cabControlsSha256");Check(class47?"cab/79563_1205/cab_manifest.json":"cab/-3_10085/cab_manifest.json","cabManifestSha256");
        var result=new NativeCabAnimationOwner83(vehicle,interior,Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()){_catalogDirectory922=folder,_metadataFile922=Path.GetFileName(path)};
        foreach(var row in root.GetProperty("slots").EnumerateArray())
        {
            string name=row.GetProperty("name").GetString()!;string relative=row.GetProperty("kin").GetString()!;
            string resourcePath=Path.GetFullPath(Path.Combine(folder,relative));
            if(!resourcePath.StartsWith(Path.GetFullPath(folder)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Cab KIN path escapes its source catalog.");
            var resource=NativeKinAnimation.Read(File.ReadAllBytes(resourcePath),row.GetProperty("kinSha256").GetString());
            var bones=row.GetProperty("bones").EnumerateArray().Select(b=>
            {
                var t=b.GetProperty("translation");var q=b.GetProperty("quaternion");
                return new Bone(b.GetProperty("name").GetString()!,b.GetProperty("parent").GetInt32(),
                    new(t[0].GetSingle(),t[1].GetSingle(),t[2].GetSingle()),new(q[0].GetSingle(),q[1].GetSingle(),q[2].GetSingle(),q[3].GetSingle()));
            }).ToArray();
            if(bones.Length==0||bones.Select(b=>b.Name).Distinct(StringComparer.Ordinal).Count()!=bones.Length||
               bones.Where((b,i)=>b.Parent< -1||b.Parent>=i).Any())throw new InvalidDataException("Invalid original interior SKEL hierarchy.");
            var parts=row.GetProperty("parts").EnumerateArray().Select(p=>new Part(p.GetProperty("meshId").GetInt32(),
                p.GetProperty("parent").GetString(),p.GetProperty("vertices").GetInt32())).ToArray();
            if(parts.Length==0||parts.Any(p=>p.Vertices<=0||p.Parent is not null&&!bones.Any(b=>b.Name==p.Parent)))throw new InvalidDataException("Interior part has no actual SKEL receiver.");
            var att=row.GetProperty("attachment");var pos=att.GetProperty("position");float[] rotation=att.GetProperty("orientation").EnumerateArray().Select(v=>v.GetSingle()).ToArray();
            var attachment=VehicleBoneCatalogue.ToRenderMatrix(new(pos[0].GetSingle(),pos[1].GetSingle(),pos[2].GetSingle()),rotation);
            var rest=bones.Select(b=>NativeKinMath.NormalizeV100(b.Translation,b.Rotation)).ToArray();
            var channels=resource.Bones.Select((b,i)=>(b.Name,i)).ToDictionary(p=>p.Name,p=>p.i,StringComparer.Ordinal);
            var frames=new NativeKinPose[resource.FrameCount][];
            for(int frame=0;frame<frames.Length;frame++)
                frames[frame]=bones.Select((b,i)=>b.Name.StartsWith("b.",StringComparison.Ordinal)&&channels.TryGetValue(b.Name,out int channel)?
                    NativeKinMath.ParentRelative(resource.Frame(frame,channel),rest[i]):new NativeKinPose(Vector3.Zero,Quaternion.Identity)).ToArray();
            var animation=new NativeAnimationState{Rate=0,Flags=0x200,FrameCount=(uint)resource.FrameCount,Duration=resource.Duration,Fps=resource.FramesPerSecond};
            var holder=new NativeMeshSlotAnimation(animation,(uint)resource.FrameCount,row.GetProperty("loopSpeed").GetSingle(),-1,()=>{},modifierAvailable:false);
            result.slots.Add(name,new(){Name=name,Resource=resource,Bones=bones,Parts=parts,Attachment=attachment,
                Rest=rest,Frames=frames,World=new Matrix4[bones.Length],Holder=holder});
        }
        string[] expected=class47?["wipersdriver","wiperssecondman"]:["fan","wipers"];
        if(result.slots.Count!=2||expected.Any(name=>!result.slots.ContainsKey(name)))throw new InvalidDataException("Original interior slot inventory changed: "+interior);
        return result;
    }
    /// <summary>The renderer passes actual GPU-resident part identities/counts.
    /// A source catalog alone never marks the modifier available.</summary>
    public void AdmitRenderedParts83(IReadOnlyDictionary<int,int> renderedParts)
    {
        if(slots.Values.SelectMany(s=>s.Parts).Any(p=>!renderedParts.TryGetValue(p.MeshId,out int vertices)||vertices!=p.Vertices))
            throw new InvalidDataException("Interior animation GPU parts differ from original KIN/SKEL binding.");
        if(Admitted)return;
        foreach(var slot in slots.Values)
        {
            var h=slot.Holder;var a=h.Animation!;h.SetModifierAvailable(true);
            if(!slot.Initialized||h.PendingModifierStores)
            {
                a.Flags=0x200;a.ResourceFlags=0;a.Phase=0;a.End=1;a.Active=0;a.Age=0;a.Rate=0;
                a.PreviousFrame=0;a.FrameA=0;a.FrameB=0;a.Blend=0;a.Period=0;
                if(h.FixedFrame>=0)h.ApplyFrame(h.FixedFrame);
                else if(slot.LoopRequested){h.SetRate(h.Speed);a.SetFlag(1,true);a.Active=1;}
                h.PendingModifierStores=false;slot.Initialized=true;
            }
        }
        Admitted=true;Publish();
    }
    public void ReleaseRenderedParts83()
    {Admitted=false;foreach(var slot in slots.Values)slot.Holder.SetModifierAvailable(false);partPoses.Clear();}
    public bool Apply(NativeCabAnimationOperation83 operation,string name,float value=0)
    {
        if(!float.IsFinite(value))throw new InvalidDataException("Interior animation input is not finite.");
        // Original slot-name wrappers return no-op for a genuinely absent name.
        if(!slots.TryGetValue(name,out var slot))return true;
        var h=slot.Holder;var a=h.Animation!;
        if(operation==NativeCabAnimationOperation83.SetSpeed)h.SetSpeed(value);
        else if(operation==NativeCabAnimationOperation83.StartLoop)
        {
            slot.LoopRequested=true;h.FixedFrame=-1;
            if(h.ModifierAvailable){h.SetRate(h.Speed);a.SetFlag(1,true);a.Active=1;}
            else h.PendingModifierStores=true;
        }
        else if(operation==NativeCabAnimationOperation83.Stop)
        {
            slot.LoopRequested=false;
            if(h.ModifierAvailable){a.Rate=0;a.Active=0;}else h.PendingModifierStores=true;
        }
        else if(operation==NativeCabAnimationOperation83.SetFrame922)
        {
            h.FixedFrame=value;
            if(h.ModifierAvailable)h.ApplyFrame(value);else h.PendingModifierStores=true;
        }
        else return false;
        if(Admitted)Publish();return true;
    }
    public void Advance(double clock,Action<PublishedEvent> publish)
    {
        if(!double.IsFinite(clock)||clock<0)throw new InvalidDataException("Invalid interior animation clock.");
        if(lastClock is double previous&&clock<previous)throw new InvalidDataException("Interior animation clock rewound without restoration.");
        float elapsed=lastClock is double old?(float)(clock-old):0;lastClock=clock;
        if(!Admitted||elapsed==0)return;
        foreach(var slot in slots.Values)
        {
            slot.Holder.AdvanceTimed(elapsed);var a=slot.Holder.Animation!;
            a.Advance(elapsed,p=>NativeAnimationEvents.Publish(a,slot.Resource.Events,p.Previous,p.FrameA,p.Loops,
                e=>publish(new(slot.Name,e.Name,e.Type,e.Frame))));
        }
        Publish();
    }
    private void Publish()
    {
        partPoses.Clear();
        foreach(var slot in slots.Values)
        {
            var animation=slot.Holder.Animation!;
            for(int index=0;index<slot.Bones.Length;index++)
            {
                var rest=slot.Rest[index];var delta=NativeKinMath.Sample(slot.Frames[(int)animation.FrameA][index],slot.Frames[(int)animation.FrameB][index],animation.Blend);
                var translated=NativeKinMath.Rotate(rest.Rotation,delta.Translation);
                var pose=new NativeKinPose(new(rest.Translation.X+translated.X,rest.Translation.Y+translated.Y,rest.Translation.Z+translated.Z),NativeKinMath.Multiply(rest.Rotation,delta.Rotation));
                Matrix4 local=NativeVehicleAnimationModel.RenderMatrix(pose);
                slot.World[index]=slot.Bones[index].Parent>=0?local*slot.World[slot.Bones[index].Parent]:local;
            }
            foreach(var part in slot.Parts)
                partPoses.Add(part.MeshId,(part.Parent is null?Matrix4.Identity:slot.World[Array.FindIndex(slot.Bones,b=>b.Name==part.Parent)])*slot.Attachment);
        }
        Publications++;
    }
    public Matrix4? PartPose(int meshId)=>Admitted&&partPoses.TryGetValue(meshId,out var pose)?pose:null;
    public Snapshot Capture()=>new(VehicleKey,Interior,MetadataSha256,lastClock,slots.Values.Select(s=>
    {
        var h=s.Holder;var a=h.Animation!;
        return new SlotSnapshot(s.Name,s.Resource.Sha256,h.Speed,h.FixedFrame,h.Remaining,h.Slope,s.Initialized,h.PendingModifierStores,s.LoopRequested,
            new(a.Flags,a.ResourceFlags,a.Phase,a.End,a.Active,a.Age,a.Rate,a.PreviousFrame,a.FrameA,a.FrameB,a.Blend,a.Period));
    }).ToArray());
    public void RestoreLogical(Snapshot saved)
    {
        if(saved.Vehicle!=VehicleKey||saved.Interior!=Interior||saved.MetadataSha!=MetadataSha256&&!AcceptsMetadata922(saved.MetadataSha)||saved.Slots is null||saved.Slots.Length!=slots.Count||
           saved.Slots.Select(s=>s.Name).Distinct().Count()!=slots.Count||saved.LastClock is double clock&&(!double.IsFinite(clock)||clock<0))
            throw new InvalidDataException("Saved interior animation source identity differs.");
        foreach(var row in saved.Slots)
        {
            if(!slots.TryGetValue(row.Name,out var s)||row.ResourceSha!=s.Resource.Sha256||
               !new[]{row.Speed,row.FixedFrame,row.Remaining,row.Slope,row.Clock.Phase,row.Clock.End,row.Clock.Age,row.Clock.Rate,row.Clock.Blend,row.Clock.Period}.All(float.IsFinite)||
               row.Remaining<0||row.Clock.Active>1||row.Clock.FrameA>=s.Resource.FrameCount||row.Clock.FrameB>=s.Resource.FrameCount)
                throw new InvalidDataException("Invalid saved interior animation slot/clock.");
        }
        foreach(var row in saved.Slots)
        {
            var s=slots[row.Name];var h=s.Holder;var a=h.Animation!;var c=row.Clock;
            h.Speed=row.Speed;h.FixedFrame=row.FixedFrame;h.Remaining=row.Remaining;h.Slope=row.Slope;h.PendingModifierStores=row.Pending;
            s.Initialized=row.Initialized;s.LoopRequested=row.LoopRequested;
            a.Flags=c.Flags;a.ResourceFlags=c.ResourceFlags;a.Phase=c.Phase;a.End=c.End;a.Active=c.Active;a.Age=c.Age;a.Rate=c.Rate;
            a.PreviousFrame=c.Previous;a.FrameA=c.FrameA;a.FrameB=c.FrameB;a.Blend=c.Blend;a.Period=c.Period;
        }
        lastClock=saved.LastClock;
    }
}
