using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text.Json;

namespace TrainzLab.Assets;

/// <summary>CRC/hash-proven source controls and existing mesh identities. This
/// metadata does not allocate geometry or substitute a different interior.</summary>
public sealed class CabControlSources
{
    public sealed record Control(string Name,string Kind,string Mesh,float Opacity,bool AutoCreate,JsonElement Configuration);
    public sealed record Interior(string Kuid,string? Script,string? ClassName,IReadOnlyDictionary<string,Control> Controls,
        IReadOnlyDictionary<int,string> PartControls,string ConfigSha256="")
    {
        internal string? CatalogueDirectory922 {get;init;}
        internal string? CatalogueSha922 {get;init;}
        internal bool AcceptsCatalogue922(string previous,string current)
            =>CatalogueDirectory922 is{}folder&&CatalogueSha922==current&&SourceCatalogueLineage922.Interior(folder,current,previous,Kuid);
        public float PartOpacity(int meshId)
        {
            if(!PartControls.TryGetValue(meshId,out string? name))throw new InvalidDataException("Cab part has no original control binding.");
            return Controls.TryGetValue(name,out var control)?control.Opacity:1f;
        }
    }
    private static readonly ConcurrentDictionary<string,CabControlSources> Cache=new(StringComparer.Ordinal);
    public IReadOnlyDictionary<string,Interior> Interiors {get;}
    public string Sha256 {get;}
    private CabControlSources(byte[] bytes,string sha,string directory)
    {
        Sha256=sha;using var doc=JsonDocument.Parse(bytes);
        if(doc.RootElement.GetProperty("schema").GetString()!="original-cab-control-sources/1")
            throw new InvalidDataException("Unknown original cab control metadata.");
        var result=new Dictionary<string,Interior>(StringComparer.Ordinal);
        foreach(var row in doc.RootElement.GetProperty("interiors").EnumerateObject())
        {
            var controls=new Dictionary<string,Control>(StringComparer.Ordinal);
            foreach(var item in row.Value.GetProperty("controls").EnumerateObject())
            {
                var c=item.Value;
                float Number(string key,float fallback)
                {
                    if(!c.TryGetProperty(key,out var value))return fallback;
                    if(value.ValueKind==JsonValueKind.Array)value=value[0];
                    float number=value.GetSingle();
                    if(!float.IsFinite(number))throw new InvalidDataException("Non-finite source cab control parameter.");
                    return number;
                }
                string Text(string key)=>c.TryGetProperty(key,out var value)?value.GetString()??"":"";
                controls.Add(item.Name,new(item.Name,Text("kind"),Text("mesh"),Number("opacity",1),Number("auto-create",1)!=0,c.Clone()));
            }
            var parts=row.Value.GetProperty("parts").EnumerateArray().ToDictionary(p=>p.GetProperty("meshId").GetInt32(),p=>p.GetProperty("control").GetString()!);
            string? Optional(string key)=>row.Value.TryGetProperty(key,out var value)&&value.ValueKind==JsonValueKind.String?value.GetString():null;
            result.Add(row.Name,new(row.Name,Optional("script"),Optional("className"),controls,parts,
                row.Value.GetProperty("source").GetProperty("sha256").GetString()!){CatalogueDirectory922=directory,CatalogueSha922=sha});
        }
        Interiors=result;
    }
    internal static CabControlSources ReadPrepared98(byte[] bytes, string directory) =>
        new(bytes, Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(), directory);

    public static CabControlSources Load(string catalogDirectory)
    {
        byte[] bytes=File.ReadAllBytes(Path.Combine(catalogDirectory,"cab_control_sources.json"));
        string sha=Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        string directory=Path.GetFullPath(catalogDirectory);return Cache.GetOrAdd(directory+"|"+sha,_=>new(bytes,sha,directory));
    }
}
