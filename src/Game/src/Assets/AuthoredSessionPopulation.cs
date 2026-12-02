using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Engine;

namespace TrainzLab.Assets;

public sealed record AuthoredSessionSelection(string Id,string Kuid,string SourceSha256,
    string PlacementPath,string PlacementSha256,string InputsPath,string InputsSha256,uint IdentityCeiling,bool UsesRouteExport=false);

/// <summary>An actual placed profile.obs record. Its original coordinate and
/// record identity remain separate from the application edge and native id.</summary>
public sealed record AuthoredProfileObject(int RecordId,string RouteObjectId,string Name,
    string Kuid,string ClassName,string Kind,NativeTrackCoordinate Coordinate,
    Vector3 SerializedPosition,float Rotation,string InstanceJson,float? SpeedMps,float[] LegacyRanges);

public sealed partial class SceneAssets
{
    private IReadOnlyList<ConsistInfo>? _exportedConsists;
    /// <summary>The immutable route export that supplied legacy template ordinals.
    /// Selected scenario ordinals must never be used to validate that other source.</summary>
    public IReadOnlyList<ConsistInfo> ExportedConsists=>_exportedConsists??Consists;
    public AuthoredSessionSelection? AuthoredSession {get;private set;}
    public IReadOnlyList<AuthoredProfileObject> AuthoredObjects {get;private set;}=[];
    public string SourceSessionPath=>AuthoredSession?.PlacementPath??Path.Combine(AssetsDir,"maps",MapId,"source_session.json");

    internal SceneAssets WithAuthoredPopulation(AuthoredSessionSelection selection,
        List<ConsistInfo> consists,NativeVehicleInitialInputSidecar sidecar,
        IReadOnlyList<AuthoredProfileObject> objects)
    {
        var result=(SceneAssets)MemberwiseClone();
        result._exportedConsists=ExportedConsists;
        result.AuthoredSession=selection;result.AuthoredObjects=objects;
        result._consists=consists;result._nativeVehicleInitialInputs=sidecar;
        result._counts=_counts with {Consists=consists.Count,ConsistVehicles=consists.Sum(c=>c.Vehicles.Count),
            ConsistParts=consists.Sum(c=>c.Vehicles.Sum(v=>v.Parts.Count))};
        NativeProductionVehicleInputs.BindSidecarContacts(result,sidecar);
        return result;
    }
}

/// <summary>Load the selected original roster before any scene/VM/native world is
/// created. Shared route geometry/catalogue remain the same immutable objects.</summary>
public static class AuthoredSessionPopulation
{
    private static string Inside(string directory,string relative)
    {
        string root=Path.GetFullPath(directory)+Path.DirectorySeparatorChar;
        string path=Path.GetFullPath(Path.Combine(directory,relative));
        if(!path.StartsWith(root,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Authored session path escapes assets.");
        return path;
    }
    private static byte[] Verified(string path,string sha)
    {
        byte[] bytes=File.ReadAllBytes(path);
        if(NativeVehicleInitialInputSidecar.Hash(bytes)!=sha)throw new InvalidDataException("Authored session content hash mismatch: "+path);
        return bytes;
    }
    public static SceneAssets Apply(SceneAssets assets,string sessionId)
    {
        if (HighlandProfile4Session98.Matches(assets.MapId, sessionId))
            return HighlandProfile4Session98.Apply(assets);
        bool fresh = NativeRouteContent111.IsFreshSession98(assets.MapId, sessionId);
        var declared = fresh ? null : RouteCatalogues98.AuthoredProfiles98(assets.AssetsDir, assets.MapId);
        string index = declared?.Placements ?? (fresh || assets.MapId == NativeRouteContent111.Rosworth && sessionId == "970000-3"
            ? Path.Combine(assets.AssetsDir, NativeRouteContent111.EditorPlacementIndex97f11(assets.MapId, sessionId))
            : Path.Combine(assets.AssetsDir, "catalog", "authored_session_placements.json"));
        using var manifest=JsonDocument.Parse(File.ReadAllBytes(index));
        if(manifest.RootElement.GetProperty("schema").GetString()!="original-authored-session-placements/1")throw new InvalidDataException("Unknown authored population manifest.");
        var rows=manifest.RootElement.GetProperty("profiles").EnumerateArray().Where(r=>r.GetProperty("mapId").GetString()==assets.MapId&&
            (r.GetProperty("id").GetString()==sessionId||r.GetProperty("kuid").GetString()==sessionId)).ToArray();
        if(rows.Length!=1)throw new InvalidDataException("Selected original population is missing or ambiguous: "+sessionId);
        var row=rows[0];string Text(string key)=>row.GetProperty(key).GetString()??throw new InvalidDataException("Missing selected session "+key);
        if (declared is not null)
        {
            RouteCatalogues98.RequireAuthoredProfileMember98(assets.MapId, Text("placementPath"));
            RouteCatalogues98.RequireAuthoredProfileMember98(assets.MapId, Text("inputsPath"));
        }
        string placementPath=Inside(assets.AssetsDir,Text("placementPath")),inputsPath=Inside(assets.AssetsDir,Text("inputsPath"));
        byte[] placement=Verified(placementPath,Text("placementSha256"));byte[] inputBytes=Verified(inputsPath,Text("inputsSha256"));
        var selection=new AuthoredSessionSelection(Text("id"),Text("kuid"),Text("sourceSha256"),placementPath,Text("placementSha256"),inputsPath,Text("inputsSha256"),row.GetProperty("identityCeiling").GetUInt32());
        using var source=JsonDocument.Parse(placement);
        if(source.RootElement.GetProperty("schema").GetString()!="native-session/1"||source.RootElement.GetProperty("sourceSha256").GetString()!=selection.SourceSha256)
            throw new InvalidDataException("Selected population differs from its source profile.");
        ClassicAuthoredMapRoster98.Verify(assets,source.RootElement,inputBytes,selection.IdentityCeiling);
        var objects=ReadObjects(assets,source.RootElement,selection.Kuid);
        if (fresh && (objects.Count != 0 || source.RootElement.GetProperty("trains").GetArrayLength() != 0))
            throw new InvalidDataException("A fresh session source cannot inherit profile objects or trains.");
        if(!fresh && assets.NativeVehicleInitialInputs is {} original&&original.ProfileSha256==selection.SourceSha256)
        {
            // Preserve original route export identities and old local-save hashes.
            // A matching primary profile never replaces its previously accepted rows.
            selection=selection with {PlacementPath=assets.SourceSessionPath,PlacementSha256=original.SessionSha256,
                InputsPath=Path.Combine(assets.AssetsDir,"maps",assets.MapId,"native_vehicle_inputs.json"),InputsSha256=original.Sha256,UsesRouteExport=true};
            return assets.WithAuthoredPopulation(selection,assets.Consists,original,objects);
        }
        var templates=QuickDriveVehicleTemplates.Load(assets,Path.Combine(assets.AssetsDir,"catalog","quickdrive_vehicle_templates.json"));
        var consists=new List<ConsistInfo>();
        Vector3 Vector(JsonElement e)=>new(e[0].GetSingle(),e[1].GetSingle(),e[2].GetSingle());
        foreach(var train in source.RootElement.GetProperty("trains").EnumerateArray())
        {
            var cars=new List<ConsistVehicleData>();
            foreach(var car in train.GetProperty("vehicles").EnumerateArray())
            {
                var traincarIdentity=car.GetProperty("kuid");
                int user=traincarIdentity[0].GetInt32();
                uint content=traincarIdentity[1].GetUInt32();
                string kuid=user+":"+content;
                if(!templates.TryGetValue(kuid,out var template))throw new InvalidDataException("Selected traincar model is absent: "+kuid);
                if(template.PreparedResource98 is { } prepared &&
                    (traincarIdentity.GetArrayLength()!=3 || prepared.User!=user || prepared.Content!=content || prepared.Version!=traincarIdentity[2].GetUInt32()))
                    throw new InvalidDataException("Selected traincar needs its exact prepared revision: "+kuid);
                cars.Add(new(){Name=car.GetProperty("name").GetString()!,TraincarKuid=kuid,
                    PreparedPhysics98=template.PreparedResource98 is null?null:template.Spec,
                    Position=Vector(car.GetProperty("resolvedPosition")),WorldYawDeg=car.GetProperty("worldYawDeg").GetSingle(),
                    Parts=template.Parts.Select(p=>new ConsistPartData{MeshId=p.MeshId,Name=p.Name,IsBogey=p.IsBogey,Offset=p.Offset,YawDeg=p.YawDeg,
                        QueueInstanceCargo98=p.QueueInstanceCargo98,
                        OriginalContact0=p.OriginalContact0,OriginalContact1=p.OriginalContact1,OriginalCouplerFront=p.OriginalCouplerFront,OriginalCouplerRear=p.OriginalCouplerRear,
                        BoneBinding=p.BoneBinding,BoneMatrix=p.BoneMatrix}).ToList()});
            }
            if(cars.Count==0)throw new InvalidDataException("Selected original consist is empty.");
            consists.Add(new(){Name=cars[0].Name,Position=cars[0].Position,WorldYawDeg=cars[0].WorldYawDeg,Vehicles=cars});
        }
        if(consists.Count!=row.GetProperty("trains").GetInt32()||consists.Sum(c=>c.Vehicles.Count)!=row.GetProperty("vehicles").GetInt32())
            throw new InvalidDataException("Selected authored population count mismatch.");
        AssetLoader.BindSessionSource(placementPath,Path.Combine(assets.AssetsDir,"maps",assets.MapId,"curve_geometry.json"),assets.Track,consists);
        var inputs=NativeVehicleInitialInputSidecar.Load(inputsPath);
        if(inputs.ProfileSha256!=selection.SourceSha256||inputs.SessionSha256!=selection.PlacementSha256)throw new InvalidDataException("Foreign selected population sidecar.");
        return assets.WithAuthoredPopulation(selection,consists,inputs,objects);
    }

    private static IReadOnlyList<AuthoredProfileObject> ReadObjects(SceneAssets assets,JsonElement source,string profileKuid)
    {
        using var catalogue=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(assets.AssetsDir,"backend","session-object-assets-v1.json")));
        if(catalogue.RootElement.GetProperty("schema").GetString()!="original-session-object-assets/1")
            throw new InvalidDataException("Unknown original profile object asset catalogue.");
        var result=new List<AuthoredProfileObject>();var ids=new HashSet<int>();
        foreach(var row in source.GetProperty("semantics").GetProperty("objects").EnumerateArray())
        {
            int id=row.GetProperty("recordId").GetInt32();string kuid=row.GetProperty("kuid").GetString()!;
            if(id<0||!ids.Add(id)||row.GetProperty("tag").GetString()!="2Ost")
                throw new InvalidDataException("Unsupported or duplicate original profile object.");
            var config=catalogue.RootElement.GetProperty("assets").GetProperty(kuid).GetProperty("config");
            string type=config.GetProperty("kind").GetString()!;
            string clazz=type=="mospeedboard"?"Trackside":config.GetProperty("class").GetString()!;
            string kind=clazz switch {"TrackMark"=>"trackmark","Trigger"=>"trigger","Trackside" when type=="mospeedboard"=>"speedboard",
                _=>throw new InvalidDataException("Unbound original profile object class "+clazz)};
            var tc=row.GetProperty("trackCoordinate");uint handle=tc.GetProperty("handle").GetUInt32();float distance=tc.GetProperty("distance").GetSingle();
            var placement=row.GetProperty("placement");var position=placement.GetProperty("position");
            var p=new Vector3(position[0].GetSingle(),position[1].GetSingle(),position[2].GetSingle());
            if(handle>int.MaxValue||assets.AuthoredRoute?.Links.ContainsKey(handle)!=true||!float.IsFinite(distance)||distance<0||
                !float.IsFinite(p.X)||!float.IsFinite(p.Y)||!float.IsFinite(p.Z)||placement.GetProperty("kuid").GetString()!=kuid)
                throw new InvalidDataException("Foreign or invalid original profile object coordinate.");
            result.Add(new(id,"profile:"+profileKuid+":"+id,placement.GetProperty("name").GetString()??"",kuid,clazz,kind,
                new((int)handle,distance,tc.GetProperty("forward").GetBoolean()),p,
                placement.GetProperty("rotation").GetSingle(),row.GetProperty("instance").GetRawText(),
                kind=="speedboard"?config.GetProperty("speedlimit")[0].GetSingle():null,
                tc.TryGetProperty("legacyRangeFloats",out var ranges)?ranges.EnumerateArray().Select(v=>v.GetSingle()).ToArray():[]));
        }
        return result;
    }
}
