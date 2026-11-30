#if TRAINZLAB_ANDROID
using HostGl = TrainzLab.Engine.Android.GlesGateway;
#else
using HostGl = OpenTK.Graphics.OpenGL4.GL;
#endif
namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    // A reference-sized render target avoids OS window-size clamping. These
    // captures use the live UI owners; they do not resize a physical screenshot.
    private void CaptureUiReference74(string name)
    {
        string directory=_options.ShellCaptureDir??throw new InvalidOperationException("Reference capture directory required.");
        CaptureShellReferenceFrame(Path.Combine(directory,name+".png"),3020,1440,
            ()=>
            {
                if(_scene is not null&&_renderer is not null&&_camera is not null)
                {
                    _renderer.ApplyEnvironment(EnvironmentPalette.Sample(_environment.TimeOfDayHours));
                    BuildLampDraws();_renderer.Draw(_scene,_camera,3020f/1440,_wireframe,_debugFlat,_lampDraws);
                }
                else
                {
                    HostGl.ClearColor(.015f,.02f,.035f,1);
                    HostGl.Clear(OpenTK.Graphics.OpenGL4.ClearBufferMask.ColorBufferBit|
                        OpenTK.Graphics.OpenGL4.ClearBufferMask.DepthBufferBit);
                }
            },()=>
            {
                if(_shellSettingsOpen)
                {
                    if(_scene is not null)DrawFrozenDriverHud(3020,1440);
                    else DrawBrowser(3020,1440,false);
                    DrawNativeSettings(3020,1440);
                }
                else if(BrowserPage)DrawBrowser(3020,1440);
#if TRAINZLAB_SURVEYOR_90S1
                else if(_shellState==ShellStateKind.Surveyor&&_surveyorDesktop90 is not null)
                {DrawSurveyorOriginal93(3020,1440);DrawUiThumbsticks93();DrawSurveyorNavigationHelp93(3020,1440);}
#endif
                else DrawNativeDriverHud(3020,1440);
            });
    }

    private void BuildUiReference74Scenario()
    {
        void Step(string label,Action? run=null,Func<bool>? done=null,int max=900)
            =>_shellSteps.Enqueue(new(){Name=label,Run=run,Done=done,MaxFrames=max});
        void Click(string id)=>Step("reference click "+id,()=>ShellSyntheticClick(id));
        void Capture(string name)=>Step("reference FBO "+name,()=>CaptureUiReference74(name));
        void Wait(){int start=0;Step("wait for current UI paint",()=>start=_shellFrame,()=>_shellFrame-start>=2);}
        void AcceptSourceHelp(string label)
        {
            // Each page advances through its actual widget callback. Do not
            // clear the original help FIFO or change saved suppression IDs.
            Step(label,done:()=>
            {
                if(!_quickDriveTipOpen)return _quickDriveHelpQueue111.Count==0;
                LayoutShellControls();ShellSyntheticClick("quick-tip-accept");
                return !_quickDriveTipOpen&&_quickDriveHelpQueue111.Count==0;
            },max:30);
            Wait();
        }
        float volume=0;
        Step("prepare isolated Mainmenu reference",()=>
        {
            _uiFixturePointer=new(-10,-10);_uiFixtureDown=false;_uiPressedControl=null;
            volume=_shellSettings.SoundVolume;
            // The source Sound reference is at maximum. Audio is not live in
            // Mainmenu, and this isolated setting is restored before loading.
            _shellSettings.SoundVolume=1;
        });
        Capture("main-menu-reference");
        Click("browser-menu");Click("main-settings");Wait();
        Step("verify actual Mainmenu Settings owner",()=>RecordShellCheck(
            "reference Settings uses Mainmenu background without a live world",
            _shellSettingsOpen&&_scene is null&&_settingsTab==0,null));
        Capture("settings-general-mainmenu");
        Click("settings-tab-2");Wait();Capture("settings-sound-mainmenu-max");
        Click("settings-tab-3");Wait();Capture("settings-video-mainmenu");
        Click("settings-cancel");
        Step("restore isolated audio setting",()=>_shellSettings.SoundVolume=volume);
        Step("load normal QuickDrive reference route",()=>BeginShellLoad(_shellMenu!.Sessions("outback-australia").First()));
        Step("wait for normal QuickDrive DriverSetup completion",done:()=>
        {
            if(_shellState==ShellStateKind.Error)throw new InvalidDataException(_shellMessage);
            if(_shellState!=ShellStateKind.Driver||_gslHost?.DirectSessionRuntime83 is not{} runtime)return false;
            string? id=_shellSession?.AuthoredProfileId??_scene?.Assets.RouteQuickDrive115?.RuntimeId;
            if(id is null||!runtime.Sessions.TryGetValue(id,out var session))return false;
            if(session.Rules.Values.Any(r=>r.State is CompiledSessionRuleState83.Faulted or CompiledSessionRuleState83.Refused))
                throw new InvalidDataException("The genuine reference-session startup rule faulted/refused.");
            return session.Rules.Values.Any(r=>r.ClassName=="DriverSetupRule"&&r.State==CompiledSessionRuleState83.Ended);
        },max:4800);
        Step("freeze only the reference world",()=>
        {_shellFocus=true;_shellSettings.AutoPauseOnFocusLoss=false;PauseShell("UI reference74");});
        AcceptSourceHelp("accept actual startup help FIFO");
        Step("close the startup QuickDrive browser through its actual callbacks",done:()=>
        {
            if(!_quickDriveOpen&&!_quickDriveMinimized)return true;
            LayoutShellControls();ShellSyntheticClick(_quickDriveMinimized?"quickdrive-restore":"quick-close");
            return !_quickDriveOpen&&!_quickDriveMinimized;
        },max:30);
        AcceptSourceHelp("accept actual startup-browser reopen help FIFO");
        Step("verify startup input ownership before reference book action",()=>RecordShellCheck(
            "reference startup callbacks release actual browser/help owners",!_quickDriveOpen&&!_quickDriveMinimized&&
            !_quickDriveTipOpen&&_quickDriveHelpQueue111.Count==0,null));
        Click("hud-quickdrive");Wait();
        Step("verify genuine book dropdown before window",()=>RecordShellCheck(
            "reference book opens its entry before the QuickDrive window",
            _quickDriveMenuOpen&&!_quickDriveOpen&&_shellControls.Any(c=>c.Id=="quickdrive-menu-entry"),null));
        Capture("quickdrive-initial-dropdown");
        Click("quickdrive-menu-entry");Wait();
        for(int tab=0;tab<5;tab++)
        {
            int page=tab;Click("quick-tab-"+page);Wait();
            Step("verify actual QuickDrive page "+page,()=>RecordShellCheck(
                "reference actual QuickDrive page "+page,_quickDriveOpen&&!_quickDriveMinimized&&_quickDriveTab==page,null));
            Capture("quickdrive-page-"+page);
        }
        Click("quick-minimize");Wait();
        Step("verify minimized reference owner",()=>RecordShellCheck(
            "reference QuickDrive minimizes without closing",_quickDriveOpen&&_quickDriveMinimized,
            string.Join(",",_shellControls.Select(c=>c.Id))));
        Capture("quickdrive-minimized-reference");
        Click("quickdrive-restore");Wait();
        Step("verify restored reference owner",()=>RecordShellCheck(
            "reference QuickDrive restores the current page",_quickDriveOpen&&!_quickDriveMinimized&&_quickDriveTab==4,
            string.Join(",",_shellControls.Select(c=>c.Id))));
        Capture("quickdrive-restored-reference");
        Click("quick-close");
        AcceptSourceHelp("accept real user-close reopen help before strip and Save");
        Step("verify unobstructed Driver reference owner",()=>RecordShellCheck(
            "reference strip/Save input is released after real help callbacks",!_quickDriveOpen&&!_quickDriveTipOpen&&
            _quickDriveHelpQueue111.Count==0,null));
        Wait();Capture("driver-command-strip-reference");
        Click("hud-menu");Click("hud-menu-save");Wait();
        Step("verify Save retains the real HUD as an inactive backdrop",()=>RecordShellCheck(
            "reference Save captures its native frame over the retained HUD",
            _driverSaveNameOpen&&_shellControls.Any(c=>c.Id=="save-name-cancel"),null));
        Capture("save-hud-backdrop-reference");
        Click("save-name-cancel");
        Step("clear isolated reference pointer",()=>{_uiFixturePointer=null;_uiFixtureDown=null;_uiPressedControl=null;});
    }
}
