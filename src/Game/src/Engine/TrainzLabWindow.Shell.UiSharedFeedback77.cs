using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    // Real layout -> primary pointer -> release callback -> actual paint. These
    // are consumer checks, not acceptance of original phone timing or raster.
    private void BuildUiSharedFeedback77Scenario()
    {
        void Step(string label,Action? run=null,Func<bool>? done=null,int max=900)
            =>_shellSteps.Enqueue(new(){Name=label,Run=run,Done=done,MaxFrames=max});
        void Wait(){int start=0;Step("wait for shared feedback paint",()=>start=_shellFrame,()=>_shellFrame-start>=2);}
        void Check(string label,Func<bool> pass)=>Step("assert "+label,()=>RecordShellCheck(label,pass(),null));
        UiControl Control(string id){LayoutShellControls();return _shellControls.Single(c=>c.Id==id);}
        void Point(string id,bool held)
        {
            var c=Control(id);_uiFixturePointer=new(c.X+c.W/2,c.Y+c.H/2);_uiFixtureDown=held;
        }
        void ReleaseAway()
        {_uiFixturePointer=new(-10,-10);_uiFixtureDown=false;HandleUiPointer(UiPointer,false,false);}
        void ClickNow(string id)
        {
            Point(id,true);HandleUiPointer(UiPointer,true,true);
            _uiFixtureDown=false;HandleUiPointer(UiPointer,false,false);
            _uiFixturePointer=new(-10,-10);
        }
        void Click(string id){Step("click actual "+id,()=>ClickNow(id));Wait();}
        bool Paint(string id,uint pointer,string? skin=null,int? column=null,bool? selected=null)
            =>_uiButtonPaintDrawn.TryGetValue(id,out var p)&&p.State.Pointer==pointer&&
                (skin is null||p.Skin==skin)&&(column is null||p.Column==column)&&
                (selected is null||p.State.Selected==selected);
        bool SettingsPalette(int selected) => SettingsCategoryPaintDrawn.Count==4 &&
            SettingsCategoryPaintDrawn.All(p=>p.Selected==(p.Row==selected)&&p.Passes==2&&
                p.Rgba==(p.Row==selected?new Vector4(85/255f,85/255f,238/255f,204/255f):
                    (p.Row&1)==0?new Vector4(238/255f,238/255f,187/255f,128/255f):
                    new Vector4(221/255f,221/255f,221/255f,128/255f)));
        void Capture(string label)=>Step("capture "+label,()=>_shellPendingCapture=label,
            ()=>_shellPendingCapture is null);
        void Exercise(string id,string skin,Func<bool> unchanged,int? hoverColumn=null,int? pressColumn=null,string? pressSkin=null)
        {
            Step("hover actual "+id,()=>{_uiPressedControl=null;Point(id,false);});Wait();
            Check(id+" hover reaches its paint consumer",()=>Paint(id,1,skin,hoverColumn));
            Step("hold actual "+id,()=>{Point(id,true);HandleUiPointer(UiPointer,true,true);});Wait();
            Check(id+" held pointer reaches its paint consumer",()=>Paint(id,3,pressSkin??skin,pressColumn));
            Step("release outside actual "+id,ReleaseAway);Wait();
            Check(id+" outside release cancels activation and clears feedback",()=>_uiPressedControl is null&&unchanged()&&Paint(id,0));
        }
        bool originalSound=false;Vector2 browserHelpPoint=default;
        Step("start actual main menu feedback",()=>
        {
            _browserSaved=_browserPopup=_browserDeleteConfirm=_shellSettingsOpen=false;
            _uiFixturePointer=new(-10,-10);_uiFixtureDown=false;_uiPressedControl=null;
            SetShellState(ShellStateKind.MainMenu,"ui-shared-feedback77");
        });Wait();
        Check("Browser Help idle consumes actual source radio frame0",()=>_uiRadioFeedbackDrawn.GetValueOrDefault("browser-help")==new NativeUiRadioFeedback(0,false,false,1));
        Step("hover actual Browser Help radio",()=>{_uiPressedControl=null;Point("browser-help",false);browserHelpPoint=UiPointer;});Wait();
        Check("browser-help hover reaches its source frame2 painter",()=>_uiRadioFeedbackDrawn.GetValueOrDefault("browser-help")==new NativeUiRadioFeedback(0,true,true,1));
        Step("hold actual Browser Help radio",()=>{Point("browser-help",true);HandleUiPointer(UiPointer,true,true);});Wait();
        Check("browser-help held pointer reaches its momentary frame1 painter",()=>_uiRadioFeedbackDrawn.GetValueOrDefault("browser-help")==new NativeUiRadioFeedback(1,false,false,1));
        Step("release outside actual Browser Help radio",ReleaseAway);Wait();
        Check("browser-help outside release cancels activation and clears feedback",()=>_uiPressedControl is null&&!_browserPopup&&_uiRadioFeedbackDrawn.GetValueOrDefault("browser-help")==new NativeUiRadioFeedback(0,false,false,1));
        Exercise("browser-menu","browser-menu",()=>!_browserPopup);
        Step("hover installed tutorial tile",()=>Point("main-tutorials",false));Wait();
        Check("tutorial hover reaches its enabled source paint consumer",()=>Paint("main-tutorials",1,"browser-tile")&&
            _uiButtonPaintDrawn["main-tutorials"].State.Enabled);
        Click("browser-menu");
        // Original installation predicate1572dc(7) is true. The old disabled
        // fixture described an incomplete port, not an original limitation.
        Exercise("main-achievements","hud_elements.png",()=>_browserPopup&&!_shellSettingsOpen&&_achievements78 is null);
        Click("main-achievements");
        Check("Achievements release opens its actual original-script UI",()=>_achievements78 is not null&&!_browserPopup&&!_shellSettingsOpen);
        Click("achievements78-close");
        Check("closing Achievements retires its UI process and page",()=>_achievements78 is null&&_achievementsHost78 is null&&_shellState==ShellStateKind.MainMenu);
        Click("browser-menu");
        Exercise("main-settings","hud_elements.png",()=>_browserPopup&&!_shellSettingsOpen);
        Click("main-settings");
        Check("Options release opens actual Settings owner",()=>_shellSettingsOpen&&_settingsTab==0);
        Step("press passive Browser Help position under actual Settings",()=>
        {
            _uiRadioFeedbackDrawn.Remove("browser-help");
            _uiFixturePointer=browserHelpPoint;_uiFixtureDown=true;HandleUiPointer(UiPointer,true,true);
        });Wait();
        Check("Settings background cannot retain Browser Help radio input or feedback",()=>_shellSettingsOpen&&
            _shellControls.All(c=>c.Id!="browser-help")&&_uiPressedControl!="browser-help"&&!_uiRadioFeedbackDrawn.ContainsKey("browser-help"));
        Step("release passive Browser Help position",ReleaseAway);Wait();
        Check("Settings initial palette uses source selection and index colours",()=>SettingsPalette(0));
        Capture("settings-palette-initial");
        Exercise("settings-tab-2","settings-even",()=>_shellSettingsOpen&&_settingsTab==0);
        Click("settings-tab-2");
        Check("Sound selection remains after pointer exits",()=>_settingsTab==2&&Paint("settings-tab-2",0,"settings-selected",selected:true));
        Check("Sound actual base painter uses both source alpha passes",()=>SettingsPalette(2));
        Click("settings-tab-3");
        Check("Video actual base painter uses source selected colour",()=>SettingsPalette(3));
        Click("settings-tab-2");
        Check("Video returns to odd grey after a visit",()=>SettingsPalette(2)&&Paint("settings-tab-3",0,"settings-odd"));
        Click("settings-tab-0");
        Check("General revisit restores initial palette without history",()=>SettingsPalette(0)&&
            Paint("settings-tab-1",0,"settings-odd")&&Paint("settings-tab-2",0,"settings-even")&&Paint("settings-tab-3",0,"settings-odd"));
        Capture("settings-palette-revisited");
        Click("settings-tab-2");
        Step("remember original Sound3D",()=>originalSound=_shellSettings.Sound3D);
        Click("set-3d");
        Check("Sound checkbox click reaches actual settings value",()=>_shellSettings.Sound3D!=originalSound);
        Exercise("settings-cancel","hud_standard-buttons.png",()=>_shellSettingsOpen,32,64);
        Click("settings-cancel");
        Check("Settings cancel reverts edited value through real callback",()=>!_shellSettingsOpen&&_shellSettings.Sound3D==originalSound);
        Click("main-routes");
        Exercise("routes-sessions","browser_play-mouseover.png",()=>_shellState==ShellStateKind.Routes,pressSkin:"browser_play-click.png");
        // The hover and pressed skins differ; test the pressed authored cell
        // separately rather than claiming one common texture for both.
        Step("hold actual Sessions authored click frame",()=>{Point("routes-sessions",true);HandleUiPointer(UiPointer,true,true);});Wait();
        Check("Sessions held frame uses authored click bitmap",()=>Paint("routes-sessions",3,"browser_play-click.png"));
        Step("cancel Sessions frame",ReleaseAway);Wait();
        Step("hover disabled Create Route",()=>Point("browser-create",false));Wait();
        Check("disabled Create Route selects its authored disabled bitmap",()=>Paint("browser-create",0,"browser_newroute-disabled.png"));
        Step("load normal source route for QuickDrive feedback",()=>BeginShellLoad(_shellMenu!.Sessions("outback-australia").First()));
        Step("wait for normal source driver",done:()=>_shellState==ShellStateKind.Driver,max:4800);
        Step("pause physical movement while UI feedback runs",()=>
        {
            _shellFocus=true;_shellSettings.AutoPauseOnFocusLoss=false;PauseShell("shared feedback77");
            CloseDriverToolbarMenus();CloseQuickDrive();_uiPressedControl=null;
            _uiFixturePointer=new(-10,-10);_uiFixtureDown=false;
        });Wait();
        Click("hud-quickdrive");
        Check("initial book click opens dropdown before window",()=>_quickDriveMenuOpen&&!_quickDriveOpen&&!_quickDriveMinimized);
        Exercise("quickdrive-menu-entry","hud_elements.png",()=>_quickDriveMenuOpen&&!_quickDriveOpen);
        Click("quickdrive-menu-entry");
        Check("QuickDrive entry opens actual window",()=>_quickDriveOpen&&!_quickDriveMinimized&&!_quickDriveMenuOpen);
        Exercise("quick-close","hud_standard-dialog.png",()=>_quickDriveOpen&&!_quickDriveMinimized,35,67);
        Check("QuickDrive close uses actual source row101",()=>_uiButtonPaintDrawn["quick-close"].Row==101);
        Exercise("quick-minimize","hud_standard-dialog.png",()=>_quickDriveOpen&&!_quickDriveMinimized,35,67);
        Check("QuickDrive minimize uses actual source row127",()=>_uiButtonPaintDrawn["quick-minimize"].Row==127);
        Exercise("quick-ok","hud_standard-buttons.png",()=>_quickDriveOpen&&!_quickDriveMinimized,32,64);
        Exercise("quick-tab-3","quickdrive-nav",()=>_quickDriveTab==0);
        Click("quick-tab-3");
        Check("Drivers tab selection survives pointer exit",()=>_quickDriveTab==3&&Paint("quick-tab-3",0,"quickdrive-nav",selected:true));
        Step("hover actual Drivers arrow",()=>Point("quick-driver-scrolldown",false));Wait();
        Check("Drivers scrollbar hover uses authored on image",()=>Paint("quick-driver-scrolldown",1,"hud_native_arrowdown_on.png"));
        Step("hold actual Drivers arrow",()=>{Point("quick-driver-scrolldown",true);HandleUiPointer(UiPointer,true,true);});Wait();
        Check("Drivers scrollbar press retains source mask3 on image",()=>Paint("quick-driver-scrolldown",3,"hud_native_arrowdown_on.png"));
        Step("cancel actual Drivers arrow",ReleaseAway);Wait();
        Check("Drivers scrollbar outside release restores authored off image",()=>Paint("quick-driver-scrolldown",0,"hud_native_arrowdown_off.png"));
        Click("quick-minimize");
        Check("minimize retains actual window state and exposes restore entry",()=>_quickDriveOpen&&_quickDriveMinimized&&_shellControls.Any(c=>c.Id=="quickdrive-restore"));
        Exercise("quickdrive-restore","hud_elements.png",()=>_quickDriveMinimized);
        Click("quickdrive-restore");
        Check("restore reopens same Drivers pane",()=>_quickDriveOpen&&!_quickDriveMinimized&&_quickDriveTab==3);
        Click("quick-ok");
        Check("actual confirm closes QuickDrive window and minimized entry",()=>!_quickDriveOpen&&!_quickDriveMinimized);
        Step("write actual shared painter choices",()=>
        {
            if(_options.ShellCaptureDir is {} dir)
            {
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir,"shared-feedback-paints.json"),System.Text.Json.JsonSerializer.Serialize(_uiButtonPaintDrawn,new System.Text.Json.JsonSerializerOptions{WriteIndented=true}));
            }
            _uiFixturePointer=null;_uiFixtureDown=null;_uiPressedControl=null;
        });
    }
}
