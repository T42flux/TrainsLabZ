namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    /// <summary>The actual native Train receiver, including active split clones.
    /// Its existing per-car sound consumer owns clip selection, emitter, voice
    /// and release. No generic duration, profile substitution or player key.</summary>
    public void SoundHornInProcess83(uint managerIdentity)
    {
        if(!IsInProcess83)throw new InvalidOperationException("No direct source Train.SoundHorn receiver.");
        var state=(NativeServiceWorld??throw new InvalidOperationException("No native horn world is bound."))
            .ResolveNativePriorityManager(managerIdentity).ManagerGraph.State;
        var request=NativeTrainHornPulse83.Request(state.PulseRemaining);
        state.Pulse=request.Pulse;state.PulseRemaining=request.Remaining;
    }
}
