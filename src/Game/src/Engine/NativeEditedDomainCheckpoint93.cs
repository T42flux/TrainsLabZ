namespace TrainzLab.Engine;

public sealed record NativeEditedDomainCheckpoint93(string Schema,string NativeFingerprint,string VehicleSourceSha256,string LayerFingerprint,Dictionary<string,string> NativeMembers,Dictionary<string,string> EffectiveDocuments)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool FreshDwarfSignals98 { get; init; }

    public static NativeEditedDomainCheckpoint93 Capture(NativeRemainingScenePlan93 actual)
    {
        return new("native-edited-domain-checkpoint/1",actual.Source.Fingerprint,actual.Vehicles.SourceSha256,
            actual.Source.Layers.Fingerprint,actual.Source.Hashes.ToDictionary(p=>p.Key,p=>p.Value,StringComparer.Ordinal),
            actual.Scenery.DocumentHashes.ToDictionary(p=>p.Key,p=>p.Value,StringComparer.Ordinal))
        {
#if TRAINZLAB_SURVEYOR_90S1
            FreshDwarfSignals98 = actual.Scenery.FreshDwarfSignalAliases98.Count > 0
#endif
        };
    }
    public void RequireReconstructed(NativeRemainingScenePlan93 actual)
    {
        if(Schema!="native-edited-domain-checkpoint/1"||NativeFingerprint!=actual.Source.Fingerprint||VehicleSourceSha256!=actual.Vehicles.SourceSha256||LayerFingerprint!=actual.Source.Layers.Fingerprint||NativeMembers is null||EffectiveDocuments is null||!Same(NativeMembers,actual.Source.Hashes)||!Same(EffectiveDocuments,actual.Scenery.DocumentHashes))throw new InvalidDataException("Saved native editing contribution does not match the complete reconstructed source/metadata/layer/vehicle generation.");
    }
    private static bool Same(IReadOnlyDictionary<string,string> a,IReadOnlyDictionary<string,string> b)=>a.Count==b.Count&&a.All(p=>b.TryGetValue(p.Key,out var hash)&&hash==p.Value);
}
