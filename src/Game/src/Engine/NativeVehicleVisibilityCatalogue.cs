using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>CRC-audited source mesh-table occurrences, including the original
/// legacy table producer. Geometry remains the existing immutable export.
/// Empty part lists (notably unexported shadows) never become ready models.</summary>
public sealed class NativeVehicleVisibilityCatalogue
{
    public sealed record Slot(string Name,IReadOnlyList<int> Parts,bool AutoCreate,int Parent);
    public sealed record Vehicle(string Kuid,IReadOnlyList<Slot> Slots);
    private readonly Dictionary<string,Vehicle> _vehicles=new(StringComparer.Ordinal);
    public string MetadataSha256 {get;private set;}="";
    public IReadOnlyDictionary<string,Vehicle> Vehicles=>_vehicles;
    public Vehicle? Find(string kuid)=>_vehicles.GetValueOrDefault(kuid);
    private string? _catalogDirectory922;
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string,bool> _lineage922=new(StringComparer.Ordinal);
    internal bool AcceptsMetadata922(string previous)=>_lineage922.GetOrAdd(previous,hash=>_catalogDirectory922 is{}folder&&SourceCatalogueLineage922.ResourceHeaderOnly(folder,"vehicle_visibility.json",MetadataSha256,hash));
    private static JsonElement Scalar(JsonElement value)=>value.ValueKind==JsonValueKind.Array?value[0]:value;
    public static NativeVehicleVisibilityCatalogue? LoadOptional(string assetsDir,VehicleAnimationCatalogue animations)
    {
        string file=Path.Combine(assetsDir,"catalog","vehicle_visibility.json");
        if(!File.Exists(file))file=Path.Combine(assetsDir,"local","catalog","vehicle_visibility.json");
        if(!File.Exists(file))return null;
        return Read(file,animations);
    }
    public static NativeVehicleVisibilityCatalogue Read(string file,VehicleAnimationCatalogue animations)
    {
        byte[] raw=File.ReadAllBytes(file);using var doc=JsonDocument.Parse(raw);var root=doc.RootElement;
        if(root.GetProperty("schema").GetString()!="trainzlab-original-vehicle-visibility/1"||
            root.GetProperty("animationCatalogueSha256").GetString()!=animations.MetadataSha256)
            throw new InvalidDataException("Visibility table differs from the original animation catalogue.");
        var result=new NativeVehicleVisibilityCatalogue{MetadataSha256=Convert.ToHexString(SHA256.HashData(raw)).ToLowerInvariant(),_catalogDirectory922=Path.GetDirectoryName(file)};
        foreach(var row in root.GetProperty("vehicles").EnumerateArray())
        {
            string kuid=row.GetProperty("kuid").GetString()!;
            var definition=animations.Find(kuid)??throw new InvalidDataException("Visibility vehicle is absent: "+kuid);
            var records=row.GetProperty("slots").EnumerateArray().ToArray();
            string[] names=records.Select(s=>s.GetProperty("name").GetString()!).ToArray();
            if(names.Any(string.IsNullOrEmpty)||names.Distinct(StringComparer.Ordinal).Count()!=names.Length)
                throw new InvalidDataException("Duplicate original visibility slot: "+kuid);
            var slots=new List<Slot>();
            for(int i=0;i<records.Length;i++)
            {
                var value=records[i];var config=value.GetProperty("config");
                int[] parts=value.GetProperty("resolvedCurrentParts").EnumerateArray().Select(p=>p.GetInt32()).ToArray();
                if(value.GetProperty("ordinal").GetInt32()!=i||parts.Distinct().Count()!=parts.Length||
                    parts.Any(p=>p<0||p>=definition.Parts.Count||definition.Parts[p].Bogey))
                    throw new InvalidDataException("Original visibility part occurrence differs: "+kuid+"/"+names[i]);
                // None of the audited102 tables authors night-mesh-base. A
                // future table needs its separate native night owner, not an
                // inferred relation from the name of a shadow slot.
                if(config.TryGetProperty("night-mesh-base",out _))
                    throw new InvalidDataException("Original night mesh owner is not bound: "+kuid);
                int parent=-1;
                if(config.TryGetProperty("att",out var att)&&!string.IsNullOrEmpty(Scalar(att).GetString()))
                {
                    string parentName=config.TryGetProperty("att-parent",out var p)?Scalar(p).GetString()??"":"";
                    parent=parentName.Length==0?0:Array.IndexOf(names,parentName);
                    if(parent<0||parent==i)throw new InvalidDataException("Original attachment parent differs: "+names[i]);
                }
                bool create=config.TryGetProperty("auto-create",out var auto)&&Scalar(auto).GetInt32()!=0;
                slots.Add(new(names[i],Array.AsReadOnly(parts),create,parent));
            }
            foreach(var slot in slots)
            {
                var seen=new HashSet<int>();int parent=slot.Parent;
                while(parent!=-1)
                {
                    if(!seen.Add(parent))throw new InvalidDataException("Cyclic original mesh-table parent.");
                    parent=slots[parent].Parent;
                }
            }
            // Join every retained geometry identity, not merely a body count.
            var geometry=row.GetProperty("geometryParts").EnumerateArray().ToArray();
            if(geometry.Length!=definition.Parts.Count||geometry.Where((p,i)=>
                p.GetProperty("ordinal").GetInt32()!=i||p.GetProperty("meshId").GetInt32()!=definition.Parts[i].MeshId||
                p.GetProperty("model").GetString()!=definition.Parts[i].Model||p.GetProperty("bogey").GetBoolean()!=definition.Parts[i].Bogey).Any())
                throw new InvalidDataException("Visibility geometry changed: "+kuid);
            result._vehicles.Add(kuid,new(kuid,slots.AsReadOnly()));
        }
        return result;
    }
}
