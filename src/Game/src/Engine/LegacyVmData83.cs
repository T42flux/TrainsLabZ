using System.Collections.ObjectModel;
using System.Security.Cryptography;
using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>Read-only decoder for historical gsl-vm-statics/v2 DATA graphs.
/// It never executes a frame/opcode or creates a legacy object interpreter.
/// Typed owner adapters must explicitly admit the original source state.</summary>
internal sealed class LegacyVmData83 : IDisposable
{
    internal const string LibraryCatalogSha83="8f2a3f3afe8f4eb84502cf19dada56edd2bac3748e8bc7a1e9eade363aa70952";
    private readonly JsonDocument document;
    internal IReadOnlyList<JsonElement> Nodes {get;}
    internal JsonElement Root {get;}
    internal JsonElement Identity {get;}
    internal IReadOnlyDictionary<string,JsonElement> Host {get;}
    internal IReadOnlyList<JsonElement> HostRoots {get;}
    internal IReadOnlyDictionary<string,string> Libraries {get;}
    internal double SourceClock {get;}
    internal double PhysicalClock {get;}
    internal string MapId {get;}
    private static readonly HashSet<string> Types=new(StringComparer.Ordinal)
        {"dict","list","tuple","set","GSObject","GSArray","GSString","GSThread","Frame","HostSearch","Placed"};
    internal LegacyVmData83(string json,double physicalClock,string mapId,string sourceLibraryCatalog)
    {
        if(!double.IsFinite(physicalClock)||physicalClock<0||json.Length>256*1024*1024)
            throw new InvalidDataException("Invalid legacy data graph clock/size.");
        document=JsonDocument.Parse(json,new(){MaxDepth=256});
        try
        {
            var top=document.RootElement;
            if(top.GetProperty("schema").GetString()!="gsl-vm-statics/v2")throw new InvalidDataException("Unknown historical data graph schema.");
            Identity=top.GetProperty("identity");MapId=mapId;
            if(Identity.GetProperty("mapId").GetString()!=mapId)throw new InvalidDataException("Legacy source graph belongs to another route.");
            Nodes=Array.AsReadOnly(top.GetProperty("nodes").EnumerateArray().ToArray());
            if(Nodes.Count==0||Nodes.Count>250000)throw new InvalidDataException("Invalid legacy node inventory.");
            ValidateEncoded(top);
            foreach(var node in Nodes)
            {
                string type=node.GetProperty("type").GetString()??"";
                if(!Types.Contains(type))throw new InvalidDataException("Unknown legacy data node: "+type);
                if(type is "dict" or "list" or "tuple" or "set")
                {
                    if(node.GetProperty("items").ValueKind!=JsonValueKind.Array)throw new InvalidDataException("Invalid legacy container.");
                    if(type=="dict")_ = Map(node);
                }
                else if(node.GetProperty("fields").ValueKind!=JsonValueKind.Object)throw new InvalidDataException("Invalid legacy object fields.");
            }
            Root=top.GetProperty("root");var root=Map(Root);
            SourceClock=Number(top.GetProperty("clock"));PhysicalClock=physicalClock;
            if(SourceClock<0||Number(root["clock"])!=SourceClock)throw new InvalidDataException("Legacy graph clocks disagree.");
            Host=Map(root["host"]);HostRoots=Items(root["hostRoots"]);
            byte[] raw=File.ReadAllBytes(sourceLibraryCatalog);
            if(Convert.ToHexString(SHA256.HashData(raw)).ToLowerInvariant()!=LibraryCatalogSha83)
                throw new InvalidDataException("Original legacy library catalogue changed.");
            using var catalog=JsonDocument.Parse(raw);
            if(catalog.RootElement.GetProperty("schema").GetString()!="original-legacy-import-libraries83/1")throw new InvalidDataException("Unknown legacy source library catalogue.");
            var admitted=new Dictionary<string,string>(StringComparer.Ordinal);
            foreach(var pair in top.GetProperty("libraries").EnumerateObject())
            {
                string sha=pair.Value.GetString()??"";
                if(!catalog.RootElement.GetProperty("libraries").TryGetProperty(pair.Name,out var source)||source.GetProperty("sha256").GetString()!=sha||
                    !admitted.TryAdd(pair.Name,sha))throw new InvalidDataException("Legacy original library identity differs: "+pair.Name);
            }
            Libraries=new ReadOnlyDictionary<string,string>(admitted);
        }
        catch{document.Dispose();throw;}
    }
    private void ValidateEncoded(JsonElement value)
    {
        if(value.ValueKind==JsonValueKind.Object)
        {
            var properties=value.EnumerateObject().ToArray();
            if(properties.Select(p=>p.Name).Distinct(StringComparer.Ordinal).Count()!=properties.Length)
                throw new InvalidDataException("Duplicate legacy graph JSON property.");
            if(value.TryGetProperty("ref",out var reference))
            {
                if(properties.Length!=1||!reference.TryGetInt32(out int index)||index<0||index>=Nodes.Count)
                    throw new InvalidDataException("Invalid legacy graph reference.");
            }
            else foreach(var p in properties)ValidateEncoded(p.Value);
        }
        else if(value.ValueKind==JsonValueKind.Array)foreach(var item in value.EnumerateArray())ValidateEncoded(item);
        else if(value.ValueKind==JsonValueKind.Number&&!double.IsFinite(value.GetDouble()))
            throw new InvalidDataException("Nonfinite legacy graph number.");
    }
    internal JsonElement Resolve(JsonElement encoded)
        =>encoded.ValueKind==JsonValueKind.Object&&encoded.TryGetProperty("ref",out var id)?Nodes[id.GetInt32()]:encoded;
    internal IReadOnlyDictionary<string,JsonElement> Map(JsonElement encoded)
    {
        var node=Resolve(encoded);
        if(node.ValueKind!=JsonValueKind.Object||node.GetProperty("type").GetString()!="dict")
            throw new InvalidDataException("Expected an original legacy dictionary node.");
        var result=new Dictionary<string,JsonElement>(StringComparer.Ordinal);
        foreach(var pair in node.GetProperty("items").EnumerateArray())
        {
            if(pair.ValueKind!=JsonValueKind.Array||pair.GetArrayLength()!=2)throw new InvalidDataException("Malformed legacy dictionary entry.");
            var key=pair[0];
            if(key.ValueKind is not(JsonValueKind.String or JsonValueKind.Number))
                throw new InvalidDataException("Legacy typed import requires a scalar dictionary key.");
            string text=key.ValueKind==JsonValueKind.String?key.GetString()!:key.GetRawText();
            if(!result.TryAdd(text,pair[1]))throw new InvalidDataException("Repeated legacy dictionary key: "+text);
        }
        return new ReadOnlyDictionary<string,JsonElement>(result);
    }
    internal IReadOnlyList<JsonElement> Items(JsonElement encoded)
    {
        for(int depth=0;depth<64;depth++)
        {
            var value=Resolve(encoded);string type=value.GetProperty("type").GetString()??"";
            if(type=="GSArray"){encoded=value.GetProperty("fields").GetProperty("items");continue;}
            if(type is not("list" or "tuple" or "set"))throw new InvalidDataException("Expected a legacy source array/list.");
            return Array.AsReadOnly(value.GetProperty("items").EnumerateArray().ToArray());
        }
        throw new InvalidDataException("Cyclic legacy array container.");
    }
    internal JsonElement Fields(JsonElement encoded)=>Resolve(encoded).GetProperty("fields");
    internal IReadOnlyDictionary<string,JsonElement> ObjectData(JsonElement encoded)=>Map(Fields(encoded).GetProperty("data"));
    internal JsonElement Member(JsonElement encoded,int member)=>Map(Fields(encoded).GetProperty("members"))[member.ToString(System.Globalization.CultureInfo.InvariantCulture)];
    internal string ClassName(JsonElement encoded)=>Fields(encoded).GetProperty("class_name").GetString()??throw new InvalidDataException("Missing legacy source class.");
    internal string? HostKey(JsonElement encoded){var value=Resolve(encoded).GetProperty("hostKey");return value.ValueKind==JsonValueKind.Null?null:value.GetString();}
    internal string Text(JsonElement encoded)
    {
        var value=Resolve(encoded);
        if(value.ValueKind==JsonValueKind.String)return value.GetString()!;
        if(value.ValueKind==JsonValueKind.Object&&value.GetProperty("type").GetString()=="GSString")
            return value.GetProperty("fields").GetProperty("value").GetString()!;
        throw new InvalidDataException("Expected original legacy string data.");
    }
    internal static double Number(JsonElement value)
        =>value.ValueKind==JsonValueKind.Number&&value.TryGetDouble(out double number)&&double.IsFinite(number)?number:
            throw new InvalidDataException("Expected finite original legacy number.");
    internal static bool Bool(JsonElement value)=>value.ValueKind switch
    {
        JsonValueKind.True=>true,JsonValueKind.False=>false,
        JsonValueKind.Number when Number(value)==0=>false,
        JsonValueKind.Number when Number(value)==1=>true,
        _=>throw new InvalidDataException("Expected original legacy boolean data.")
    };
    internal double TranslateDeadline(double sourceDeadline)
        =>TranslateDeadline(sourceDeadline,PhysicalClock);
    internal double TranslateDeadline(double sourceDeadline,double targetClock)
    {
        if(!double.IsFinite(sourceDeadline)||!double.IsFinite(targetClock))throw new InvalidDataException("Nonfinite legacy source deadline/domain.");
        double deadline=targetClock+(sourceDeadline-SourceClock);
        return double.IsFinite(deadline)?deadline:throw new InvalidDataException("Legacy source deadline overflow.");
    }
    public void Dispose()=>document.Dispose();
}
