using System.Security.Cryptography;
using System.Text.Json;

namespace TrainzLab.Engine;

// Durable source Soup, NOT a consist asset or a clone of an authored car.
public sealed record NativeRecipePlacementOrigin132(int Version,string SourceKind,string SourceLabel,
    byte[] SourceSoup,string SourceSoupSha256,string DescriptorSha256,int DescriptorIndex,int Repetition,
    string ModelKuid,string ModelCatalogSha256)
{
    internal static string Hash(ReadOnlySpan<byte> bytes)=>Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    private static bool Sha(string? value)=>value is{Length:64}&&value.All(c=>c is >= '0' and <= '9' or >= 'a' and <= 'f');
    public static NativeRecipePlacementOrigin132 Prepare(string kind,string label,ReadOnlySpan<byte> sourceSoup,
        int descriptorIndex,int repetition,string modelKuid,ReadOnlySpan<byte> modelCatalog)
    {
        using var parsed=JsonDocument.Parse(sourceSoup.ToArray());
        var origin=new NativeRecipePlacementOrigin132(1,kind,label,sourceSoup.ToArray(),Hash(sourceSoup),
            Hash(JsonSerializer.SerializeToUtf8Bytes(parsed.RootElement)),descriptorIndex,repetition,modelKuid,Hash(modelCatalog));
        origin.Validate();return origin;
    }
    internal NativePortalVehicle83 Validate()
    {
        if(Version!=1||SourceKind is not("original-source-soup" or "consumed-source-soup" or "original-schema-fixture")||
            string.IsNullOrEmpty(SourceLabel)||SourceLabel.Length>4096||SourceLabel.Contains('\0')||SourceSoup is null||
            SourceSoup.Length is 0 or >1048576||Hash(SourceSoup)!=SourceSoupSha256||!Sha(ModelCatalogSha256))
            throw new InvalidDataException("Invalid original recipe placement provenance.");
        using var doc=JsonDocument.Parse(SourceSoup);
        if(Hash(JsonSerializer.SerializeToUtf8Bytes(doc.RootElement))!=DescriptorSha256)throw new InvalidDataException("Changed original descriptor Soup.");
        var recipe=NativePortalRecipe83.Parse(doc.RootElement);
        if(DescriptorIndex<0||DescriptorIndex>=recipe.Vehicles.Length)throw new InvalidDataException("Foreign original recipe descriptor index.");
        var car=recipe.Vehicles[DescriptorIndex];
        if(car.Kuid!=ModelKuid||Repetition<0||Repetition>=Math.Max(1,car.Number))throw new InvalidDataException("Foreign recipe model/repetition.");
        return car;
    }
    public void ValidateModelCatalog(ReadOnlySpan<byte> bytes)
    {
        Validate();if(!NativeTemplateLineage922.Matches(bytes,ModelCatalogSha256,new[]{ModelKuid}))throw new InvalidDataException("Original recipe model catalog changed.");
        using var doc=JsonDocument.Parse(bytes.ToArray());
        if(doc.RootElement.GetProperty("schema").GetString()!="quickdrive-loaded-vehicle-templates/1"||
            doc.RootElement.GetProperty("templates").EnumerateArray().Count(r=>r.GetProperty("kuid").GetString()==ModelKuid)!=1)
            throw new InvalidDataException("Recipe model is not one installed original template.");
    }
    internal NativeRecipePlacementOrigin132 Capture()=>this with{SourceSoup=(byte[])SourceSoup.Clone()};
}
