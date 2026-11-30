using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private TrainSim? scenarioWorld83;
    private GslHost? scenarioHost83;
    private NativeWorldDriverView? scenarioView83;
    private NativeSourceScenarioQuitResult83? scenarioQuitResult83;

    private SourceScenarioLifecycle83Coordinator? BindSourceScenarioLifecycle83()
    {
        if(_sim is not{}world||_gslHost is not{}host)return null;
        var view=world.WorldDriverView;
        if(!ReferenceEquals(scenarioWorld83,world)||!ReferenceEquals(scenarioHost83,host)||!ReferenceEquals(scenarioView83,view))
        {
            ResetSourceScenarioLifecycle83();
            scenarioWorld83=world;scenarioHost83=host;scenarioView83=view;
            view.ScenarioLifecycle83.ResetTransportContext();
            // Cold validation has committed, but native composition can submit
            // requests before the first ordinary ProcessGsl. Restore only the
            // acknowledged HUD words here; Quit still waits for the actual
            // restored permission/DriverView consumer after composition.
            if(host.ScenarioLifecycle83State?.NativeOverlay is{}native)
                view.ScenarioLifecycle83.Overlay.RestoreWords(native.Words);
            host.BeforeScenarioLifecycle83SourceRequest=()=>
            {
                if(!ReferenceEquals(_sim,world)||!ReferenceEquals(_gslHost,host)||
                   !ReferenceEquals(world.WorldDriverView,view))
                    throw new InvalidOperationException("The source lifecycle HUD owner has been replaced.");
                view.ScenarioLifecycle83.CaptureBeforeSourceRequest(host);
            };
        }
        return view.ScenarioLifecycle83;
    }

    private void ProcessSourceScenarioLifecycle83()
    {
        if(BindSourceScenarioLifecycle83()is not{}owner||scenarioHost83 is not{}host||
           scenarioWorld83 is not{}world||scenarioView83 is not{}view)return;
        owner.AcceptCommittedSource(host,effect=>
        {
            var graph=world.SourceTrackGraph??throw new InvalidOperationException("Scenario Quit has no current world graph.");
            var permission=world.ScenarioLifecycle83Permission;
            var result=NativeSourceScenarioQuit83.ReceiveCommittedSource(effect,graph.WorldIdentity,
                permission.Active,permission.Unrestricted,view.Present?view.RequestScenarioClose83:null);
            // These are authoritative once-only receiver dispositions. An
            // authorization refusal is delivered, but is never called a close.
            scenarioQuitResult83=result;
            if(result is not(NativeSourceScenarioQuitResult83.CloseRequested or
                NativeSourceScenarioQuitResult83.AuthorizationRefused or NativeSourceScenarioQuitResult83.NoDriverView))
                throw new InvalidDataException("Unexpected due source Quit disposition.");
            _shellConsumerLog.Add("source Scenario/Quit: "+result);
        });
        ObserveScenarioLifecycleAcceptanceClose83();
    }

    private void AdvanceSourceScenarioGraphics83(float elapsed)
    {
        if(_shellState is not(ShellStateKind.Driver or ShellStateKind.Paused)||
           _scene is null||ClientSize.X<=0||ClientSize.Y<=0)return;
        ProcessSourceScenarioLifecycle83();
        _compiledFadeOverlay83.AdvanceNativeUiDelta(NativeSourceScenarioOverlay83.CapNativeEngineElapsed(elapsed));
        if(scenarioView83 is{Present:true}view&&scenarioHost83 is{}host)
        {
            view.ScenarioLifecycle83.AdvanceNativeEngineFrame(elapsed);
            view.ScenarioLifecycle83.CaptureBeforeSourceRequest(host);
        }
    }

    private void DrawSourceScenarioOverlay83(float width,float height)
    {
        if(scenarioView83 is{Present:true}view&&ReferenceEquals(scenarioWorld83,_sim)&&
           view.ScenarioLifecycle83.Overlay is{NativePaintVisible:true}overlay)
            _ui!.Rect(0,0,width,height,new Vector4(overlay.Red,overlay.Green,overlay.Blue,overlay.Alpha));
    }

    private void CommitSourceScenarioClose83()
    {
        if(scenarioView83 is not{ScenarioCloseRequested83:true}||!ReferenceEquals(scenarioWorld83,_sim)||
           !ReferenceEquals(scenarioHost83,_gslHost)||_shellState is not(ShellStateKind.Driver or ShellStateKind.Paused))return;
        // Safe outer UI boundary: never dispose the world during native/VM dispatch.
        ReturnToMenu();
    }

    private void RefuseSaveDuringSourceScenarioClose83()
    {
        if(_sim?.WorldDriverView.ScenarioCloseRequested83==true)
            throw new InvalidOperationException("This completed session is closing.");
    }

    private void ResetSourceScenarioLifecycle83()
    {
        if(scenarioHost83 is{}host)host.BeforeScenarioLifecycle83SourceRequest=null;
        scenarioWorld83=null;scenarioHost83=null;scenarioView83=null;scenarioQuitResult83=null;
    }
}
