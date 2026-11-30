using System.Security.Cryptography;
using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>User-authored descriptor identity. NEVER an installed asset KUID or original consist SHA.
/// Original model authentication remains the unchanged vehicle-template catalogue/factory.</summary>
public sealed record NativeUserConsistDefinition89(int Version,string Kind,Guid Id,string Name,
    IReadOnlyList<QuickDriveSavedVehicle> Vehicles,string ModelCatalogSha256,string DefinitionSha256)
{
    private static string Hash(ReadOnlySpan<byte> bytes)=>Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    private static bool Sha(string? value)=>value is {Length:64}&&value.All(c=>c is >= '0' and <= '9' or >= 'a' and <= 'f');
    private static byte[] Canonical(Guid id,string name,IReadOnlyList<QuickDriveSavedVehicle> cars,string models)=>JsonSerializer.SerializeToUtf8Bytes(new{
        schema="trainzlab-user-consist-definition/1",id=id.ToString("D"),name,models,
        vehicles = cars.Select(car => car.LocalModelSha256 is null
            ? (object)new { kuid = car.Kuid, facing = car.Facing }
            : new { kuid = car.Kuid, facing = car.Facing, localModelSha256 = car.LocalModelSha256 }).ToArray() });
    public static NativeUserConsistDefinition89 Create(Guid id,string name,IReadOnlyList<QuickDriveSavedVehicle> cars,ReadOnlySpan<byte> originalModelCatalog)
    {
        ArgumentNullException.ThrowIfNull(cars);
        string models=Hash(originalModelCatalog);var copy=Array.AsReadOnly(cars.ToArray());
        var definition=new NativeUserConsistDefinition89(1,"user-definition",id,name,copy,models,Hash(Canonical(id,name,copy,models)));
        definition.ValidateModelCatalog(originalModelCatalog);return definition;
    }
    internal sealed class ExactModelCatalog97f11
    {
        private readonly HashSet<string> _uniqueModels;
        internal string Sha256 { get; }

        internal ExactModelCatalog97f11(ReadOnlyMemory<byte> bytes)
        {
            using var document = JsonDocument.Parse(bytes);
            Sha256 = Hash(bytes.Span);
            _uniqueModels = ReadUniqueModels98(document.RootElement);
        }

        internal ExactModelCatalog97f11(ReadOnlySpan<byte> bytes,JsonElement catalogue)
        {
            Sha256 = Hash(bytes);
            _uniqueModels = ReadUniqueModels98(catalogue);
        }

        private static HashSet<string> ReadUniqueModels98(JsonElement catalogue)
        {
            if (catalogue.GetProperty("schema").GetString() != "quickdrive-loaded-vehicle-templates/1")
                throw new InvalidDataException("Unknown original model catalogue.");
            return catalogue.GetProperty("templates").EnumerateArray()
                .GroupBy(template => template.GetProperty("kuid").GetString()!, StringComparer.Ordinal)
                .Where(group => group.Count() == 1).Select(group => group.Key).ToHashSet(StringComparer.Ordinal);
        }

        internal void Validate(NativeUserConsistDefinition89 definition)
        {
            definition.Validate();
            if (definition.ModelCatalogSha256 != Sha256)
                throw new InvalidDataException("User consist original model catalogue changed.");
            foreach (var car in definition.Vehicles)
                if (car.LocalModelSha256 is null && !_uniqueModels.Contains(car.Kuid))
                    throw new InvalidDataException("User consist model is not one authenticated installed original: " + car.Kuid);
        }
    }

    internal static NativeUserConsistDefinition89 Create(Guid id, string name, IReadOnlyList<QuickDriveSavedVehicle> cars,
        ExactModelCatalog97f11 catalog)
    {
        var copy = Array.AsReadOnly(cars.ToArray());
        var result = new NativeUserConsistDefinition89(1, "user-definition", id, name, copy, catalog.Sha256,
            Hash(Canonical(id, name, copy, catalog.Sha256)));
        catalog.Validate(result);
        return result;
    }

    public void Validate()
    {
        if(Version!=1||Kind!="user-definition"||Id==Guid.Empty||string.IsNullOrWhiteSpace(Name)||Name.Length>512||Name.Contains('\0')||
            Vehicles is null||Vehicles.Count is 0 or >4096||Vehicles.Any(c=>c is null||string.IsNullOrWhiteSpace(c.Kuid)||c.Kuid.Length>256||c.Kuid.Contains('\0'))||
            Vehicles.Any(car => car.LocalModelSha256 is not null && !Sha(car.LocalModelSha256)) ||
            !Sha(ModelCatalogSha256)||!Sha(DefinitionSha256)||Hash(Canonical(Id,Name,Vehicles,ModelCatalogSha256))!=DefinitionSha256)
            throw new InvalidDataException("Invalid user consist definition/provenance.");
    }
    public void ValidateModelCatalog(ReadOnlySpan<byte> bytes)
    {
        Validate();
        var stock = Vehicles.Where(car => car.LocalModelSha256 is null).ToArray();
        if (!NativeTemplateLineage922.Matches(bytes, ModelCatalogSha256, stock.Select(car => car.Kuid)))
            throw new InvalidDataException("User consist original model catalogue changed.");
        using var document=JsonDocument.Parse(bytes.ToArray());
        if(document.RootElement.GetProperty("schema").GetString()!="quickdrive-loaded-vehicle-templates/1")throw new InvalidDataException("Unknown original model catalogue.");
        var installed=document.RootElement.GetProperty("templates").EnumerateArray().Select(r=>r.GetProperty("kuid").GetString()!).ToArray();
        foreach (var car in stock)
            if(installed.Count(k=>k==car.Kuid)!=1)throw new InvalidDataException("User consist model is not one authenticated installed original: "+car.Kuid);
    }
    internal void ValidatePreparedModels98(TrainzLab.Assets.SceneAssets assets)
    {
        foreach (var car in Vehicles)
            if (car.LocalModelSha256 is not null && !assets.MatchesPreparedVehicle98(car))
                throw new InvalidDataException("The exact prepared model for this consist is unavailable: " + car.Kuid);
    }

    public NativeUserConsistDefinition89 Capture()
    {Validate();return this with{Vehicles=Array.AsReadOnly(Vehicles.ToArray())};}
}

/// <summary>Separate own-app authoring state, not the installed SurveyorList/catalogue or content epoch.</summary>
public static class UserConsistLibrary89
{
    private sealed record Document(string Schema,NativeUserConsistDefinition89[] Definitions);
    public static IReadOnlyList<NativeUserConsistDefinition89> Load(string path,ReadOnlySpan<byte> modelCatalog)
    {
        if(!File.Exists(path))return Array.Empty<NativeUserConsistDefinition89>();
        if(new FileInfo(path).Length>4*1024*1024)throw new InvalidDataException("User consist library is too large.");
        var document=JsonSerializer.Deserialize<Document>(File.ReadAllBytes(path))??throw new InvalidDataException("Missing user consist library.");
        if(document.Schema!="trainzlab-user-consist-library/1"||document.Definitions is null||document.Definitions.Length>4096||
            document.Definitions.Any(d=>d is null)||document.Definitions.Select(d=>d.Id).Distinct().Count()!=document.Definitions.Length)
            throw new InvalidDataException("Invalid user consist library identities.");
        foreach(var definition in document.Definitions)definition.ValidateModelCatalog(modelCatalog);
        return Array.AsReadOnly(document.Definitions.Select(d=>d.Capture()).ToArray());
    }
    public static void Save(string path,IReadOnlyList<NativeUserConsistDefinition89> definitions,ReadOnlySpan<byte> modelCatalog)
    {
        if(definitions.Count>4096||definitions.Select(d=>d.Id).Distinct().Count()!=definitions.Count)throw new InvalidDataException("Duplicate user consist identity.");
        foreach(var definition in definitions)definition.ValidateModelCatalog(modelCatalog);
        byte[] bytes=JsonSerializer.SerializeToUtf8Bytes(new Document("trainzlab-user-consist-library/1",definitions.Select(d=>d.Capture()).ToArray()),new JsonSerializerOptions{WriteIndented=true});
        if(bytes.Length>4*1024*1024)throw new InvalidDataException("User consist library is too large.");
        string full=Path.GetFullPath(path);Directory.CreateDirectory(Path.GetDirectoryName(full)!);string temporary=full+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{File.WriteAllBytes(temporary,bytes);File.Move(temporary,full,true);}finally{if(File.Exists(temporary))File.Delete(temporary);}
    }
}
