namespace TrainzLab.Engine;

// The owning DriverView/window injects its real lyrDriverHUD overlay instance
// and native quit receiver. This bridge does not choose a menu destination,
// open a save dialog, synthesize a completion marker or add another delay.
public sealed class SourceScenarioLifecycle83Coordinator(NativeSourceScenarioOverlay83 overlay)
{
    private string? context;
    public NativeSourceScenarioOverlay83 Overlay {get;}=overlay;

    public void ResetTransportContext()=>context=null;

    public void AcceptCommittedSource(GslHost host,Action<SourceScenarioEffect83> consumeDueNativeQuit)
    {
        if(host.ScenarioLifecycle83State is not{}state)return;
        if(context!=state.Context)
        {
            // Acknowledged native graphics fields are the cold authority.
            // The VM publication clock is never used to rewind a fade.
            if(state.NativeOverlay is{}native)Overlay.RestoreWords(native.Words);
            context=state.Context;
        }
        foreach(var effect in state.Effects)
        {
            if(effect.Seq<=host.ScenarioLifecycle83Applied)continue;
            if(effect.Seq!=host.ScenarioLifecycle83Applied+1)
                throw new InvalidDataException("Source lifecycle consumer has an effect gap.");
            if(effect.Kind=="overlay")
            {
                var command=effect.Overlay??throw new InvalidDataException("Source overlay command is absent.");
                var v=command.Values;Overlay.Set(v[0],v[1],v[2],v[3],v[4]);
            }
            else if(effect.Kind=="quit")consumeDueNativeQuit(effect);
            else throw new InvalidDataException("Unknown source lifecycle consumer operation.");
            host.SetScenarioLifecycle83NativeOverlayWords(Overlay.CaptureWords());
            host.AcknowledgeScenarioLifecycle83(effect.Seq);
        }
        host.SetScenarioLifecycle83NativeOverlayWords(Overlay.CaptureWords());
    }

    // Invoke once from the actual native/UI frame owner, including paused
    // graphics frames. Source VM/physics dt and zero pumps are separate clocks.
    public void AdvanceNativeEngineFrame(float actualEngineElapsed)=>
        Overlay.AdvanceNativeUiDelta(NativeSourceScenarioOverlay83.CapNativeEngineElapsed(actualEngineElapsed));

    // Capture again before an ordinary full save so the last graphics update
    // is mirrored with its actual applied sequence in the VM checkpoint.
    public void CaptureBeforeSourceRequest(GslHost host)=>
        host.SetScenarioLifecycle83NativeOverlayWords(Overlay.CaptureWords());
}
