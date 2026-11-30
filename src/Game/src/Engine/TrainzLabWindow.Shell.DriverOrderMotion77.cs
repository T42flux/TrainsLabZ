using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void BuildDriverOrderMotion77Scenario()
    {
        void Step(string label,Action? run=null,Func<bool>? done=null,int max=900)
            =>_shellSteps.Enqueue(new(){Name=label,Run=run,Done=done,MaxFrames=max});
        void Wait(){int start=0;Step("wait for actual strip paint",()=>start=_shellFrame,()=>_shellFrame-start>=2);}
        void Check(string label,bool ok,string? detail=null)=>RecordShellCheck(label,ok,detail);
        void Click(string id)
        {
            LayoutShellControls();var c=_shellControls.Single(c=>c.Id==id);
            _uiFixturePointer=new(c.X+c.W/2,c.Y+c.H/2);_uiFixtureDown=true;
            HandleUiPointer(UiPointer,true,true);_uiFixtureDown=false;HandleUiPointer(UiPointer,false,false);
            _uiFixturePointer=new(-10,-10);
        }
        bool HitsAgree()=>_driverOrderDrawnChips.Count>0&&_driverOrderDrawnChips.All(p=>
        {
            var c=_shellControls.FirstOrDefault(c=>c.Id=="hud-queue-command-"+p.Key);
            float left=MathF.Max(p.Value.X,_driverOrdersViewportX);
            float right=MathF.Min(p.Value.X+p.Value.Width,_driverOrdersViewportX+_driverOrdersViewportW);
            return c is not null&&MathF.Abs(c.X-left)<.001f&&MathF.Abs(c.W-(right-left))<.001f;
        });
        double pausedClock=0;int selectedTrain=0,requests=0;float maximum=0,heldStart=0;
        Step("load normal command strip route",()=>BeginShellLoad(_shellMenu!.Sessions("outback-australia").First()));
        Step("wait for actual command strip",done:()=>_shellState==ShellStateKind.Driver,max:4800);
        Step("wait for original command-strip DriverSetup before overflow fixture",done:()=>
        {
            if(_gslHost is not{Available:true})return false;
            using var state=System.Text.Json.JsonDocument.Parse(_gslHost.CaptureSessionRuntime());
            var rows=state.RootElement.GetProperty("ruleStates").EnumerateArray().Where(r=>r.GetProperty("className").GetString()=="DriverSetupRule").ToArray();
            return rows.Length==1&&(rows[0].GetProperty("fields").GetProperty("stateFlags").GetInt32()&2)!=0;
        },max:4800);
        Step("create explicit overflow through existing driver/queue consumers",()=>
        {
            _shellFocus=true;_shellSettings.AutoPauseOnFocusLoss=false;PauseShell("order motion77");
            CloseDriverToolbarMenus();CloseQuickDrive();CloseDriverCommandMenu();
            SetDriverOrdersFixture(Array.Empty<string>());
            if(ActiveShellTrain()!.Driver is null)
                AssignDriver(_driverCatalog.First(d=>!_sim!.Trains.Any(t=>t.Driver?.Kuid==d.Kuid)));
            if(ActiveShellTrain()?.Driver is {} driver)
                for(int i=0;i<24&&DriverOrderItems().Count<24;i++)MutateDriverQueue(driver,"wait");
            LayoutShellControls();pausedClock=_clock;selectedTrain=_consistIndex;
            maximum=DriverOrdersMaxScroll(_driverOrdersViewportW)/DriverDp;
            Check("overflow fixture uses existing assignment and queue consumers",DriverOrderItems().Count>=24&&maximum>64,
                "Explicit UI overflow fixture via AssignDriver/MutateDriverQueue, not an original authored-session queue or autonomous schedule acceptance.");
        });Wait();
        Step("publish genuine driver alert through actual native owner",()=>
        {
            var driver=ActiveShellTrain()!.Driver!;
            _sim!.NativeDrivers.Apply("alert",System.Text.Json.JsonSerializer.SerializeToElement(new{driver=driver.IdentityKey,alert=true}));
        });Wait();
        Step("verify actual driver alert painter",()=>
        {
            var driver=ActiveShellTrain()!.Driver!;
            Check("native driver alert publication reaches its source HUD sprite and rectangle",driver.AlertIcon&&_driverAlertDrawnIdentity==driver.IdentityKey&&
                _driverAlertDrawnRect is {} rect&&rect.X==0&&rect.Y==ShellUiH-82*DriverDp&&rect.W==66*DriverDp&&rect.H==66*DriverDp,
                "Actual NativeDrivers.Apply alert publication/painter; original SetAlertIcon source leaf is proven separately. No tap-oval/blink or new raster acceptance.");
            _sim!.NativeDrivers.Apply("alert",System.Text.Json.JsonSerializer.SerializeToElement(new{driver=driver.IdentityKey,alert=false}));
        });Wait();
        Step("verify actual driver alert clears",()=>Check("native driver alert clear removes only its own overlay",!ActiveShellTrain()!.Driver!.AlertIcon&&_driverAlertDrawnIdentity is null&&_driverAlertDrawnRect is null));
        Step("request one real right-arrow step",()=>
        {
            _driverOrderMotionReplay.Clear();_driverOrderMotionReplayEnabled=true;
            LayoutShellControls();var c=_shellControls.Single(c=>c.Id=="hud-orders-right");
            _uiFixturePointer=new(c.X+c.W/2,c.Y+c.H/2);_uiFixtureDown=true;
            requests=_driverOrderMotionRequestSerial;HandleUiPointer(UiPointer,true,true);
            Check("arrow press requests source64 before release without instant position jump",_driverOrderMotion.Offset==0&&_driverOrderMotion.Residual==64&&
                _driverOrderMotionRequestSerial==requests+1&&_uiPressedControl==c.Id&&_uiPressActivatedControl==c.Id);
            _uiFixtureDown=false;HandleUiPointer(UiPointer,false,false);_uiFixturePointer=new(-10,-10);
            Check("arrow release does not dispatch a second request",_driverOrderMotionRequestSerial==requests+1&&_uiPressActivatedControl is null);
        });
        Step("observe moving strip and choose its moving hit",done:()=>
        {
            if(_driverOrderMotion.Offset<=0||_driverOrderMotion.Offset>=64||_driverOrderMotion.Residual<=0||!HitsAgree())return false;
            Check("physical pause retains actual command-strip UI motion",_clock==pausedClock&&_consistIndex==selectedTrain&&DriverHudVisible);
            Check("moving command hit rectangles use the actual painted pose",HitsAgree());
            float offset=_driverOrderMotion.Offset,residual=_driverOrderMotion.Residual;int frame=_driverOrderMotionFrame,replay=_driverOrderMotionReplay.Count;
            string dir=_options.ShellCaptureDir??throw new InvalidOperationException("Capture directory required");
            CaptureShellReferenceFrame(Path.Combine(dir,"order-scroll-partial.png"),3020,1440,()=>
            {
                _renderer!.ApplyEnvironment(EnvironmentPalette.Sample(_environment.TimeOfDayHours));
                BuildLampDraws();_renderer.Draw(_scene!,_camera!,3020f/1440,_wireframe,_debugFlat,_lampDraws);
            },()=>DrawNativeDriverHud(3020,1440));
            Check("reference FBO cannot advance source strip motion",_driverOrderMotion.Offset==offset&&_driverOrderMotion.Residual==residual&&_driverOrderMotionFrame==frame&&_driverOrderMotionReplay.Count==replay);
            // The FBO only observes. Click synchronously before another actual
            // paint, using current-scale layout at the same committed offset.
            LayoutShellControls();var row=_shellControls.Where(c=>c.Id.StartsWith("hud-queue-marker-")).OrderBy(c=>c.X).Skip(1).First();
            int index=int.Parse(row.Id["hud-queue-marker-".Length..]);
            Check("command click occurs while native residual is still positive",_driverOrderMotion.Offset>0&&_driverOrderMotion.Offset<64&&_driverOrderMotion.Residual>0);
            Click(row.Id);
            Check("moving insertion marker selects its actual queue index without closing strip",_driverCommandMenuOpen&&_driverCommandEditIndex==index&&DriverHudVisible);
            CloseDriverCommandMenu();return true;
        });
        Step("wait for source one-step residual to drain",done:()=>_driverOrderMotion.Residual==0);
        Step("verify settled one-step endpoint",()=>
        {
            Check("one-step source residual drains with exact pixel publication",_driverOrderMotion.Residual==0&&_driverOrderMotion.Offset>0&&_driverOrdersScroll==_driverOrderMotion.Offset*DriverDp,
                "Actual UI deltas are recorded for unchanged-original ARM replay. Float32 native travel does not universally accumulate to bit-exact mathematical64; no snapping or tolerance.");
            Check("settled command hits retain source queue identity",HitsAgree()&&_consistIndex==selectedTrain);
        });
        Step("hold the actual right arrow",()=>
        {
            LayoutShellControls();var c=_shellControls.Single(c=>c.Id=="hud-orders-right");
            _uiFixturePointer=new(c.X+c.W/2,c.Y+c.H/2);_uiFixtureDown=true;
            heldStart=_driverOrderMotion.Offset;requests=_driverOrderMotionRequestSerial;
            HandleUiPointer(UiPointer,true,true);
            Check("held-arrow begins with one native press and keeps the strip owner",_driverOrderMotionRequestSerial==requests+1&&_driverOrderMotion.Offset==heldStart&&_driverOrderMotion.Residual==64&&DriverHudVisible);
        });
        Step("observe real held-paint requests",done:()=>_driverOrderMotion.Offset>heldStart+64&&_driverOrderMotionRequestSerial>requests+1);
        Step("verify held source requests and move outside",()=>
        {
            Check("same enabled held arrow repeats through actual paints",UiPointerDown&&_uiPressedControl=="hud-orders-right"&&_driverOrderMotionRequestSerial>requests+1&&_clock==pausedClock&&DriverHudVisible,
                "Whole6656c0 request semantics with explicit PC held/paint cadence adapter; original Android producer remains unverified.");
            _uiFixturePointer=new(-10,-10);HandleUiPointer(UiPointer,false,true);requests=_driverOrderMotionRequestSerial;
        });Wait();
        Step("verify outside held pointer cannot request again",()=>
        {
            Check("outside held pointer stops new arrow requests",_driverOrderMotionRequestSerial==requests&&DriverHudVisible);
            _uiFixtureDown=false;HandleUiPointer(UiPointer,false,false);
            Check("outside release cancels held ownership without a click",_driverOrderMotionRequestSerial==requests&&_uiPressedControl is null&&_uiPressActivatedControl is null);
        });Wait();
        Step("verify released arrow remains inactive",()=>Check("released arrow never synthesizes later requests",_driverOrderMotionRequestSerial==requests));
        Step("drain final held residual",done:()=>_driverOrderMotion.Residual==0);
        Step("repeat real right-arrow requests to current viewport bound",done:()=>
        {
            if(_driverOrderMotion.Offset==maximum&&_driverOrderMotion.Residual==0)return true;
            Click("hud-orders-right");return false;
        },max:6000);
        Step("verify exact right bound",()=>
        {
            Check("source motion clamps at existing viewport content end",_driverOrderMotion.Offset==maximum&&_driverOrderMotion.Residual==0&&DriverHudVisible);
            Click("hud-orders-right");
        });
        Step("wait for extra request to drain at right bound",done:()=>_driverOrderMotion.Residual==0);
        Step("verify extra request cannot move beyond right bound",()=>Check("right-bound request preserves position and strip owner",_driverOrderMotion.Offset==maximum&&_consistIndex==selectedTrain));
        Step("repeat real left-arrow requests to home",done:()=>
        {
            if(_driverOrderMotion.Offset==0&&_driverOrderMotion.Residual==0)return true;
            Click("hud-orders");return false;
        },max:6000);
        Step("verify source home bound",()=>Check("left motion returns exactly to zero with fixed strip",_driverOrderMotion.Offset==0&&_driverOrderMotion.Residual==0&&DriverHudVisible));
        Step("clear queue through actual owner",()=>
        {
            if(ActiveShellTrain()?.Driver is {} driver)MutateDriverQueue(driver,"clear");
        });Wait();
        Step("test empty queue arrow",()=>
        {
            Click("hud-orders-right");
            Check("empty queue cancels residual and leaves strip at zero",DriverOrderItems().Count==0&&_driverOrderMotion.Offset==0&&_driverOrderMotion.Residual==0);
            _driverOrderMotionReplayEnabled=false;
            string dir=_options.ShellCaptureDir??throw new InvalidOperationException("Capture directory required");
            File.WriteAllText(Path.Combine(dir,"order-scroll-native-replay-input.json"),System.Text.Json.JsonSerializer.Serialize(new{
                qualification="Actual PC input/paint native-unit scalars. Original662188/6641b8 replay accepts press/travel exactly; current viewport bounds and owner resets remain declared adapters. No Android cadence/raster claim.",
                rows=_driverOrderMotionReplay},new System.Text.Json.JsonSerializerOptions{WriteIndented=true}));
            _uiFixturePointer=null;_uiFixtureDown=null;_uiPressedControl=null;
        });
    }
}
