using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void BuildUiRadioFeedback76Scenario()
    {
        void Step(string label,Action? action=null,Func<bool>? done=null,int max=900)=>_shellSteps.Enqueue(new(){Name=label,Run=action,Done=done,MaxFrames=max});
        void Check(string label,Func<bool> pass)=>Step("assert "+label,()=>RecordShellCheck(label,pass(),null));
        void Wait(){int frames=0;Step("wait for actual toolbar paint",done:()=>++frames>=2);}
        void Point(string id,bool down)
        {
            LayoutShellControls();var c=_shellControls.Single(c=>c.Id==id);
            _uiFixturePointer=new(c.X+c.W/2,c.Y+c.H/2);_uiFixtureDown=down;
            // A named retained target lets the actual3020 FBO adapter rebase
            // the pointer at the same control; it does not manufacture a click.
            _uiPressedControl=id;
        }
        void Capture(string name,bool disabled=false)=>Step("capture actual toolbar "+name,()=>
        {
            string directory=_options.ShellCaptureDir??throw new InvalidOperationException("Toolbar capture directory is required.");
            CaptureShellReferenceFrame(Path.Combine(directory,name+".png"),3020,1440,()=>
            {
                _renderer!.ApplyEnvironment(EnvironmentPalette.Sample(_environment.TimeOfDayHours));
                BuildLampDraws();_renderer.Draw(_scene!,_camera!,3020f/1440,_wireframe,_debugFlat,_lampDraws);
            },()=>
            {
                if(!disabled){DrawNativeDriverHud(3020,1440);return;}
                var control=_shellControls.Single(c=>c.Id=="hud-camera");bool enabled=control.Enabled;
                try
                {
                    control.Enabled=false;DrawNativeDriverHud(3020,1440);
                    RecordShellCheck("disabled source radio painter uses native grey.2 and its separate additive base",_uiRadioFeedbackDrawn.GetValueOrDefault("hud-camera")==new NativeUiRadioFeedback(0,false,false,.2f,true),"Explicit disabled-control fixture in actual GPU painter; ordinary source toolbar controls stay enabled. Original disabled screenshot and complete raster parity remain unverified.");
                }
                finally{control.Enabled=enabled;}
            });
        });
        Step("isolate actual Main Menu Help source radio",()=>
        {
            _browserSaved=_browserPopup=_browserDeleteConfirm=_shellSettingsOpen=false;
            _uiFixturePointer=new(-10,-10);_uiFixtureDown=false;_uiPressedControl=null;
            SetShellState(ShellStateKind.MainMenu,"source Browser Help feedback76");
        });Wait();
        Check("Browser Help idle base is source frame0",()=>_uiRadioFeedbackDrawn.GetValueOrDefault("browser-help")==new NativeUiRadioFeedback(0,false,false,1));
        Step("hover actual Browser Help",()=>Point("browser-help",false));Wait();
        Check("Browser Help hover paints its authored source frame2 additively",()=>_uiRadioFeedbackDrawn.GetValueOrDefault("browser-help")==new NativeUiRadioFeedback(0,true,true,1));
        Step("hold actual Browser Help",()=>{Point("browser-help",true);HandleUiPointer(UiPointer,true,true);});Wait();
        Check("Browser Help held momentary paints source frame1",()=>_uiRadioFeedbackDrawn.GetValueOrDefault("browser-help")==new NativeUiRadioFeedback(1,false,false,1));
        Step("release Browser Help outside",()=>
        {
            _uiFixturePointer=new(-10,-10);_uiFixtureDown=false;HandleUiPointer(UiPointer,false,false);
        });Wait();
        Check("Browser Help outside release restores source frame0 without activating",()=>_uiPressedControl is null&&!_browserPopup&&
            _uiRadioFeedbackDrawn.GetValueOrDefault("browser-help")==new NativeUiRadioFeedback(0,false,false,1));
        Step("load normal source toolbar route",()=>BeginShellLoad(_shellMenu!.Sessions("outback-australia").First()));
        Step("wait for actual source toolbar",done:()=>_shellState==ShellStateKind.Driver,max:4800);
        Step("isolate toolbar feedback from world movement",()=>
        {
            _shellFocus=true;_shellSettings.AutoPauseOnFocusLoss=false;PauseShell("radio feedback76");
            CloseDriverToolbarMenus();ResetDriverMessageIndicator();_uiFixturePointer=new(1,1);_uiFixtureDown=false;
        });
        foreach(string key in new[]{"hud-camera","hud-quickdrive","hud-tools","hud-help"})
        {
            string id=key;
            Step("hover "+id,()=>Point(id,false));Wait();
            Check(id+" source hover draws authored frame2 additively",()=>_uiRadioFeedbackDrawn.GetValueOrDefault(id)==new NativeUiRadioFeedback(0,true,true,1));
            Capture(id+"-hover");
            Step("hold "+id,()=>{Point(id,true);HandleUiPointer(_uiFixturePointer!.Value,true,true);});Wait();
            Check(id+" held momentary state draws source selected frame1",()=>_uiRadioFeedbackDrawn.GetValueOrDefault(id)==new NativeUiRadioFeedback(1,false,false,1));
            Capture(id+"-press");
            Step("release outside "+id,()=>
            {
                _uiFixturePointer=new(-10,-10);_uiFixtureDown=false;HandleUiPointer(_uiFixturePointer.Value,false,false);
            });Wait();
            Check(id+" release outside returns to source frame0 without activation",()=>
                _uiPressedControl is null&&!_driverCameraOpen&&!_driverToolsOpen&&!_quickDriveMenuOpen&&!_driverHelpOpen&&
                _uiRadioFeedbackDrawn.GetValueOrDefault(id)==new NativeUiRadioFeedback(0,false,false,1));
            Step("open actual toolbar menu "+id,()=>
            {
                Point(id,true);HandleUiPointer(_uiFixturePointer!.Value,true,true);
                _uiFixtureDown=false;HandleUiPointer(_uiFixturePointer.Value,false,false);
                _uiFixturePointer=new(-10,-10);_uiPressedControl=null;
            });Wait();
            Check(id+" open menu has no retained momentary selection glow",()=>
                (id=="hud-camera"?_driverCameraOpen:id=="hud-tools"?_driverToolsOpen:id=="hud-help"?_driverHelpOpen:_quickDriveMenuOpen)&&
                _uiRadioFeedbackDrawn.GetValueOrDefault(id)==new NativeUiRadioFeedback(0,false,false,1));
            Step("close actual toolbar menu "+id,()=>CloseDriverToolbarMenus());
        }
        Capture("hud-camera-disabled",true);
        Step("release toolbar fixtures",()=>{_uiFixturePointer=null;_uiFixtureDown=null;_uiPressedControl=null;});
    }
}
