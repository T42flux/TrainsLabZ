namespace TrainzLab.Engine
{
    using System.IO;
    using System.Text.Json;

    /// <summary>The ledger is a projection of the actual detached native owner,
    /// not source geometry initialized independently of that owner.</summary>
    public static class LegacyActualGraphLedger83
    {
        public static NativeTrackGraphCheckpoint83.Ledger PrepareActualDocument(SessionSnapshotDoc actualCandidate)
        {
            var native=actualCandidate.Native??throw new InvalidDataException("Actual detached native graph owner is required.");
            var saved=NativeTrackGraphCheckpoint83.Capture(native.World.TrackGraph);
            NativeTrackGraphCheckpoint83.Validate(saved,native.World.TrackGraph);
            return saved;
        }
        public static JsonElement PrepareRequiredLegacyGraph(string exactOriginalSnapshotJson,SessionSnapshotDoc actualCandidate)
        {
            _=LegacyLifecycleSource83.Read(exactOriginalSnapshotJson);
            var native=actualCandidate.Native??throw new InvalidDataException("Actual legacy native graph is required.");
            if(native.PhysicalContacts?.Registry?.Version!=1||native.World.TrackGraph is null)
                throw new InvalidDataException("Actual legacy source graph must first be admitted at population1.");
            return JsonSerializer.SerializeToElement(PrepareActualDocument(actualCandidate),
                new JsonSerializerOptions(CompiledCheckpointValues83.Json){PropertyNamingPolicy=JsonNamingPolicy.CamelCase});
        }
    }
}
