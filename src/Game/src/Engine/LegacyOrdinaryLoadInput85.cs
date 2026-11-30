using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>Ordinary loader intake authority. This is not a native admission
/// receipt and cannot authorize publication or replace missing participants.</summary>
internal sealed class LegacyOrdinaryLoadInput85
{
    internal LegacyVmV2SeedRecipe83.State83 Archive { get; }
    private LegacyOrdinaryLoadInput85(LegacyVmV2SeedRecipe83.State83 archive) => Archive=archive;

    internal static LegacyOrdinaryLoadInput85? Read(string savePath,string assetsDir,SessionSnapshotDoc document)
    {
        if(document.VmStatics is null)return null;
        using var vm=JsonDocument.Parse(document.VmStatics);
        if(!vm.RootElement.TryGetProperty("schema",out var schema)||schema.GetString()!="gsl-vm-statics/v2")return null;
        string original=File.ReadAllText(savePath);
        var archive=LegacyMigrationResources86.ReadArchive(original);
        LegacyVmV2SeedRecipe83.Validate(archive);
        using var outer=JsonDocument.Parse(original);
        if(outer.RootElement.GetProperty("vmStatics").GetString()!=document.VmStatics||
            BitConverter.DoubleToInt64Bits(outer.RootElement.GetProperty("simClock").GetDouble())!=BitConverter.DoubleToInt64Bits(document.SimClock))
            throw new InvalidDataException("Ordinary legacy input changed after snapshot decoding.");
        if(document.Native is null)throw new InvalidDataException("Original legacy input requires its real native continuation.");
        var json=new JsonSerializerOptions(CompiledCheckpointValues83.Json){PropertyNamingPolicy=JsonNamingPolicy.CamelCase};
        LegacyNativeBoundaryValidation83.Validate(outer.RootElement.GetProperty("native").GetRawText(),JsonSerializer.Serialize(document.Native,json));
        return new(archive);
    }

    internal void ValidateDetachedDocument(SessionSnapshotDoc actualDocument)
    {
        // This verifies all101 historical products owners/94queues/38nonzero.
        // The ordinary application restorer remains the sole inventory writer.
        _=LegacySavedProducts83.Prepare(Archive.OriginalSnapshotJson,actualDocument);
    }
}
