using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed partial class TrainSim
{
    // The actual detached controller bound by BindSourceJunctionScripts, NOT
    // Network.JunctionController (which still belongs to the old live world).
    internal NativeJunctionController LegacyAdmissionJunctionController87=>originalPlayerJunctionEvents83
        ??throw new InvalidOperationException("Actual detached source Junction controller is absent.");
}

internal static class LegacyGraphIdentityAdmission87
{
    private static readonly JsonSerializerOptions Json=new(CompiledCheckpointValues83.Json){PropertyNamingPolicy=JsonNamingPolicy.CamelCase};
    internal static LegacyGraphIdentityDelta87.Receipt Validate(string exactOriginal,TrainSim actualCandidate,
        SceneAssets actualAssets,SnapshotNativeContinuation actualNative,LegacyGraphIdentityDelta87.Stage stage)
    {
        if(Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(exactOriginal))).ToLowerInvariant()!=LegacySavedProducts83.OriginalSha256||
            actualAssets.MapId!="usa-city-and-country"||actualCandidate.SourceMapTargetRegistryVersion83!=1||actualNative.PhysicalContacts?.Registry?.Version!=1)
            throw new InvalidDataException("Unreviewed legacy source identity admission; no general ceiling extension is authorized.");
        var graph=actualCandidate.SourceTrackGraph??throw new InvalidDataException("Actual detached graph owner is absent.");
        var pool=actualCandidate.IdentityPool??throw new InvalidDataException("Actual detached allocator is absent.");
        string map=Path.Combine(actualAssets.AssetsDir,"maps",actualAssets.MapId);
        // Independent canonical provider join through the real detached point
        // owner. This does not step, initialize a router, allocate or look at the
        // still-live Window host/network selection.
        var source=NativeJunctionScriptSources.Load(map,actualCandidate.LegacyAdmissionJunctionController87);
        var actors=new List<LegacyGraphIdentityDelta87.MapActor>();
        if(stage==LegacyGraphIdentityDelta87.Stage.SourceOwnersAttached)
        {
            var industry=actualCandidate.IndustrySource83??throw new InvalidDataException("Actual source industry metadata is absent.");
            if(industry.SourceSha256!=LegacyGraphIdentityDelta87.IndustrySha256||industry.Industries.Count!=2||
                actualCandidate.PortalSource83?.Industries.Count!=0)
                throw new InvalidDataException("NEW source actor allocation needs its exact two original DNIm definitions and empty Portal set.");
            var physical=actualCandidate.MapObjectIdentities??throw new InvalidDataException("Actual scene identity ledger is absent.");
            foreach(var owner in industry.Industries)
            {
                string key=owner.RecordOffset.ToString(System.Globalization.CultureInfo.InvariantCulture);
                if(!physical.Live.TryGetValue(key,out var entry)||entry.NativeClass!="MOIndustry"||entry.Pose!=owner.Position)
                    throw new InvalidDataException("New identity has no actual source-owned native DNIm map object.");
                actors.Add(new(key,owner.Kuid,owner.ClassName,owner.Position,entry.NativeId));
            }
        }
        using var original=JsonDocument.Parse(exactOriginal);
        if(original.RootElement.GetProperty("identityCeiling").GetUInt32()!=LegacyGraphIdentityDelta87.OriginalCeiling)
            throw new InvalidDataException("Original outer identity reservations differ.");
        return LegacyGraphIdentityDelta87.Validate(original.RootElement.GetProperty("native").GetRawText(),
            JsonSerializer.Serialize(actualNative,Json),graph.Capture(),source.Definitions,source.SourceHashes,actors,pool.Ceiling,stage);
    }
}
