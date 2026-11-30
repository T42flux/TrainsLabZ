using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace TrainzLab.Engine;

internal static class NativeTemplateLineage922
{
    internal static bool Matches(ReadOnlySpan<byte> current,string originalHash,IEnumerable<string> models)
    {
        if(current.IsEmpty)return false;
        string hash=Convert.ToHexString(SHA256.HashData(current)).ToLowerInvariant();if(hash==originalHash)return true;
        using var document=JsonDocument.Parse(current.ToArray());var root=document.RootElement;
        if(!root.TryGetProperty("originalCatalogues922",out var archives)||!archives.TryGetProperty(originalHash,out var archived)||archived.ValueKind!=JsonValueKind.String)return false;
        byte[] source;
        try{source=Convert.FromBase64String(archived.GetString()!);}catch(FormatException){return false;}
        if(Convert.ToHexString(SHA256.HashData(source)).ToLowerInvariant()!=originalHash)return false;
        using var old=JsonDocument.Parse(source);if(old.RootElement.GetProperty("schema").GetString()!=root.GetProperty("schema").GetString())return false;
        var previous=old.RootElement.GetProperty("templates").EnumerateArray().ToArray();var installed=root.GetProperty("templates").EnumerateArray().ToArray();
        foreach(string kuid in models.Distinct(StringComparer.Ordinal))
        {
            var a=previous.Where(t=>t.GetProperty("kuid").GetString()==kuid).ToArray();var b=installed.Where(t=>t.GetProperty("kuid").GetString()==kuid).ToArray();
            if(a.Length!=1||b.Length!=1||!JsonNode.DeepEquals(JsonNode.Parse(a[0].GetRawText()),JsonNode.Parse(b[0].GetRawText())))return false;
        }
        return true;
    }
}
