using OpenTK.Mathematics;
using System.Text.Json;
namespace TrainzLab.Engine;
public sealed partial class TrainzLabWindow
{
    private void BuildUiCameraFeedback85Scenario()
    {
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=1800)
            =>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        void Wait(){int first=0;Step("wait actual camera feedback paint",()=>first=_shellFrame,()=>_shellFrame-first>=2);}
        void Quiet(){_uiFixturePointer=new(-10,-10);_uiFixtureDown=false;_uiPressedControl=null;}
        void Point(string id,bool held)
        {
            LayoutShellControls();var c=_shellControls.Single(c=>c.Id==id);
            _uiFixturePointer=new(c.X+c.W/2,c.Y+c.H/2);_uiFixtureDown=held;_uiPressedControl=id;
        }
        var frames=new List<object>();double clock=0;
        void Capture(string name)=>Step("actual camera feedback "+name,()=>
        {
            string dir=_options.ShellCaptureDir??throw new InvalidDataException("Camera feedback capture directory required.");
            CaptureShellReferenceFrame(Path.Combine(dir,name+".png"),3020,1440,()=>
            {
                _renderer!.ApplyEnvironment(EnvironmentPalette.Sample(_environment.TimeOfDayHours));
                BuildLampDraws();_renderer.Draw(_scene!,_camera!,3020f/1440,_wireframe,_debugFlat,_lampDraws);
            },()=>
            {
                DrawNativeDriverHud(3020,1440);
                var buttons=_shellControls.Where(c=>c.Id is "hud-free-move" or "hud-free-look").ToArray();
                RecordShellCheck("camera feedback capture has actual two-button owner "+name,buttons.Length==2&&buttons.Count(c=>c.Selected)==1,null);
                frames.Add(new{name,viewport=new[]{3020,1440},buttons=buttons.Select(c=>new{c.Id,c.X,c.Y,c.W,c.H,c.Selected,
                    hover=UiHover(c),held=UiDown(c),atlas=new[]{FreeCameraButtonAtlasRegion(c.Id).Sx,FreeCameraButtonAtlasRegion(c.Id).Sy,64,64}}).ToArray(),clock=_clock,
                    wallClock=_shellWall.Elapsed.TotalSeconds,pauseFixture=_pauseGlowFixtureSeconds});
            });
        });
        Step("load ordinary camera feedback route",()=>BeginShellLoad(_shellMenu!.Sessions("outback-australia")
            .Single(s=>s.AuthoredProfileId=="447264-100021")));
        Step("wait for ordinary camera feedback world",done:()=>_shellState==ShellStateKind.Driver,max:4800);
        Step("pause ordinary world and enter source roaming",()=>
        {
            _shellFocus=true;_shellSettings.AutoPauseOnFocusLoss=false;PauseShell("camera feedback85");
            CloseDriverToolbarMenus();CloseQuickDrive();CloseDriverCommandMenu();
            _driverRosterOpen=false;_pauseGlowFixtureSeconds=null;
            SelectDriverCamera("Free roaming view");EnterFreeCameraRoaming();Quiet();clock=_clock;
        });Wait();Capture("camera-feedback85-move-idle");
        Step("choose actual source look mode",()=>{ShellSyntheticClick("hud-free-look");Quiet();});
        Wait();Capture("camera-feedback85-look-idle");
        Step("hover actual unselected move button",()=>Point("hud-free-move",false));
        Wait();Capture("camera-feedback85-move-hover");
        Step("hold actual unselected move button",()=>
        {Point("hud-free-move",true);HandleUiPointer(_uiFixturePointer!.Value,true,true);});
        Wait();Capture("camera-feedback85-move-held");
        Step("release actual button outside without activation",()=>
        {_uiFixturePointer=new(-10,-10);_uiFixtureDown=false;HandleUiPointer(_uiFixturePointer.Value,false,false);Quiet();});
        Wait();Capture("camera-feedback85-look-after-cancel");
        Step("write actual camera feedback receipt",()=>
        {
            RecordShellCheck("camera feedback does not advance the paused world",_clock==clock,null);
            RecordShellCheck("outside release keeps actual locked-look selection",FreeCameraLockedLook&&_uiPressedControl is null,null);
            Directory.CreateDirectory(_options.StateDir??".");
            File.WriteAllText(Path.Combine(_options.StateDir??".","ui-camera-feedback85.json"),JsonSerializer.Serialize(new{
                schema="actual-ui-camera-feedback85/1",frames,
                qualification="Actual source camera mode actions, ordinary pause, source atlas, production painter and3020FBO. No camera movement/physics replacement or source clock fixture. Original ring-source pixel model and actual after raster remain separate comparisons."},new JsonSerializerOptions{WriteIndented=true}));
            _uiFixturePointer=null;_uiFixtureDown=null;_uiPressedControl=null;
        });
    }
}
