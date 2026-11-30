using System.Text.Json;
using System.Security.Cryptography;
using OpenTK.Mathematics;

namespace TrainzLab.Assets;

/// <summary>CRC/hash-checked original mesh attachment frames, keyed by source
/// traincar KUID. Frame positions stay in native Trainz XYZ until composed.</summary>
public sealed class VehicleRenderAttachments
{
    public sealed record Frame(Vector3 NativePosition,float[] NativeOrientation);
    public sealed record BodySource(string Mesh,string SourceMeshSha256,IReadOnlyDictionary<string,Frame> Frames);
    public sealed record Vehicle(string Kuid,string? Interior,IReadOnlyDictionary<string,Frame> Frames)
    {
        public IReadOnlyDictionary<int,BodySource> CouplerBodySources {get;init;}=new Dictionary<int,BodySource>();
        public bool TryFrame(string name,int bodyMeshId,out Frame frame)
        {
            // Only ambiguous original coupling frames require the actual
            // displayed body source. Never fall back to another model/LOD.
            if(CouplerBodySources.Count>0&&(name is "a.limfront" or "a.limback"))
            {
                frame=null!;
                return CouplerBodySources.TryGetValue(bodyMeshId,out var source)&&source.Frames.TryGetValue(name,out frame!);
            }
            return Frames.TryGetValue(name,out frame!);
        }
    }
    private readonly Dictionary<string,Vehicle> _vehicles=new(StringComparer.Ordinal);
    public IReadOnlyDictionary<string,Vehicle> Vehicles=>_vehicles;
    public static VehicleRenderAttachments Load(string path)
    {
        using var doc=JsonDocument.Parse(File.ReadAllBytes(path));var root=doc.RootElement;
        if(root.GetProperty("schema").GetString()!="original-vehicle-render-attachments/1"||
            root.GetProperty("errors").GetArrayLength()!=0||root.GetProperty("ambiguous").GetArrayLength()!=0)
            throw new InvalidDataException("Original vehicle render attachment catalogue is unresolved.");
        var templateSources=new Dictionary<(string Kuid,int MeshId),(string Mesh,string Sha)>();
        if(root.TryGetProperty("couplerTemplatesSha256",out var templatePin))
        {
            string templates=Path.Combine(Path.GetDirectoryName(path)!,"quickdrive_vehicle_templates.json");
            if(!Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(templates))).Equals(templatePin.GetString(),StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Coupler body-source identities do not match the loaded vehicle templates.");
            using var templateDoc=JsonDocument.Parse(File.ReadAllBytes(templates));
            foreach(var car in templateDoc.RootElement.GetProperty("templates").EnumerateArray())
            foreach(var part in car.GetProperty("parts").EnumerateArray())
                if(!part.GetProperty("bogey").GetBoolean()&&part.TryGetProperty("sourceMeshSha256",out var sourceHash))
                {
                    var key=(car.GetProperty("kuid").GetString()!,part.GetProperty("meshId").GetInt32());
                    var source=(part.GetProperty("mesh").GetString()!,sourceHash.GetString()!);
                    if(templateSources.TryGetValue(key,out var prior)&&prior!=source)throw new InvalidDataException("Conflicting coupling template body identity.");
                    templateSources[key]=source;
                }
        }
        var result=new VehicleRenderAttachments();
        foreach(var row in root.GetProperty("vehicles").EnumerateArray())
        {
            string kuid=row.GetProperty("kuid").GetString()!;
            JsonElement interior=row.GetProperty("interior");string? interiorKuid=null;
            if(interior.ValueKind==JsonValueKind.Object)interiorKuid=interior.GetProperty("kuid").GetString();
            else if(interior.ValueKind==JsonValueKind.Array&&interior.GetArrayLength()>0)
                interiorKuid="-1:"+interior[0].GetInt32();
            else if(interior.ValueKind==JsonValueKind.String)interiorKuid=interior.GetString();
            var frames=new Dictionary<string,Frame>(StringComparer.Ordinal);
            foreach(var entry in row.GetProperty("attachments").EnumerateObject())
            {
                if(entry.Value.GetArrayLength()!=1)throw new InvalidDataException("Ambiguous source attachment: "+kuid+"/"+entry.Name);
                var candidate=entry.Value[0];var frame=candidate.GetProperty("frame");
                float[] p=frame.GetProperty("positionTrainz").EnumerateArray().Select(v=>v.GetSingle()).ToArray();
                float[] q=frame.GetProperty("orientationTrainz").EnumerateArray().Select(v=>v.GetSingle()).ToArray();
                if(p.Length!=3||q.Length!=9||p.Concat(q).Any(v=>!float.IsFinite(v))||candidate.GetProperty("sourceMeshes").GetArrayLength()==0)
                    throw new InvalidDataException("Invalid source attachment: "+kuid+"/"+entry.Name);
                frames.Add(entry.Name,new(new(p[0],p[1],p[2]),q));
            }
            var bodies=new Dictionary<int,BodySource>();
            if(row.TryGetProperty("couplerBodySources",out var selected))
            {
                if(!root.TryGetProperty("couplerTemplatesSha256",out _))throw new InvalidDataException("Coupler body sources have no template fingerprint.");
                foreach(var source in selected.EnumerateArray())
                {
                    int meshId=source.GetProperty("meshId").GetInt32();string hash=source.GetProperty("sourceMeshSha256").GetString()!;
                    if(meshId<0||hash.Length!=64||hash.Any(c=>!Uri.IsHexDigit(c)))throw new InvalidDataException("Invalid coupling body source: "+kuid);
                    string meshName=source.GetProperty("mesh").GetString()!;
                    if(!templateSources.TryGetValue((kuid,meshId),out var expected)||expected.Mesh!=meshName||expected.Sha!=hash)
                        throw new InvalidDataException("Selected coupling body contradicts loaded template provenance: "+kuid);
                    var limits=new Dictionary<string,Frame>(StringComparer.Ordinal);
                    foreach(var entry in source.GetProperty("attachments").EnumerateObject())
                    {
                        if(entry.Name is not("a.limfront" or "a.limback"))throw new InvalidDataException("Unexpected source-selected coupling attachment.");
                        var candidate=entry.Value;var f=candidate.GetProperty("frame");
                        float[] p=f.GetProperty("positionTrainz").EnumerateArray().Select(v=>v.GetSingle()).ToArray();
                        float[] q=f.GetProperty("orientationTrainz").EnumerateArray().Select(v=>v.GetSingle()).ToArray();
                        if(p.Length!=3||q.Length!=9||p.Concat(q).Any(v=>!float.IsFinite(v))||
                            !candidate.GetProperty("sourceMeshes").EnumerateArray().Any(s=>s.GetProperty("sha256").GetString()==hash))
                            throw new InvalidDataException("Invalid source-selected coupling frame: "+kuid);
                        limits.Add(entry.Name,new(new(p[0],p[1],p[2]),q));
                    }
                    if(limits.Count!=2)throw new InvalidDataException("Incomplete source-selected coupling frame: "+kuid);
                    bodies.Add(meshId,new(meshName,hash,limits));
                }
                if(bodies.Count==0)throw new InvalidDataException("Empty source-selected coupling frame table: "+kuid);
            }
            result._vehicles.Add(kuid,new(kuid,interiorKuid,frames){CouplerBodySources=bodies});
        }
        return result;
    }
    internal void IncludePrepared98(Vehicle vehicle) => _vehicles.Add(vehicle.Kuid, vehicle);
    public string? InteriorFor(string traincar)=>_vehicles.TryGetValue(traincar,out var car)?car.Interior:null;
    /// <summary>Original555ee8: try a.cabback for reversed physical controls,
    /// then a.cabfront, finally the actual vehicle frame.</summary>
    public Frame CabFrame(string traincar,bool reversed)
    {
        if(!_vehicles.TryGetValue(traincar,out var car))throw new InvalidDataException("No original render identity: "+traincar);
        if(reversed&&car.Frames.TryGetValue("a.cabback",out var rear))return rear;
        if(car.Frames.TryGetValue("a.cabfront",out var front))return front;
        return new(Vector3.Zero,[1,0,0,0,1,0,0,0,1]);
    }
}
