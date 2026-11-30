using System.Collections.ObjectModel;
using System.Security.Cryptography;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Package-owned models for original saved-consist assets. Each part
/// names an actual shared catalog mesh and retains the original attachment
/// offsets; route instances are not copied and research paths are not used.</summary>
public static class QuickDriveVehicleTemplates
{
    public static IReadOnlyDictionary<string,QuickDriveVehicleTemplate> Load(SceneAssets assets,string path)
    {
        var original = LoadCore(assets.Meshes, assets.AssetsDir, assets.MapId, assets.ExportedConsists, path);
        if (assets.PreparedVehicles98.Count == 0) return original;
        var combined = new Dictionary<string, QuickDriveVehicleTemplate>(original, StringComparer.Ordinal);
        foreach (var vehicle in assets.PreparedVehicles98)
            combined.Add(vehicle.Template.Kuid, vehicle.Template);
        return new ReadOnlyDictionary<string, QuickDriveVehicleTemplate>(combined);
    }

    /// <summary>Railyard validates the same source model/attachment identities.
    /// It has no route placements or running physics to initialise.</summary>
    public static IReadOnlyDictionary<string,QuickDriveVehicleTemplate> LoadPreview(VisualCatalog catalog,string path)
        => LoadCore(catalog.Meshes,catalog.AssetsDir,null,null,path);

    internal static IReadOnlyDictionary<string,QuickDriveVehicleTemplate> LoadPrepared98(SceneAssets assets,JsonElement catalogue)
        => ReadCore98(assets.Meshes,assets.AssetsDir,assets.MapId,assets.ExportedConsists,catalogue);

    private static IReadOnlyDictionary<string,QuickDriveVehicleTemplate> LoadCore(
        IReadOnlyList<MeshData> meshes,string assetsDir,string? mapId,IReadOnlyList<ConsistInfo>? consists,string path)
    {
        using var document=JsonDocument.Parse(File.ReadAllBytes(path));
        return ReadCore98(meshes,assetsDir,mapId,consists,document.RootElement);
    }

    private static IReadOnlyDictionary<string,QuickDriveVehicleTemplate> ReadCore98(
        IReadOnlyList<MeshData> meshes,string assetsDir,string? mapId,IReadOnlyList<ConsistInfo>? consists,JsonElement root)
    {
        if(root.GetProperty("schema").GetString()!="quickdrive-loaded-vehicle-templates/1")
            throw new InvalidDataException("Unsupported QuickDrive vehicle template catalog.");
        if(!root.TryGetProperty("offsetSpace",out var offsetSpace)||
            offsetSpace.GetString()!="gl-x-upY-forwardZ")
            throw new InvalidDataException("QuickDrive template attachment coordinates must declare the loaded GL space.");
        string meshPath = Path.Combine(assetsDir,"catalog","meshes.bin");
        string? actual = AssetLoader.LoadedMeshDigest98(meshes,meshPath);
        if (actual is null)
        {
            using var stream = File.OpenRead(meshPath);
            actual = Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
        }
        if (actual != root.GetProperty("catalogMeshSha256").GetString())
            throw new InvalidDataException("QuickDrive vehicle templates do not match the loaded mesh catalog.");
        var result=new Dictionary<string,QuickDriveVehicleTemplate>(StringComparer.Ordinal);
        var bones=VehicleBoneCatalogue.LoadOptional(assetsDir);
        var stockBogieRigs = StockBogieAnimation98.Read(Path.Combine(assetsDir, "catalog"));
        Vector3 Vector(JsonElement value)
        {
            var xyz=value.EnumerateArray().Select(v=>v.GetSingle()).ToArray();
            if(xyz.Length!=3||xyz.Any(v=>!float.IsFinite(v)))
                throw new InvalidDataException("Invalid original vehicle attachment vector.");
            return new(xyz[0],xyz[1],xyz[2]);
        }
        foreach(var row in root.GetProperty("templates").EnumerateArray())
        {
            string key=row.GetProperty("kuid").GetString()??"";
            string name=row.GetProperty("name").GetString()??"";
            var spec=TrainPhysicsCatalog.Resolve(row.GetProperty("physicsName").GetString()??"");
            if(key.Length is 0 or >256||name.Length is 0 or >512||spec.Source=="fallback"||spec.Engine is null||spec.Traincar!=key)
                throw new InvalidDataException("QuickDrive vehicle lacks its original identity, name or physics: "+key);
            var parts=new List<ConsistPartData>();
            stockBogieRigs.TryGetValue(key, out var sourceRig);
            foreach(var part in row.GetProperty("parts").EnumerateArray())
            {
                string mesh=part.GetProperty("mesh").GetString()??"";
                int meshId=part.GetProperty("meshId").GetInt32();
                if(meshId<0||meshId>=meshes.Count||meshes[meshId].Name!=mesh)
                    throw new InvalidDataException("QuickDrive original vehicle mesh identity is absent or changed: "+mesh);
                float yaw=part.GetProperty("yaw").GetSingle();
                if(!float.IsFinite(yaw))throw new InvalidDataException("Invalid original vehicle part facing.");
                string partName = part.GetProperty("name").GetString() ?? "";
                bool isBogie = part.GetProperty("bogey").GetBoolean();
                Vector3 offset = Vector(part.GetProperty("offset"));
                var value = new ConsistPartData
                {
                    MeshId = meshId, Name = partName, IsBogey = isBogie, Offset = offset,
                    YawDeg = StockBogieAnimation98.PlacementYaw(yaw, isBogie, partName, meshId, offset, sourceRig),
                };
                if(part.TryGetProperty("front",out var front))
                {
                    string sha=part.GetProperty("sourceMeshSha256").GetString()??"";
                    if(sha.Length!=64||sha.Any(c=>!Uri.IsHexDigit(c)))
                        throw new InvalidDataException("Original vehicle contacts lack their mesh identity.");
                    value.OriginalCouplerFront=front.GetSingle();
                    value.OriginalCouplerRear=part.GetProperty("rear").GetSingle();
                    value.OriginalContact0=Vector(part.GetProperty("contact0"));
                    value.OriginalContact1=Vector(part.GetProperty("contact1"));
                }
                parts.Add(value);
            }
            if(parts.Count==0)throw new InvalidDataException("QuickDrive vehicle has no original model parts.");
            if(mapId is not null&&row.TryGetProperty("map",out var sourceMap)&&sourceMap.GetString()==mapId)
            {
                // Route-derived templates must retain the exact already-loaded
                // attachment frame. The v2 export may be GL or Trainz space;
                // AssetLoader is its single conversion owner. Converting these
                // offsets again used longitudinal distance as wheel height.
                int ci=row.GetProperty("consist").GetInt32(),vi=row.GetProperty("vehicle").GetInt32();
                if(consists is null||ci<0||ci>=consists.Count||vi<0||vi>=consists[ci].Vehicles.Count)
                    throw new InvalidDataException("QuickDrive template route source is absent: "+key);
                var source=consists[ci].Vehicles[vi].Parts;
                if(source.Count!=parts.Count||source.Where((p,i)=>p.MeshId!=parts[i].MeshId||
                    p.Name!=parts[i].Name||p.IsBogey!=parts[i].IsBogey||
                    p.Offset!=parts[i].Offset||p.YawDeg!=parts[i].YawDeg).Any())
                    throw new InvalidDataException("QuickDrive template contradicts loaded route attachment coordinates: "+key);
            }
            bones?.Bind(key,parts);
            // Use the same unique-body attachment law as authored vehicles.
            var spanOwner=new TrainVehicle{Name=name,SourceParts=parts,Spec=spec,Length=0,Reversed=false};
            var spans=NativeProductionVehicleInputs.Spans(spanOwner);
            if(!result.TryAdd(key,new(key,name,spec,parts.AsReadOnly(),spans)))
                throw new InvalidDataException("Duplicate QuickDrive vehicle KUID: "+key);
        }
        return new ReadOnlyDictionary<string,QuickDriveVehicleTemplate>(result);
    }
}
