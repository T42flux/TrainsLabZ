using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed partial class NativeVehicleAnimationModel
{
    public sealed class MeshSlot
    {
        public VehicleMeshSlotCatalogue.Slot Definition {get;}
        public NativeKinAnimation Resource {get;}
        public NativeMeshSlotAnimation Holder {get;}
        public bool Visible {get;set;}
        private readonly Skeleton _skeleton;
        internal bool Initialized;
        internal MeshSlot(VehicleAnimationCatalogue catalogue,VehicleMeshSlotCatalogue.Slot definition,Action request)
        {
            Definition=definition;Resource=catalogue.Animations[definition.Animation];Visible=definition.AutoCreate;
            // Actual189428 open arguments override the raw9900a4 Rate1
            // constructor to0. Configured looping starts only in Admit().
            var animation=new NativeAnimationState{Rate=0,Flags=0x200,FrameCount=(uint)Resource.FrameCount,Duration=Resource.Duration,Fps=Resource.FramesPerSecond};
            Holder=new(animation,(uint)Resource.FrameCount,definition.LoopSpeed,-1,request,modifierAvailable:false);
            _skeleton=new(catalogue.Models[definition.Model],Resource);
        }
        internal void Admit()
        {
            bool apply=!Initialized||Holder.PendingModifierStores;
            if(apply)
            {
                //189428 creates a new modifier with these exact stores.
                // A pending API must not inherit the old GPU resource's
                // saved loop/rate while its source holder+C was unavailable.
                var a=Holder.Animation!;a.Flags=0x200;a.ResourceFlags=0;
                a.Phase=0;a.End=1;a.Active=0;a.Age=0;a.Rate=0;
                a.PreviousFrame=0;a.FrameA=0;a.FrameB=0;a.Blend=0;a.Period=0;
            }
            Holder.SetModifierAvailable(true);
            if(!apply)return;
            Initialized=true;
            //500CD0 seeds fixed-frame-1 and the authored speed.50B010 either
            // restores a nonnegative saved frame, or starts189334 loop mode.
            if(Holder.Speed!=0&&Holder.FixedFrame==-1)
            {Holder.SetRate(Holder.Speed);Holder.Animation!.SetFlag(1,true);}
            else if(Holder.FixedFrame>=0)Holder.ApplyFrame(Holder.FixedFrame);
            Holder.PendingModifierStores=false;
        }
        internal void Publish()=>_skeleton.Publish(Holder.Animation);
        internal Matrix4 Pose(string? parent)=>
            (parent is null?Matrix4.Identity:_skeleton.World[_skeleton.Names[parent]])*Definition.Attachment;
    }
    private readonly Dictionary<string,MeshSlot> _meshSlots=new(StringComparer.Ordinal);
    private readonly Dictionary<int,IReadOnlyList<Matrix4>> _slotPartInstances=[];
    private bool _slotUpdateRequested;
    private string _meshSlotMetadataSha256="";
    private VehicleMeshSlotCatalogue? _meshSlotCatalogue922;
    public IReadOnlyDictionary<string,MeshSlot> MeshSlots=>_meshSlots;
    public bool SlotUpdateRequested=>_slotUpdateRequested;
    private void ConfigureMeshSlots(VehicleAnimationCatalogue catalogue)
    {
        _meshSlotMetadataSha256=catalogue.MeshSlots.MetadataFor98(Definition.Kuid);
        _meshSlotCatalogue922=catalogue.MeshSlots;
        foreach(var definition in catalogue.MeshSlots.Find(Definition.Kuid))
            _meshSlots.Add(definition.Name,new(catalogue,definition,()=>_slotUpdateRequested=true));
    }
    private void AdmitMeshSlots(){foreach(var slot in _meshSlots.Values)slot.Admit();}
    private void ReleaseMeshSlots(){foreach(var slot in _meshSlots.Values)slot.Holder.SetModifierAvailable(false);}
    private void AdvanceMeshSlots(float dt)
    {
        _slotUpdateRequested=false;
        if(_visibility is not null)
        {
            _visibility.Advance(dt,name=>_meshSlots.TryGetValue(name,out var slot)&&AdvanceMeshSlot(slot,dt));
            _slotUpdateRequested=_visibility.UpdateRequested;return;
        }
        foreach(var slot in _meshSlots.Values)
            _slotUpdateRequested|=AdvanceMeshSlot(slot,dt);
    }
    private bool AdvanceMeshSlot(MeshSlot slot,float dt)
    {
        if(!slot.Holder.ModifierAvailable)return false;
        slot.Holder.AdvanceTimed(dt);var animation=slot.Holder.Animation!;
        if(EventPublished is null)animation.Advance(dt,static _=>{});
        else animation.Advance(dt, (Owner: this, Slot: slot, Animation: animation),
            static (source, frame) => source.Owner.PublishAnimationEvents(
                source.Slot.Resource, source.Slot.Definition.Name, source.Animation, frame));
        return slot.Holder.Remaining>0;
    }
    private void PublishMeshSlotPoses()
    {
        if(_visibility is not null)
        {
            PublishVisibilityPoses();return;
        }
        if(_meshSlots.Count==0)return;
        _slotPartInstances.Clear();
        foreach(var part in Definition.Parts)
        {
            var owners=_meshSlots.Values.Where(s=>s.Definition.Parts.Contains(part.Ordinal)).ToArray();
            if(owners.Length==0)continue;
            Matrix4[] poses=owners.Where(s=>s.Visible).Select(s=>s.Pose(part.Parent)).ToArray();
            _slotPartInstances.Add(part.Ordinal,Array.AsReadOnly(poses));
            if(poses.Length>0)_parts[part.Ordinal]=poses[0];
        }
    }
    /// <summary>Per-source-slot local bone/attachment matrices, including the
    /// primary exported occurrence. Null preserves the ordinary single part.</summary>
    public IReadOnlyList<Matrix4>? PartInstancePoses(int ordinal) => Ready
        ? _cargoInstancePoses.GetValueOrDefault(ordinal) ?? _slotPartInstances.GetValueOrDefault(ordinal) : null;
    public sealed class MeshSlotSnapshot
    {
        public string Name {get;set;}="";
        public bool Visible {get;set;}
        public float Speed {get;set;}
        public float Remaining {get;set;}
        public float Slope {get;set;}
        public float FixedFrame {get;set;}
        /// <summary>Desktop logical initial-store phase, independent of GPU
        /// readiness. A save may precede the first actual Scene admission.</summary>
        public bool? InitialStoresApplied {get;set;}
        /// <summary>Logical API stores made while the modifier was unavailable,
        /// independent of upload readiness and applied at actual readmission.</summary>
        public bool? PendingModifierStores {get;set;}
        public ClockSnapshot Clock {get;set;}=new();
    }
    private List<MeshSlotSnapshot> CaptureMeshSlots()=>_meshSlots.Values.Select(s=>
    {
        var h=s.Holder;var a=h.Animation!;
        return new MeshSlotSnapshot{Name=s.Definition.Name,Visible=s.Visible,Speed=h.Speed,Remaining=h.Remaining,Slope=h.Slope,FixedFrame=h.FixedFrame,InitialStoresApplied=s.Initialized,PendingModifierStores=h.PendingModifierStores,
            Clock=new(){ResourceSha256=s.Resource.Sha256,Flags=a.Flags,ResourceFlags=a.ResourceFlags,Phase=a.Phase,End=a.End,Active=a.Active,
                Age=a.Age,Rate=a.Rate,PreviousFrame=a.PreviousFrame,FrameA=a.FrameA,FrameB=a.FrameB,Blend=a.Blend,Period=a.Period}};
    }).ToList();
    private void ValidateMeshSlots(Snapshot saved)
    {
        if(saved.MeshSlots is null)return; // legacy bogie-only optional block
        if(saved.MeshSlotMetadataSha256!=_meshSlotMetadataSha256&&_meshSlotCatalogue922?.AcceptsMetadata922(saved.MeshSlotMetadataSha256)!=true||saved.MeshSlots.Count!=_meshSlots.Count||
            saved.MeshSlots.Any(s=>s is null)||saved.MeshSlots.Select(s=>s.Name).Distinct(StringComparer.Ordinal).Count()!=saved.MeshSlots.Count)
            throw new InvalidDataException("Saved body mesh-table differs from original source.");
        foreach(var row in saved.MeshSlots)
        {
            if(!_meshSlots.TryGetValue(row.Name,out var slot)||row.Clock is not {} a||a.ResourceSha256!=slot.Resource.Sha256||
                a.Active>1||a.ResourceFlags!=0||a.FrameA>=slot.Resource.FrameCount||a.FrameB>=slot.Resource.FrameCount||a.PreviousFrame>=slot.Resource.FrameCount||
                new[]{row.Speed,row.Remaining,row.Slope,row.FixedFrame,a.Phase,a.End,a.Age,a.Rate,a.Blend,a.Period}.Any(v=>!float.IsFinite(v)))
                throw new InvalidDataException("Saved body animation holder is invalid: "+row.Name);
        }
    }
    private void RestoreMeshSlots(Snapshot saved)
    {
        if(saved.MeshSlots is null)return;
        foreach(var row in saved.MeshSlots)
        {
            var s=_meshSlots[row.Name];s.Initialized=row.InitialStoresApplied??true;s.Visible=row.Visible;var h=s.Holder;var a=h.Animation!;var v=row.Clock;
            h.Speed=row.Speed;h.Remaining=row.Remaining;h.Slope=row.Slope;h.FixedFrame=row.FixedFrame;
            h.PendingModifierStores=row.PendingModifierStores??!s.Initialized;
            a.Flags=v.Flags;a.ResourceFlags=v.ResourceFlags;a.Phase=v.Phase;a.End=v.End;a.Active=v.Active;a.Age=v.Age;a.Rate=v.Rate;
            a.PreviousFrame=v.PreviousFrame;a.FrameA=v.FrameA;a.FrameB=v.FrameB;a.Blend=v.Blend;a.Period=v.Period;
        }
        _slotUpdateRequested=_meshSlots.Values.Any(s=>s.Holder.Remaining>0);
    }
}
