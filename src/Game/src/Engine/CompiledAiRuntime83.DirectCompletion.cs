namespace TrainzLab.Engine;

public sealed partial class CompiledAiRuntime83
{
    /// <summary>Retire a physically aborted sub-schedule without target success.
    /// The original driver can reissue after Schedule/Complete is delivered.</summary>
    internal void ObserveDirectScheduleAbort83(ulong request,string reason)
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        var instance=instances.SingleOrDefault(i=>i.Request.Id==request)
            ??throw new InvalidDataException("Schedule abort has no submitted AI request.");
        if(instance.State==CompiledAiState83.Reached)throw new InvalidDataException("Successful target cannot be changed to an aborted schedule.");
        CancelWait(instance,"source schedule aborted: "+reason);
        instance.State=CompiledAiState83.Released;instance.FailureDetail=reason;
    }

    /// <summary>The direct domain owner calls this only after consuming the
    /// terminal target's actual native ReachedTarget packet or requested vehicle's
    /// real Coupled packet plus canonical joined membership. This is not a tick,
    /// path shortcut, elapsed timeout, fitted-distance test or synthetic event.</summary>
    internal void ObserveDirectTargetCompletion83(ulong request)
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        var instance=instances.SingleOrDefault(i=>i.Request.Id==request)
            ??throw new InvalidDataException("Native target completion has no submitted AI request.");
        if(instance.State==CompiledAiState83.Reached)return;
        if(instance.State is CompiledAiState83.Faulted or CompiledAiState83.Released or CompiledAiState83.Idle)
            throw new InvalidDataException("Native target completion cannot revive a retired/refused AI request.");
        CancelWait(instance,"terminal native target delivery");instance.State=CompiledAiState83.Reached;reachedCount++;
    }
}
