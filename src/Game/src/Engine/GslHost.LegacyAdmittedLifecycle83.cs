namespace TrainzLab.Engine
{
    using System.IO;
    using System.Text.Json;
    using TrainzLab.Assets;

    public sealed partial class GslHost
    {
        internal JsonElement PrepareLegacyAdmittedLifecycle83(
            LegacyVmV2Migration83.Prepared83 source,LegacyVmV2HostProjection83.Projection83 projection,
            TrainSim actualCandidate,SceneAssets actualAssets,SnapshotNativeContinuation actualNative)
        {
            var original=LegacyLifecycleSource83.Read(source.OriginalSnapshotJson);
            // The TRUE field is emitted only after the existing full native,
            // source, identity, clock and signal-owner proof succeeds. A pure
            // metadata test or caller-supplied Boolean is not such a proof.
            _=ProveLegacyNativeBoundary83(source,projection,actualCandidate,actualAssets,actualNative);
            double clock=actualCandidate.FrameTime.Seconds;
            if(!double.IsFinite(clock)||clock<0)throw new InvalidDataException("Actual lifecycle native clock is invalid.");
            var imported=new LegacyMigrationProvenance83("legacy-v2-to-source-csharp83/1",original.MapId,original.OriginalVmSha256,
                LegacyVmData83.LibraryCatalogSha83,original.Identity,original.SourceClock,original.SimClock,clock,true);
            return JsonSerializer.SerializeToElement(new LegacyLifecycleCheckpoint83(imported),
                new JsonSerializerOptions(CompiledCheckpointValues83.Json){PropertyNamingPolicy=JsonNamingPolicy.CamelCase});
        }
    }
}
