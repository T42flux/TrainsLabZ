using OpenTK.Mathematics;
using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void BuildCommandModalReviewScenario()
    {
        void Step(string name, Action? run=null, Func<bool>? done=null, int max=900)
            => _shellSteps.Enqueue(new ShellStep{Name=name,Run=run,Done=done,MaxFrames=max});
        Step("load modal ownership world",()=>BeginShellLoad(_shellMenu!.Sessions("british-midlands").Single(s=>s.AuthoredProfileId=="447264-100011")));
        Step("wait for modal world",null,()=>_shellState==ShellStateKind.Driver,4800);
        Step("wait for original DriverSetup before opening driver commands",null,()=>
        {
            if(_gslHost is not{Available:true})return false;
            if(_gslHost.IsInProcess83)
            {
                if(_gslHost.CurrentSession is not{}profile||_gslHost.DirectSessionRuntime83 is not{}runtime||
                   !runtime.Sessions.TryGetValue(profile.Id,out var session))return false;
                var setup=session.Rules.Values.Where(r=>r.ClassName=="DriverSetupRule").ToArray();
                return setup.Length==1&&setup[0].State==CompiledSessionRuleState83.Ended;
            }
            using var state=JsonDocument.Parse(_gslHost.CaptureSessionRuntime());
            var rows=state.RootElement.GetProperty("ruleStates").EnumerateArray().Where(r=>r.GetProperty("className").GetString()=="DriverSetupRule").ToArray();
            return rows.Length==1&&(rows[0].GetProperty("fields").GetProperty("stateFlags").GetInt32()&2)!=0;
        });
        Step("select actual source assigned driver for modal input checks",()=>
        {
            var train=_sim!.Trains.First(t=>!t.Consumed&&t.Driver is{SourceVmOwned:true}&&t.Vehicles.Any(v=>v.Spec.OriginalDccDisabledByte==0));
            SelectActiveTrain(train.ConsistIndex,train.Driver!.VehicleKey);
        });
        Step("command menu owns controls and cancels an existing DCC drag",()=>
        {
            SetDriverDcc(0);OpenDriverCommandMenu();_driverDccDragging=true;
            float before=_driverDcc;UpdateNativeDriverControls();
            RecordShellCheck("command popup blocks keyboard and camera/world input",
                DriverUiOwnsInput&&DriverKeyboardBlocked&&_driverCommandMenuOpen,null);
            RecordShellCheck("opening popup cancels old DCC drag without control write",
                !_driverDccDragging&&_driverDcc==before,null);
        });
        Step("outside click dismisses popup without world activation",()=>
        {
            int publications=_nativeSession!.Junctions!.BranchPublications;
            _shellClickConsumed=false;_uiPressedControl=null;
            HandleUiPointer(new Vector2(ShellUiW*.6f,ShellUiH*.5f),true,true);
            HandleUiPointer(new Vector2(ShellUiW*.6f,ShellUiH*.5f),false,false);
            RecordShellCheck("outside dismissal consumes pointer without changing point or throttle",
                !_driverCommandMenuOpen&&_shellClickConsumed&&_uiPressedControl is null&&
                _nativeSession.Junctions.BranchPublications==publications&&_driverDcc==0,null);
        });
        Step("Escape dismisses commands before pausing",()=>
        {
            OpenDriverCommandMenu();ShellHandleEscape();
            RecordShellCheck("Escape closes commands while Driver remains active",
                !_driverCommandMenuOpen&&_shellState==ShellStateKind.Driver,null);
        });
        Step("command popup replaces an older dropdown",()=>
        {
            _driverMenuOpen=true;OpenDriverCommandMenu();
            RecordShellCheck("command popup cannot stack with toolbar dropdowns",
                _driverCommandMenuOpen&&!_driverMenuOpen&&!_driverCameraOpen&&!_driverToolsOpen,null);
        });
        Step("route exit clears command ownership",()=>
        {
            SetShellState(ShellStateKind.MainMenu,"command-modal-review");
            RecordShellCheck("route exit clears popup, marker and input ownership",
                !_driverCommandMenuOpen&&!DecoupleModeActive&&!DriverUiOwnsInput,null);
        });
    }
}
