using System.Security.Cryptography;
using System.Text.Json;
using OpenTK.Mathematics;

namespace TrainzLab.Assets;

/// <summary>Original body mesh-table instance declarations. Geometry remains
/// the immutable exported part; names/ATCH and clocks belong to each slot.</summary>
public sealed class VehicleMeshSlotCatalogue
{
    public sealed record Slot(string Name,string Model,string Animation,IReadOnlyList<int> Parts,
        bool AutoCreate,float LoopSpeed,Matrix4 Attachment,IReadOnlyList<string> Queues);
    private readonly Dictionary<string,IReadOnlyList<Slot>> _vehicles=new(StringComparer.Ordinal);
    public string MetadataSha256 {get;private set;}="";
    private readonly Dictionary<string,string> _localSourceHashes98 = new(StringComparer.Ordinal);
    internal string MetadataFor98(string key) => _localSourceHashes98.GetValueOrDefault(key, MetadataSha256);
    internal void IncludePrepared98(string key, string manifest, IReadOnlyList<Slot> slots)
    {
        _vehicles.Add(key, slots);
        _localSourceHashes98.Add(key, manifest);
    }
    public IReadOnlyDictionary<string,IReadOnlyList<Slot>> Vehicles=>_vehicles;
    public IReadOnlyList<Slot> Find(string kuid)=>_vehicles.GetValueOrDefault(kuid)??Array.Empty<Slot>();
    private string? _catalogDirectory922;
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string,bool> _lineage922=new(StringComparer.Ordinal);
    internal bool AcceptsMetadata922(string? previous)=>previous is not null&&(_lineage922.GetOrAdd(previous,hash=>_catalogDirectory922 is{}folder&&SourceCatalogueLineage922.ResourceHeaderOnly(folder,"vehicle_mesh_slots.json",MetadataSha256,hash)));
    public static VehicleMeshSlotCatalogue LoadOptional(string assetsDir,VehicleAnimationCatalogue resources)
    {
        string file=Path.Combine(assetsDir,"catalog","vehicle_mesh_slots.json");
        if(!File.Exists(file))file=Path.Combine(assetsDir,"local","catalog","vehicle_mesh_slots.json");
        var result=new VehicleMeshSlotCatalogue();if(!File.Exists(file))return result;
        byte[] raw=File.ReadAllBytes(file);using var doc=JsonDocument.Parse(raw);var root=doc.RootElement;
        if(root.GetProperty("schema").GetString()!="trainzlab-original-vehicle-mesh-slots/1"||
            root.GetProperty("animationCatalogueSha256").GetString()!=resources.MetadataSha256)
            throw new InvalidDataException("Body mesh-table catalogue differs from original animation resources.");
        result.MetadataSha256=Convert.ToHexString(SHA256.HashData(raw)).ToLowerInvariant();
        result._catalogDirectory922=Path.GetDirectoryName(file);
        foreach(var row in root.GetProperty("vehicles").EnumerateArray())
        {
            string kuid=row.GetProperty("kuid").GetString()!;var car=resources.Find(kuid)??throw new InvalidDataException("Absent original body vehicle.");
            var slots=new List<Slot>();var names=new HashSet<string>(StringComparer.Ordinal);
            foreach(var value in row.GetProperty("slots").EnumerateArray())
            {
                string name=value.GetProperty("name").GetString()!,model=value.GetProperty("model").GetString()!,animation=value.GetProperty("animation").GetString()!;
                int[] parts=value.GetProperty("parts").EnumerateArray().Select(p=>p.GetInt32()).ToArray();
                bool create=value.GetProperty("autoCreate").ValueKind!=JsonValueKind.Null&&value.GetProperty("autoCreate").GetInt32()!=0;
                float speed=value.GetProperty("animationLoopSpeed").ValueKind==JsonValueKind.Null?0:value.GetProperty("animationLoopSpeed").GetSingle();
                if(!names.Add(name)||!float.IsFinite(speed)||!resources.Models.ContainsKey(model)||!resources.Animations.ContainsKey(animation)||parts.Length==0||
                    parts.Distinct().Count()!=parts.Length||parts.Any(i=>i<0||i>=car.Parts.Count||car.Parts[i].Bogey||car.Parts[i].Model!=model))
                    throw new InvalidDataException("Original body slot identity differs: "+kuid+"/"+name);
                Matrix4 attachment=Matrix4.Identity;var att=value.GetProperty("attachment");
                if(att.ValueKind!=JsonValueKind.Null)
                {
                    string parentModel=att.GetProperty("model").GetString()!,attName=value.GetProperty("attachmentName").GetString()!;
                    if(!resources.Models.TryGetValue(parentModel,out var parent)||parent.Sha256!=att.GetProperty("modelSha256").GetString())
                        throw new InvalidDataException("Original attachment parent is absent.");
                    float[] position=att.GetProperty("position").EnumerateArray().Select(v=>v.GetSingle()).ToArray();
                    float[] rotation=att.GetProperty("orientation").EnumerateArray().Select(v=>v.GetSingle()).ToArray();
                    if(position.Length!=3||rotation.Length!=9||position.Concat(rotation).Any(v=>!float.IsFinite(v))||
                        !parent.Attachments.Any(a=>a.Name==attName&&a.Position==new Vector3(position[0],position[1],position[2])&&a.Orientation.SequenceEqual(rotation)))
                        throw new InvalidDataException("Exact original attachment differs: "+attName);
                    attachment=VehicleBoneCatalogue.ToRenderMatrix(new(position[0],position[1],position[2]),rotation);
                }
                else if(value.GetProperty("attachmentName").ValueKind!=JsonValueKind.Null)
                    throw new InvalidDataException("Authored attachment has no source frame.");
                slots.Add(new(name,model,animation,Array.AsReadOnly(parts),create,speed,attachment,
                    Array.AsReadOnly(value.GetProperty("queues").EnumerateArray().Select(q=>q.GetString()!).ToArray())));
            }
            result._vehicles.Add(kuid,slots.AsReadOnly());
        }
        return result;
    }
}
