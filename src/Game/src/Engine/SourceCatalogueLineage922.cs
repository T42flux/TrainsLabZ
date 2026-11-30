using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace TrainzLab.Assets;

/// <summary>Content-aware append lineage, never an unconditional old-hash list.
/// An old saved fingerprint must authenticate actual archived catalogue bytes;
/// the selected interior or complete unchanged resource payload is compared to
/// the currently admitted file. New/changed/duplicate receivers still refuse.</summary>
internal static class SourceCatalogueLineage922
{
    private static JsonDocument? Previous(string catalog,string filename,string currentHash,string previousHash,out JsonDocument? current)
    {
        current=null;
        string path=Path.Combine(catalog,"source-catalogue-lineage922.json");if(!File.Exists(path))return null;
        byte[] now=File.ReadAllBytes(Path.Combine(catalog,filename));
        if(!Convert.ToHexString(SHA256.HashData(now)).Equals(currentHash,StringComparison.OrdinalIgnoreCase))return null;
        using var index=JsonDocument.Parse(File.ReadAllBytes(path));var root=index.RootElement;
        if(root.GetProperty("schema").GetString()!="source-catalogue-lineage922/1"||!root.GetProperty("files").TryGetProperty(filename,out var versions)||!versions.TryGetProperty(previousHash,out var raw)||raw.ValueKind!=JsonValueKind.String)return null;
        byte[] bytes;try{bytes=Convert.FromBase64String(raw.GetString()!);}catch(FormatException){return null;}
        if(!Convert.ToHexString(SHA256.HashData(bytes)).Equals(previousHash,StringComparison.OrdinalIgnoreCase))return null;
        var prior=JsonDocument.Parse(bytes);current=JsonDocument.Parse(now);
        if(prior.RootElement.GetProperty("schema").GetString()!=current.RootElement.GetProperty("schema").GetString())
        {prior.Dispose();current.Dispose();current=null;return null;}
        return prior;
    }
    internal static bool Interior(string catalog,string currentHash,string previousHash,string interior)
    {
        using var prior=Previous(catalog,"cab_control_sources.json",currentHash,previousHash,out var installed);using var now=installed;
        if(prior is null||now is null||!prior.RootElement.GetProperty("interiors").TryGetProperty(interior,out var a)||!now.RootElement.GetProperty("interiors").TryGetProperty(interior,out var b))return false;
        return JsonNode.DeepEquals(JsonNode.Parse(a.GetRawText()),JsonNode.Parse(b.GetRawText()));
    }
    internal static bool ResourceHeaderOnly(string catalog,string filename,string currentHash,string previousHash)
    {
        string? field=filename switch
        {
            "cab_animation_resources83.json" or "cab_control_animation_resources118.json"=>"cabControlsSha256",
            "vehicle_mesh_slots.json" or "vehicle_visibility.json"=>"animationCatalogueSha256",
            _=>null
        };
        if(field is null)return false;
        using var prior=Previous(catalog,filename,currentHash,previousHash,out var installed);using var now=installed;
        if(prior is null||now is null)return false;
        var a=JsonNode.Parse(prior.RootElement.GetRawText())!.AsObject();var b=JsonNode.Parse(now.RootElement.GetRawText())!.AsObject();
        if(!a.Remove(field)||!b.Remove(field))return false;
        return JsonNode.DeepEquals(a,b);
    }
}
