using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed record NativeVehicleSceneMember93(int Consist,int Vehicle,NativeVehicleSource93 Source,AuthoredVehicleSeed Seed,QuickDriveVehicleTemplate Model)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public uint? HighlandActor98 { get; init; }
}

/// <summary>Current native profiles become actual source vehicle descriptors,
/// using installed QuickDrive model/physics/contact brokers. This is NOT a
/// synthetic saved-consist or a request to spawn a replacement gameplay world.</summary>
public sealed partial class NativeVehicleSceneProjection93
{
    public IReadOnlyList<ConsistInfo> Consists {get;}
    public IReadOnlyList<NativeVehicleSceneMember93> Members {get;}
    public string SourceSha256 {get;}
    public string SourceFingerprint {get;}
    private readonly Dictionary<(int Consist,int Vehicle),byte> layerByVehicle=new();
    public NativeVehicleSceneProjection93(NativeDomainBundle93 source,IReadOnlyDictionary<string,QuickDriveVehicleTemplate> models,NativeAuthoredRouteBinding binding)
    {
        if(binding.Source.Sha256!=NativeDomainBytes93.Hash(source.CombinedTrack)||binding.Sectors?.TerrainSource93.SourceSha256!=source.Hashes["route/mapfile.gnd"])throw new InvalidDataException("Vehicle projection requires the actual current native route/terrain owners.");
        var route=binding.Route;SourceSha256=source.Vehicles.SourceSha256;SourceFingerprint=source.Fingerprint;var consists=new List<ConsistInfo>();var members=new List<NativeVehicleSceneMember93>();
        foreach(var train in source.Vehicles.Trains.Where(t=>t.Vehicles.Count>0))
        {
            var cars=new List<ConsistVehicleData>();int ci=consists.Count;
            foreach(var car in train.Vehicles)
            {
                string key=NativeDomainBytes93.Kuid(car.Resource);
                if(!models.TryGetValue(key,out var model)||model.Kuid!=key||model.Spec.Source=="fallback"||model.Spec.Traincar!=key||model.Spec.Engine is null)throw new InvalidDataException("Current native vehicle has no actual installed model/physics broker: "+car.Resource);
                if (model.PreparedResource98 is { } prepared && prepared != car.Resource)
                    throw new InvalidDataException("Current native vehicle requires its exact prepared model revision: " + car.Resource);
                var resolved=NativeTrackTraversal.Advance(route,car.Coordinate,0);if(!resolved.Completed)throw new InvalidDataException("Current native vehicle cannot resolve its own actual source arc.");
                var position=route.Position(resolved.Coordinate);var tangent=route.Tangent(resolved.Coordinate);float yaw=MathHelper.RadiansToDegrees(MathF.Atan2(-tangent.X,-tangent.Y));
                var seed=new AuthoredVehicleSeed(1,SourceSha256,source.Hashes[car.Member],car.CoordinateOffset,(uint)car.Coordinate.Edge,BitConverter.SingleToUInt32Bits(car.Coordinate.Distance),car.Coordinate.Flipped,(uint)resolved.Coordinate.Edge,BitConverter.SingleToUInt32Bits(resolved.Coordinate.Distance),resolved.Coordinate.Flipped,car.Legacy);seed.Validate();
                var parts=model.Parts.Select(p=>new ConsistPartData{MeshId=p.MeshId,Name=p.Name,IsBogey=p.IsBogey,Offset=p.Offset,YawDeg=p.YawDeg,BoneBinding=p.BoneBinding,BoneMatrix=p.BoneMatrix,OriginalContact0=p.OriginalContact0,OriginalContact1=p.OriginalContact1,OriginalCouplerFront=p.OriginalCouplerFront,OriginalCouplerRear=p.OriginalCouplerRear}).ToList();
                int vi=cars.Count;cars.Add(new(){Name=car.Name,TraincarKuid=key,PreparedPhysics98=model.Spec.Source=="prepared-local-vehicle"?model.Spec:null,Position=position,WorldYawDeg=yaw,Parts=parts,AuthoredSeed=seed});members.Add(new(ci,vi,car,seed,model));layerByVehicle.Add((ci,vi),car.Layer);
            }
            consists.Add(new(){Name=train.Key.ToString(),Position=cars[0].Position,WorldYawDeg=cars[0].WorldYawDeg,Vehicles=cars});
        }
        Consists=consists.AsReadOnly();Members=members.AsReadOnly();
    }
    public bool Visible(NativeLayerPopulation93 layers,int consist,int vehicle)
    {return !layerByVehicle.TryGetValue((consist,vehicle),out byte slot)||!layers.Hidden(slot);}
}
