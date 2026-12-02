using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed partial class Scene
{
    // Runtime models retain source ordinal identity without modifying the
    // authored SceneAssets/session fingerprint used to reconstruct saves.
    private readonly Dictionary<int,ConsistInfo> _additionalConsistSources=[];
    private IReadOnlyList<ConsistInfo>? _surveyorConsistSources98;
    private ConsistInfo ConsistSource(int index)
    {
        if (_surveyorConsistSources98 is { } preview) return preview[index];
        return index < Assets.Consists.Count
            ? Assets.Consists[index] : _additionalConsistSources.TryGetValue(index, out var source)
                ? source : throw new InvalidDataException("Missing runtime consist source " + index);
    }

    public NativeQuickDriveAdmissionStep PrepareQuickDriveActors(int sourceIndex,string name,
        IReadOnlyList<TrainVehicle> vehicles)
    {
        if(sourceIndex<Assets.Consists.Count||_additionalConsistSources.ContainsKey(sourceIndex)||vehicles.Count==0||
            vehicles.Where((car,i)=>car.SourceConsistIndex!=sourceIndex||car.SourceVehicleIndex!=i).Any())
            throw new InvalidDataException("Duplicate or inconsistent new actor source ordinal.");
        var(source,instance)=BuildQuickDriveActors(name,vehicles);
        int oldCount=Consists.Count,oldParts=ConsistPartCount;
        return new(()=>
        {
            if(Consists.Count!=oldCount)throw new InvalidOperationException("Scene roster changed during prepared admission.");
            while(Consists.Count<=sourceIndex)Consists.Add(EmptyRuntimeConsist());
            Consists[sourceIndex]=instance;_additionalConsistSources.Add(sourceIndex,source);ConsistPartCount+=instance.Parts.Count;
        },()=>
        {
            _additionalConsistSources.Remove(sourceIndex);
            foreach(var key in _nativeActors.Keys.Where(key=>key.Consist==sourceIndex).ToArray())
            { _nativeActors[key].Retire();_nativeActors.Remove(key); }
            if(Consists.Count>oldCount)Consists.RemoveRange(oldCount,Consists.Count-oldCount);
            ConsistPartCount=oldParts;
        });
    }

    private static ConsistInstance EmptyRuntimeConsist()=>new(){Name="retired source slot",Anchor=Vector3.Zero,
        VehicleCount=0,ReversedVehicles=0,Parts=[],VehiclePartStarts=[],VehiclePartCounts=[],Hidden=true};

    private (ConsistInfo Source,ConsistInstance Instance) BuildQuickDriveActors(string name,IReadOnlyList<TrainVehicle> vehicles)
    {
        var source=new ConsistInfo{Name=name,Position=Network.PositionAt(vehicles[0].Pose),
            Vehicles=vehicles.Select(car=>new ConsistVehicleData{Name=car.Name,
                TraincarKuid=car.SourceTraincarKuid ?? (car.Spec.Source == "prepared-local-vehicle" ? car.Spec.Traincar : null),
                Position=Network.PositionAt(car.Pose),Parts=car.SourceParts.ToList(),
                PreparedPhysics98=car.Spec.Source=="prepared-local-vehicle"?car.Spec:null}).ToList()};
        var parts=new List<ConsistDraw>();var starts=new int[vehicles.Count];var counts=new int[vehicles.Count];
        for(int i=0;i<vehicles.Count;i++)
        {
            starts[i]=parts.Count;
            foreach(var part in vehicles[i].SourceParts)
            {
                Mesh mesh=GetConsistMesh(part.MeshId);MeshData data=Assets.Meshes[part.MeshId];
                var local=Matrix4.CreateRotationY(MathHelper.DegreesToRadians(part.YawDeg))*Matrix4.CreateTranslation(part.Offset);
                var model=part.BoneMatrix*local*Matrix4.CreateTranslation(source.Vehicles[i].Position);
                var(lo,hi)=TransformAabb(data.AabbMin,data.AabbMax,model);
                parts.Add(new(){Mesh=mesh,Material=Materials[data.MaterialId],Model=model,
                    Name=part.Name,IsBogey=part.IsBogey,WorldMin=lo,WorldMax=hi,
                    BoneMatrix=part.BoneMatrix,StockMeshId98=part.MeshId,QueueInstanceCargo98=part.QueueInstanceCargo98,
                    LocalModel=local,LocalMin=data.AabbMin,LocalMax=data.AabbMax});
            }
            counts[i]=parts.Count-starts[i];
        }
        var instance=new ConsistInstance{Name=name,Anchor=source.Position,VehicleCount=vehicles.Count,
            ReversedVehicles=vehicles.Count(car=>car.Reversed),Parts=parts,
            VehiclePartStarts=starts,VehiclePartCounts=counts,VehicleNames=vehicles.Select(car=>car.Name).ToArray()};
        return(source,instance);
    }

    /// <summary>Stage the saved runtime roster independently of the authored
    /// catalogue. A cold load and an older in-process save both replace the
    /// runtime slots; no saved model is inferred from the current scene.</summary>
    public NativeQuickDriveAdmissionStep PrepareQuickDriveRestoreActors(TrainSim candidate)
    {
        var rows=candidate.QuickDriveOrigins.Keys.GroupBy(c=>c.SourceConsistIndex)
            .OrderBy(g=>g.Key).Select(g=>
            {
                var cars=g.OrderBy(c=>c.SourceVehicleIndex).ToArray();
                if(g.Key<Assets.Consists.Count||cars.Where((c,i)=>c.SourceVehicleIndex!=i).Any())
                    throw new InvalidDataException("Saved runtime scene source ordinals are inconsistent.");
                return(Index:g.Key,Actors:BuildQuickDriveActors(candidate.Trains.Single(t=>t.ConsistIndex==g.Key).Name,cars));
            }).ToArray();
        var oldInstances=Consists.ToArray();var oldSources=_additionalConsistSources.ToArray();
        var oldActors=_nativeActors.Where(pair=>pair.Key.Consist>=Assets.Consists.Count).ToArray();
        var oldPublications=_nativePublications.Where(pair=>pair.Key.Consist>=Assets.Consists.Count).ToArray();
        int oldParts=ConsistPartCount;
        return new(()=>
        {
            Consists.RemoveRange(Assets.Consists.Count,Consists.Count-Assets.Consists.Count);
            _additionalConsistSources.Clear();
            foreach(var pair in oldActors)_nativeActors.Remove(pair.Key);
            foreach(var pair in oldPublications)_nativePublications.Remove(pair.Key);
            foreach(var row in rows)
            {
                while(Consists.Count<=row.Index)Consists.Add(EmptyRuntimeConsist());
                Consists[row.Index]=row.Actors.Instance;_additionalConsistSources.Add(row.Index,row.Actors.Source);
            }
            ConsistPartCount=Consists.Sum(c=>c.Parts.Count);
        },()=>
        {
            foreach(var key in _nativeActors.Keys.Where(key=>key.Consist>=Assets.Consists.Count).ToArray())
            { _nativeActors[key].Retire();_nativeActors.Remove(key); }
            Consists.Clear();Consists.AddRange(oldInstances);_additionalConsistSources.Clear();
            foreach(var pair in oldSources)_additionalConsistSources.Add(pair.Key,pair.Value);
            foreach(var pair in oldActors)_nativeActors.Add(pair.Key,pair.Value);
            foreach(var key in _nativePublications.Keys.Where(key=>key.Consist>=Assets.Consists.Count).ToArray())
                _nativePublications.Remove(key);
            foreach(var pair in oldPublications)_nativePublications.Add(pair.Key,pair.Value);
            ConsistPartCount=oldParts;
        });
    }

    public NativeQuickDriveAdmissionStep PrepareQuickDriveRetireActors(IReadOnlyList<TrainVehicle> cars)
    {
        var draws=cars.SelectMany(c=>
        {
            if((uint)c.SourceConsistIndex>=(uint)Consists.Count)
                throw new InvalidDataException("Deleted car has no scene source.");
            var group=Consists[c.SourceConsistIndex];
            int start=group.VehiclePartStarts[c.SourceVehicleIndex],count=group.VehiclePartCounts[c.SourceVehicleIndex];
            return group.Parts.Skip(start).Take(count);
        }).Distinct().ToArray();
        var old=draws.Select(d=>d.Hidden).ToArray();
        return new(()=>{foreach(var draw in draws)draw.Hidden=true;},
            ()=>{for(int i=0;i<draws.Length;i++)draws[i].Hidden=old[i];});
    }
}
