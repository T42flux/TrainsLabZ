using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Current metadata identity is separate from original resource/policy
/// fingerprints. Missing prepared documents refuse; never fall back to originals
/// once a scene has adopted a complete native remaining-domain source.</summary>
public static class NativeEffectiveMetadata93
{
    public static string DirectoryFor(SceneAssets assets)=>Path.Combine(assets.AssetsDir,"maps",assets.MapId);
    public static NativeRemainingScenePlan93 Require(SceneAssets assets)
    {
        var plan=assets.NativeRemainingPlan93??throw new InvalidOperationException("Current native metadata has no adopted source plan.");
        if(plan.Source.Fingerprint!=plan.Scenery.SourceFingerprint||assets.AuthoredRoute?.Sha256!=NativeDomainBytes93.Hash(plan.Source.CombinedTrack))throw new InvalidDataException("Current metadata and actual native route belong to different source generations.");
        return plan;
    }
    public static byte[] Read(SceneAssets? assets,string directory,string file)
    {
        if(assets?.NativeRemainingPlan93 is null)return File.ReadAllBytes(Path.Combine(directory,file));
        if(!string.Equals(Path.GetFullPath(directory),Path.GetFullPath(DirectoryFor(assets)),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Current metadata reader borrowed another map directory.");
        var plan=Require(assets);byte[] bytes=assets.ReadEditedNativeDocument93(file);
        if(!plan.Scenery.DocumentHashes.TryGetValue(file,out var expected)||NativeDomainBytes93.Hash(bytes)!=expected)throw new InvalidDataException("Current native metadata differs from its prepared document identity: "+file);
        return bytes;
    }
}
