namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private void BindInProcessTrackGraphCheckpoint83()
    {
        NativeTrackGraphCheckpoint83.Ledger Capture()=>NativeTrackGraphCheckpoint83.Capture(NativeServiceWorld?.SourceTrackGraph?.Capture());
        BindCheckpointOwner83<NativeTrackGraphCheckpoint83.Ledger,NativeTrackGraphCheckpoint83.Ledger>(
            "native-track-graph",NativeTrackGraphCheckpoint83.Schema,Capture,saved=>
            {
                var candidate=ActiveSignalQueryRestoreContext83 is{}context?
                    context.Doc.Native?.World.TrackGraph:NativeServiceWorld?.SourceTrackGraph?.Capture();
                NativeTrackGraphCheckpoint83.Validate(saved,candidate);return saved;
            },Capture,_=>{});
    }
}
