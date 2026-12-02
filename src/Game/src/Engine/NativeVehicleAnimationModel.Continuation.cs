using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed partial class NativeVehicleAnimationModel
{
    public sealed class ClockSnapshot
    {
        public int Ordinal {get;set;}
        public string ResourceSha256 {get;set;}="";
        public uint Flags {get;set;}
        public byte ResourceFlags {get;set;}
        public float Phase {get;set;}
        public float End {get;set;}
        public byte Active {get;set;}
        public float Age {get;set;}
        public float Rate {get;set;}
        public uint PreviousFrame {get;set;}
        public uint FrameA {get;set;}
        public uint FrameB {get;set;}
        public float Blend {get;set;}
        public float Period {get;set;}
    }
    public sealed class Snapshot
    {
        public int Version {get;set;}=1;
        public string TraincarKuid {get;set;}="";
        public double? LastClock {get;set;}
        public long Updates {get;set;}
        public List<ClockSnapshot> Bogies {get;set;}=[];
        public string? MeshSlotMetadataSha256 {get;set;}
        public List<MeshSlotSnapshot>? MeshSlots {get;set;}
        public List<CargoQueueSnapshot>? CargoQueues {get;set;}
        /// <summary>Optional logical source fade/request state. GPU model,
        /// modifier handles and residency never enter the save schema.</summary>
        public NativeVehicleMeshVisibility.Snapshot? Visibility {get;set;}
        // Model-ready flags and Scene/GPU handles are deliberately not state.
    }
    public Snapshot Capture()=>new(){TraincarKuid=Definition.Kuid,LastClock=_lastClock,Updates=Updates,
        MeshSlotMetadataSha256=_meshSlotMetadataSha256,MeshSlots=CaptureMeshSlots(),
        CargoQueues=CaptureCargoQueues(),Visibility=_visibility?.Capture(_visibilityMetadataSha256),
        Bogies=_bogies.Where(p=>p.Value.Animation is not null).Select(p=>
        {
            var a=p.Value.Animation!;
            return new ClockSnapshot{Ordinal=p.Key,ResourceSha256=p.Value.Resource!.Sha256,Flags=a.Flags,ResourceFlags=a.ResourceFlags,
                Phase=a.Phase,End=a.End,Active=a.Active,Age=a.Age,Rate=a.Rate,PreviousFrame=a.PreviousFrame,
                FrameA=a.FrameA,FrameB=a.FrameB,Blend=a.Blend,Period=a.Period};
        }).ToList()};
    public void Validate(Snapshot saved)
    {
        if(saved is null||saved.Version!=1||saved.TraincarKuid!=Definition.Kuid||saved.Updates<0||
            saved.LastClock is {} clock&&!double.IsFinite(clock)||saved.Bogies is null||
            !HasSavedBogieCoverage98(saved.Bogies)||saved.Bogies.Select(b=>b.Ordinal).Distinct().Count()!=saved.Bogies.Count)
            throw new InvalidDataException("Invalid saved vehicle animation owner.");
        foreach(var b in saved.Bogies)
        {
            if(!_bogies.TryGetValue(b.Ordinal,out var owner)||owner.Animation is not {} animation||owner.Resource?.Sha256!=b.ResourceSha256||
                b.Active>1||b.ResourceFlags!=0||b.FrameA>=animation.FrameCount||b.FrameB>=animation.FrameCount||b.PreviousFrame>=animation.FrameCount||
                new[]{b.Phase,b.End,b.Age,b.Rate,b.Blend,b.Period}.Any(v=>!float.IsFinite(v)))
                throw new InvalidDataException("Saved physical-bogie clock differs from its original resource.");
        }
        ValidateMeshSlots(saved);
        ValidateCargoQueues(saved);
        if(saved.Visibility is {} visibility)
        {
            if(_visibility is null)throw new InvalidDataException("Saved visibility requires its original source table.");
            _visibility.Validate(visibility,VisibilityFingerprint922(visibility));
        }
    }
    private bool HasSavedBogieCoverage98(IReadOnlyList<ClockSnapshot> saved)
    {
        var owners = _bogies.Values.Where(bogie => bogie.Animation is not null);
        return saved.Count == owners.Count() ||
            (saved.Count == 0 && owners.All(bogie => bogie.Definition.AdmitsLegacyClockAbsence));
    }

    public void Restore(Snapshot saved)
    {
        Validate(saved);
        foreach(var b in saved.Bogies)
        {
            var a=_bogies[b.Ordinal].Animation!;
            a.Flags=b.Flags;a.ResourceFlags=b.ResourceFlags;a.Phase=b.Phase;a.End=b.End;a.Active=b.Active;
            a.Age=b.Age;a.Rate=b.Rate;a.PreviousFrame=b.PreviousFrame;a.FrameA=b.FrameA;a.FrameB=b.FrameB;a.Blend=b.Blend;a.Period=b.Period;
        }
        RestoreMeshSlots(saved);
        RestoreCargoQueues(saved);
        if(saved.Visibility is {} visibility)_visibility!.Restore(visibility,VisibilityFingerprint922(visibility));
        _lastClock=saved.LastClock;Updates=saved.Updates;PublishPose();
    }
}

public sealed partial class TrainSim
{
    private void RestoreNativeVehicleAnimations(IReadOnlyList<SnapshotNativeVehicle> vehicles)
    {
        foreach(var row in vehicles)
        {
            if(row.Animation is null)continue; // older native/v1 saves
            var car=_vehicleAnimations.Keys.SingleOrDefault(c=>c.SourceKey==row.Id)
                ??throw new InvalidDataException("Saved animation has no original model: "+row.Id);
            _vehicleAnimations[car].Restore(row.Animation);
        }
    }
}

public static partial class NativeContinuation
{
    private static void ValidateVehicleAnimations(SnapshotNativeContinuation snapshot,TrainSim world,SceneAssets assets)
    {
        var saved=snapshot.Vehicles.Where(v=>v.Animation is not null).ToArray();if(saved.Length==0)return;
        var catalogue=VehicleAnimationCatalogue.LoadForScene98(assets)
            ??throw new InvalidDataException("Saved animation requires its original source resource catalogue.");
        var visibility=NativeVehicleVisibilityCatalogue.LoadOptional(assets.AssetsDir,catalogue);
        var cars=world.Trains.SelectMany(t=>t.Vehicles).ToDictionary(c=>c.SourceKey,StringComparer.Ordinal);
        foreach(var row in saved)
        {
            if(!cars.TryGetValue(row.Id,out var car)||catalogue.Find(car.Spec.Traincar) is not {} definition)
                throw new InvalidDataException("Saved animation car/source model is absent: "+row.Id);
            // Validation must not mutate a live world's source parts. The
            // temporary CPU occurrences receive the same strict source SKEL
            // producer that actual world admission uses before restoration.
            var parts=car.SourceParts.Select(p=>new ConsistPartData{MeshId=p.MeshId,Name=p.Name,
                IsBogey=p.IsBogey,QueueInstanceCargo98=p.QueueInstanceCargo98,
                BoneBinding=p.BoneBinding,BoneMatrix=p.BoneMatrix}).ToArray();
            catalogue.BindOriginalParts(definition,parts);
            new NativeVehicleAnimationModel(catalogue,definition,visibility).Validate(row.Animation!);
        }
    }
}
