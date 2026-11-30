namespace TrainzLab.Engine
{
    using System;
    using System.IO;
    using System.Linq;
    using System.Text.Json;
    using TrainzLab.Assets;

    public sealed partial class GslHost
    {
        internal JsonElement PrepareLegacyDetachedQueryReceipt83(SessionSnapshotDoc actualCandidate,SceneAssets actualAssets)
        {
            var registry=InProcessRegistry83??throw new InvalidOperationException("Actual immutable query-source registry is not bound.");
            // The ordinary native validator owns targets, source-content hashes,
            // publications and registry lifetime. No data Capture is used here.
            NativeSignalQueryTransportValidation83.Validate(actualCandidate,actualAssets);
            var slots=Signals.Select(s=>new NativeInProcessSignalQueryReceipt83.Signal(s.Index,s.Kuid,s.RecordIds.ToArray())).ToArray();
            var receipt=LegacyQueryReceiptAdapter83.PrepareActualDetachedDocument(actualCandidate,registry.MapId,registry.TrackSha256,registry.BindingsSha256,slots);
            return JsonSerializer.SerializeToElement(receipt,new JsonSerializerOptions{PropertyNamingPolicy=JsonNamingPolicy.CamelCase});
        }
    }
}
