using System.Text.Json;

namespace TrainzLab.Engine;

public sealed record SourceAuthoredVehicleFilterInput83(string Key,string Name,string LocalisedName,string TypeName,
    string? DriverAssetName,string? DriverVehicleKey);

/// <summary>Direct source TrainHelperInfo/VehicleHelperInfo predicates. The
/// source usercontroltrains flag belongs to property editing, not DoesMatch.
/// An explicitly empty list is an initialized empty source array; null input
/// remains a missing receiver and is never widened to all trains.</summary>
public sealed record SourceAuthoredTrainFilter83(bool Filter,IReadOnlyList<string> Vehicles,
    IReadOnlyList<string> VehicleTypes,IReadOnlyList<string> Drivers)
{
    public bool MatchesVehicle(SourceAuthoredVehicleFilterInput83? vehicle)=>vehicle is not null&&(!Filter||
        (Vehicles.Count==0||Vehicles.Contains(vehicle.LocalisedName,StringComparer.Ordinal))&&
        (VehicleTypes.Count==0||VehicleTypes.Contains(vehicle.TypeName,StringComparer.Ordinal))&&
        (Drivers.Count==0||vehicle.DriverVehicleKey==vehicle.Key&&vehicle.DriverAssetName is{}driver&&Drivers.Contains(driver,StringComparer.Ordinal)));
    public bool MatchesTrain(IReadOnlyList<SourceAuthoredVehicleFilterInput83>? vehicles)=>GeneratedTrainPredicates83.MatchTrain(this,vehicles);

    public static SourceAuthoredTrainFilter83 Parse(JsonElement properties,string prefix="trains")
    {
        bool filter=CompiledSessionProperties83.Flag(properties,prefix+"filtertrains");
        string[] List(string type)
        {
            string key=prefix+type+"/";
            var owner=CompiledSessionProperties83.Find(properties,key);
            if(owner is null)return [];
            if(owner.Value.ValueKind!=JsonValueKind.Object)throw new InvalidDataException("Null or malformed original filter owner: "+key);
            var array=CompiledSessionProperties83.Find(owner.Value,prefix+type+"/itemslist");
            if(array is null)throw new InvalidDataException("Missing initialized original filter array: "+key);
            if(array.Value.ValueKind!=JsonValueKind.Object)throw new InvalidDataException("Null or malformed original filter array: "+key);
            return array.Value.EnumerateObject().OrderBy(x=>int.TryParse(x.Name,out int index)?index:int.MaxValue)
                .Select(x=>CompiledSessionProperties83.Scalar(x.Value)).ToArray();
        }
        return new(filter,List("specvehicle"),List("vehicletype"),List("driver"));
    }
}

public sealed partial class GslHost
{
    private Dictionary<string,string>? directVehicleAssetNames83;
    private string DirectVehicleAssetName83(TrainVehicle car)
    {
        if(directVehicleAssetNames83 is null)
        {
            // Asset.GetLocalisedName is the original asset username, never the
            // per-instance name stored in a placed/renamed vehicle's physics spec.
            string path=Path.GetFullPath(Path.Combine(compiledSignalMapDir83,"..","..","catalog","railyard_vehicle_metadata.json"));
            byte[] bytes=File.ReadAllBytes(path);
            if(!Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)).Equals(
                "bcb5fd145d7605413eedcab34884b19d79d66ff34f6deb31c621128784496186",StringComparison.OrdinalIgnoreCase)&&
                !IsReviewedBuiltinVehicleNames83(bytes))
                throw new InvalidDataException("Original vehicle asset-name catalogue changed.");
            using var document=JsonDocument.Parse(bytes);
            if(document.RootElement.GetProperty("schema").GetString()!="trainzlab-original-railyard-vehicle-metadata/1")
                throw new InvalidDataException("Unknown original vehicle asset-name catalogue.");
            directVehicleAssetNames83=document.RootElement.GetProperty("vehicles").EnumerateArray().ToDictionary(
                r=>r.GetProperty("kuid").GetString()!,r=>
                {
                    var metadata=r.GetProperty("metadata");
                    return(metadata.TryGetProperty("name",out var name)?name:metadata.GetProperty("username")).GetString()!;
                },StringComparer.Ordinal);
        }
        return directVehicleAssetNames83.TryGetValue(car.Spec.Traincar,out string? name)?name:
            throw new InvalidDataException("Vehicle has no original asset-localised name: "+car.Spec.Traincar);
    }
    private bool IsReviewedBuiltinVehicleNames83(byte[] bytes)
    {
        if(!Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)).Equals(
            "92d49e018c77d64986dba0fe90b0d88ba9b767c5d90eb8cbd1e307c09288bd94",StringComparison.OrdinalIgnoreCase))return false;
        string map=Path.GetFileName(Path.TrimEndingDirectorySeparator(compiledSignalMapDir83));
        if(map!="british-midlands"||NativeRouteContent111.SignalSource(map,compiledSignalMapDir83).File!=
            "default-signal-admission83-british-builtin.json")return false;
        string root=Path.GetFullPath(Path.Combine(compiledSignalMapDir83,"..",".."));
        (string File,string Sha)[] corpus=[
            ("catalog/quickdrive_vehicle_templates.json","ba1f3f7d0315e4be9bdc36927d5564e78a5ea4f69f1938007e7bd7dd5dae83d7"),
            ("physics/physics_catalog.json","d4ced4bbf7679774ed9de86800ee7bd42b4b90b9c19ad28dad58ec94ee72b591")];
        foreach(var pin in corpus)
        {
            using var stream=File.OpenRead(Path.Combine(root,pin.File));
            if(!Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(stream)).Equals(pin.Sha,StringComparison.OrdinalIgnoreCase))return false;
        }
        return true;
    }
    private readonly Dictionary<string,string> directDriverAssetNames83=new(StringComparer.Ordinal);
    private void EnsureDirectDriverAssetNames83()
    {
        if(directDriverAssetNames83.Count==0&&_driverLifecycleCatalog is{}path)
        {
            using var catalog=JsonDocument.Parse(File.ReadAllBytes(path));
            foreach(var row in catalog.RootElement.GetProperty("drivers").EnumerateArray())
                directDriverAssetNames83[row.GetProperty("kuid").GetString()!]=row.GetProperty("name").GetString()!;
            foreach (var row in TrainzLab.Assets.ClassicSourceGroundTextures98.DriverCharacter.ReadLocal(ClassicHtmlStateDirectory98))
                directDriverAssetNames83.TryAdd(row.RuntimeKey, row.Name);
        }
    }
    public IReadOnlyList<TrainVehicle> SelectCompiledSessionVehicles83(CompiledSessionEffectRequest83 request)
    {
        var world=NativeServiceWorld??throw new InvalidOperationException("No actual source vehicle selector world.");
        var properties=CompiledSessionProperties83.Find(request.Properties,"trains")??request.Properties;
        var filter=SourceAuthoredTrainFilter83.Parse(properties);EnsureDirectDriverAssetNames83();
        var result=new List<TrainVehicle>();
        foreach(var train in world.Trains.Where(t=>!t.Consumed))
            foreach(var car in train.Vehicles)
            {
                var driver=SourceActiveDriverSelection90.Select(world,train);
                string? assetName=driver is null?null:directDriverAssetNames83.GetValueOrDefault(driver.Kuid);
                if(filter.MatchesVehicle(new(car.SourceKey,car.Name,car.Name,DirectVehicleAssetName83(car),assetName,driver?.VehicleKey)))result.Add(car);
            }
        foreach(var clone in world.ActiveCloneManagers.Where(world.IsSplitCloneActive))
            foreach(var car in clone.Members)
            {
                var driver=SourceActiveDriverSelection90.Select(world,clone);
                string? assetName=driver is null?null:directDriverAssetNames83.GetValueOrDefault(driver.Kuid);
                if(filter.MatchesVehicle(new(car.SourceKey,car.Name,car.Name,DirectVehicleAssetName83(car),assetName,driver?.VehicleKey)))result.Add(car);
            }
        return result.Distinct().ToArray();
    }
}
