namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private ulong inProcessSignalQueryApplied83;

    private NativeInProcessSignalQueryReceipt83.Signal[] InProcessSignalQuerySlots83()
        =>Signals.Select(s=>new NativeInProcessSignalQueryReceipt83.Signal(s.Index,s.Kuid,s.RecordIds.ToArray())).ToArray();

    private NativeInProcessSignalQueryReceipt83.State CaptureInProcessSignalQueryReceipt83()
    {
        var registry=InProcessRegistry83??throw new InvalidOperationException("No direct signal-query route identity is bound.");
        var world=NativeServiceWorld??throw new InvalidOperationException("No physical signal-query world is bound.");
        var journal=world.SignalQueryPublications83;
        var source=world.CaptureSignalQueryRegistry83();
        var saved=new NativeInProcessSignalQueryReceipt83.State(journal is not null,registry.MapId,
            registry.TrackSha256,registry.BindingsSha256,source?.SourceContent,inProcessSignalQueryApplied83,InProcessSignalQuerySlots83());
        NativeInProcessSignalQueryReceipt83.Validate(saved,registry.MapId,registry.TrackSha256,registry.BindingsSha256,
            InProcessSignalQuerySlots83(),journal?.Capture(),source?.Map,source?.SourceContent);
        return saved;
    }

    private void BindInProcessSignalQueryCheckpoint83()
    {
        NativeInProcessSignalQueryReceipt83.State Prepare(NativeInProcessSignalQueryReceipt83.State saved)
        {
            var registry=InProcessRegistry83??throw new InvalidOperationException("No direct signal-query source is bound.");
            if(ActiveSignalQueryRestoreContext83 is{}candidate)
            {
                // The detached candidate owns its publication/registry bounds.
                // Never compare those to the still-live world's older journal.
                NativeSignalQueryTransportValidation83.Validate(candidate.Doc,candidate.Assets);
                NativeInProcessSignalQueryReceipt83.Validate(saved,registry.MapId,registry.TrackSha256,registry.BindingsSha256,
                    InProcessSignalQuerySlots83(),candidate.Doc.SignalQueryTransport83,
                    candidate.Doc.SignalQueryRegistry83?.Map,candidate.Doc.SignalQueryRegistry83?.SourceContent);
            }
            else
            {
                // Explicit host-only restore over this same physical timeline.
                var world=NativeServiceWorld??throw new InvalidOperationException("No current signal-query world is bound.");
                var source=world.CaptureSignalQueryRegistry83();
                NativeInProcessSignalQueryReceipt83.Validate(saved,registry.MapId,registry.TrackSha256,registry.BindingsSha256,
                    InProcessSignalQuerySlots83(),world.SignalQueryPublications83?.Capture(),source?.Map,source?.SourceContent);
            }
            return CompiledCheckpointValues83.Clone(saved);
        }
        BindCheckpointOwner83<NativeInProcessSignalQueryReceipt83.State,NativeInProcessSignalQueryReceipt83.State>(
            "signal-query",NativeInProcessSignalQueryReceipt83.Schema,CaptureInProcessSignalQueryReceipt83,
            Prepare,CaptureInProcessSignalQueryReceipt83,saved=>inProcessSignalQueryApplied83=saved.AppliedSequence);
    }
}
