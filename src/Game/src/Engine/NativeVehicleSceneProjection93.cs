using OpenTK.Mathematics;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;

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
    internal sealed record UnavailableConsist98(NativeTrainSource93 Source, IReadOnlyList<SurveyorNativeKuid> Missing);
    internal IReadOnlyList<UnavailableConsist98> UnavailableOriginalConsists98 { get; } = [];
    internal IEnumerable<NativeVehicleSource93> SourceVehicles98 => Members.Select(member => member.Source)
        .Concat(UnavailableOriginalConsists98.SelectMany(consist => consist.Source.Vehicles));
    internal void ReportUnavailableOriginalConsists98(string area)
    {
        foreach (var consist in UnavailableOriginalConsists98)
            DebugLog.Add(DebugSeverity.Warning, area, $"Original consist {consist.Source.Key.Id} retained with " +
                $"all {consist.Source.Vehicles.Count} cars. Unavailable traincars: {string.Join(", ", consist.Missing)}.");
    }
    public string SourceSha256 {get;}
    public string SourceFingerprint {get;}
    private readonly Dictionary<(int Consist,int Vehicle),byte> layerByVehicle=new();
    public NativeVehicleSceneProjection93(NativeDomainBundle93 source,IReadOnlyDictionary<string,QuickDriveVehicleTemplate> models,NativeAuthoredRouteBinding binding)
    {
        if(binding.Source.Sha256!=NativeDomainBytes93.Hash(source.CombinedTrack)||binding.Sectors?.TerrainSource93.SourceSha256!=source.Hashes["route/mapfile.gnd"])throw new InvalidDataException("Vehicle projection requires the actual current native route/terrain owners.");
        var route=binding.Route;SourceSha256=source.Vehicles.SourceSha256;SourceFingerprint=source.Fingerprint;var consists=new List<ConsistInfo>();var members=new List<NativeVehicleSceneMember93>();
        var retained = new Dictionary<NativeDomainKey93, UnavailableConsist98>();
        if (source.OriginalMapVehicles98 is { } original)
        {
            var current = source.Vehicles.Trains.ToDictionary(train => train.Key);
            foreach (var train in original.Trains)
            {
                var missing = train.Vehicles.Select(car => car.Resource).Distinct()
                    .Where(resource => !TryModel(resource, out _)).ToArray();
                if (missing.Length == 0) continue;
                if (!current.TryGetValue(train.Key, out var unchanged) || unchanged.RecordSha256 != train.RecordSha256)
                    throw new InvalidDataException("The complete original record of an unavailable consist must be retained: " + train.Key);
                retained.Add(train.Key, new(unchanged, missing));
            }
        }
        UnavailableOriginalConsists98 = retained.Values.ToArray();
        foreach(var train in source.Vehicles.Trains.Where(t=>t.Vehicles.Count>0))
        {
            if (retained.ContainsKey(train.Key)) continue;
            var cars=new List<ConsistVehicleData>();int ci=consists.Count;
            foreach(var car in train.Vehicles)
            {
                string key=NativeDomainBytes93.Kuid(car.Resource);
                if (!TryModel(car.Resource, out var model))
                {
                    if (models.TryGetValue(key, out var candidate) && candidate.PreparedResource98 is { } prepared && prepared != car.Resource)
                        throw new InvalidDataException("Current native vehicle requires its exact prepared model revision: " + car.Resource);
                    throw new InvalidDataException("Current native vehicle has no actual installed model/physics broker: " + car.Resource);
                }
                var resolved=NativeTrackTraversal.Advance(route,car.Coordinate,0);if(!resolved.Completed)throw new InvalidDataException("Current native vehicle cannot resolve its own actual source arc.");
                var position=route.Position(resolved.Coordinate);var tangent=route.Tangent(resolved.Coordinate);float yaw=MathHelper.RadiansToDegrees(MathF.Atan2(-tangent.X,-tangent.Y));
                var seed=new AuthoredVehicleSeed(1,SourceSha256,source.VehicleMemberSha256(car.Member),car.CoordinateOffset,(uint)car.Coordinate.Edge,BitConverter.SingleToUInt32Bits(car.Coordinate.Distance),car.Coordinate.Flipped,(uint)resolved.Coordinate.Edge,BitConverter.SingleToUInt32Bits(resolved.Coordinate.Distance),resolved.Coordinate.Flipped,car.Legacy);seed.Validate();
                var parts=model.Parts.Select(p=>new ConsistPartData{MeshId=p.MeshId,Name=p.Name,IsBogey=p.IsBogey,QueueInstanceCargo98=p.QueueInstanceCargo98,
                    Offset=p.Offset,YawDeg=p.YawDeg,BoneBinding=p.BoneBinding,BoneMatrix=p.BoneMatrix,OriginalContact0=p.OriginalContact0,OriginalContact1=p.OriginalContact1,OriginalCouplerFront=p.OriginalCouplerFront,OriginalCouplerRear=p.OriginalCouplerRear}).ToList();
                var number = car.ReadRunningNumberField98();
                int vi=cars.Count;cars.Add(new(){Name=car.Name,TraincarKuid=key,PreparedPhysics98=model.Spec.Source=="prepared-local-vehicle"?model.Spec:null,Position=position,WorldYawDeg=yaw,Parts=parts,AuthoredSeed=seed,
                    AuthoredRunningNumber98 = number.Length == 0 ? null : NativeVehicleNumberField98.Logical(number)});members.Add(new(ci,vi,car,seed,model));layerByVehicle.Add((ci,vi),car.Layer);
            }
            consists.Add(new(){Name=train.Key.ToString(),Position=cars[0].Position,WorldYawDeg=cars[0].WorldYawDeg,Vehicles=cars});
        }
        Consists=consists.AsReadOnly();Members=members.AsReadOnly();

        bool TryModel(SurveyorNativeKuid resource,
            [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out QuickDriveVehicleTemplate? model)
        {
            string key = NativeDomainBytes93.Kuid(resource);
            return models.TryGetValue(key, out model) && model.Kuid == key && model.Spec.Source != "fallback" &&
                model.Spec.Traincar == key && model.Spec.Engine is not null &&
                (model.PreparedResource98 is not { } prepared || prepared == resource);
        }
    }
    public bool Visible(NativeLayerPopulation93 layers,int consist,int vehicle)
    {return !layerByVehicle.TryGetValue((consist,vehicle),out byte slot)||!layers.Hidden(slot);}
}
