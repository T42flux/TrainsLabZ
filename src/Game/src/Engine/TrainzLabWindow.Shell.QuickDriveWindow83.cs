using System.Security.Cryptography;
using System.Text.Json;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    // These are actual Game input/store gates, separate from original-device
    // temporal/raster acceptance. The warm run requires a fresh preference file;
    // the cold run reads the warm run's same isolated StateDir.
    private void BuildQuickDriveWindow83Scenario(bool cold)
    {
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=2400)=>
            _shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        void Check(string name,bool value)=>RecordShellCheck(name,value,QuickDriveRememberError83);
        static bool Near(float a,float b)=>MathF.Abs(a-b)<.01f;
        string state=_options.StateDir??throw new InvalidOperationException("An isolated StateDir is required.");
        string captures=_options.ShellCaptureDir??throw new InvalidOperationException("A capture directory is required.");
        string preference=Path.Combine(state,"source-window-positions83.json");
        string metadata=Path.Combine(state,"quickdrive-window83-warm.json");
        var samples=new List<object>();byte[]? prior=null;float density=0;
        string Hash()=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(preference))).ToLowerInvariant();
        UiControl Control(string id)=>_shellControls.Single(c=>c.Id==id);
        void Pointer(PointerPhase phase,Vector2 point,PointerSource source=PointerSource.Mouse)
        {
            _uiFixturePointer=null;_uiFixtureDown=null;_pointerRouter.FixtureMode=true;
            _pointerRouter.EnqueueFixture(phase,point*(_ui?.Scale??1),source);
            _pointerRouter.Poll(_shellWall.Elapsed.TotalSeconds);
            // Use the production shared router's actual pressed/held state,
            // including focus cancellation; do not synthesize held from phase.
            ProcessShellUiInput();
        }
        void Click(string id,PointerSource source=PointerSource.Mouse)
        {
            LayoutShellControls();var c=Control(id);var p=new Vector2(c.X+c.W/2,c.Y+c.H/2);
            Pointer(PointerPhase.Down,p,source);Pointer(PointerPhase.Up,p,source);LayoutShellControls();
        }
        void Open()
        {
            if(_quickDriveOpen&&!_quickDriveMinimized)return;
            if(_quickDriveMinimized)Click("quickdrive-restore");
            else{Click("hud-quickdrive");Click("quickdrive-menu-entry");}
            LayoutShellControls();
            if(_quickDriveTipOpen)throw new InvalidOperationException("The real populated route unexpectedly admitted QuickDrive tips.");
        }
        Vector2 Title()
        {
            var b=CurrentQuickDriveDialogRect83(ShellUiW,ShellUiH);
            density=QdFrameSkinScale*QuickDriveScale(ShellUiH);
            return new(b.X+288*density,b.Y+10*density);
        }
        void Drag(float dx,float dy,PointerSource source=PointerSource.Mouse)
        {
            var p=Title();Pointer(PointerPhase.Down,p,source);
            Pointer(PointerPhase.Move,p+new Vector2(dx*density,dy*density),source);
            Pointer(PointerPhase.Up,p+new Vector2(dx*density,dy*density),source);LayoutShellControls();
        }
        object[] Controls()=>_shellControls.Select(c=>(object)new{c.Id,c.X,c.Y,c.W,c.H,c.Enabled,c.HitOnly}).ToArray();
        void Sample(string label)
        {
            var b=CurrentQuickDriveDialogRect83(ShellUiW,ShellUiH);var nav=QuickDriveNavBandRect(ShellUiW,ShellUiH);
            var dcc=QuickDriveDccArtRect(ShellUiW,ShellUiH);var cab=QuickDriveCabArtRect(ShellUiW,ShellUiH);
            var r=_quickDriveClient83;
            samples.Add(new{label,page=_quickDriveTab,client=new[]{r.Left,r.Top,r.Right,r.Bottom},
                frame=new[]{b.X,b.Y,b.W,b.H},nav=new[]{nav.X,nav.Y,nav.W,nav.H},
                dcc=new[]{dcc.X,dcc.Y,dcc.W,dcc.H},cab=new[]{cab.X,cab.Y,cab.W,cab.H},
                viewport=new[]{ShellUiW,ShellUiH},density=QdFrameSkinScale*QuickDriveScale(ShellUiH),
                captured=QuickDriveWindowPointerCaptured83,controls=Controls()});
        }
        void RestoreDefaultByGesture()
        {
            var r=_quickDriveClient83;
            float dx=50-r.Left,dy=100-r.Top;
            if(dx!=0||dy!=0)Drag(dx+MathF.Sign(dx)*.5f,dy+MathF.Sign(dy)*.5f);
            Check("normal reverse gesture restores the unchanged default",_quickDriveClient83==QuickDriveDefaultClient83);
        }
        Step("admit only an isolated QuickDrive preference fixture",()=>
        {
            if(!cold&&File.Exists(preference))throw new InvalidDataException("Warm QuickDrive gate needs a fresh preference path; existing data is preserved.");
            if(cold&&(!File.Exists(preference)||!File.Exists(metadata)))throw new InvalidDataException("Cold QuickDrive gate needs its retained warm files.");
            Directory.CreateDirectory(state);Directory.CreateDirectory(captures);
        });
        Step("load actual USA FreeDrive for window input",()=>BeginShellLoad(
            _shellMenu!.Sessions("usa-city-and-country").Single(s=>s.AuthoredProfileId=="447264-100007")));
        Step("wait for actual FreeDrive frontend",done:()=>_shellState==ShellStateKind.Driver&&_gslHost is{Available:true},max:4800);
        Step("pause world without changing the UI source clock",()=>PauseShell("QuickDrive title input acceptance"));
        Step("drain already-submitted original normal frame",done:()=>_gslHost is{}host&&host.LastAcknowledgedVmClock>=host.LastAuthoritativeSubmittedClock);
        Step("open through real book dropdown and normal menu entry",()=>
        {
            Check("FreeDrive has no covering session instruction window",!SessionBrowserOwnsInput83);Open();
            Check("ordinary menu entry admits actual title input",_quickDriveOpen&&!_quickDriveMinimized&&!QuickDriveWindowPointerCaptured83);
        });
        if(cold)
        {
            Step("verify fresh-process remembered client and moving hits",()=>
            {
                using var receipt=JsonDocument.Parse(File.ReadAllBytes(metadata));
                Check("fresh process never rewrites its input preference",Hash()==receipt.RootElement.GetProperty("sha256").GetString());
                Check("fresh process restores exact warm source client",_quickDriveClient83==new QuickDriveClientRect83(87,129,587,579));
                var nav=Control("quick-tab-4");var hit=new Vector2(nav.X+nav.W/2,nav.Y+nav.H/2);
                Check("restored current controls own their actual hit rectangles",UiControlAt(hit)?.Id=="quick-tab-4");
                Click("quick-tab-4",PointerSource.Touch);Check("fresh Touch page callback preserves remembered pose",_quickDriveTab==4&&_quickDriveClient83.Left==87&&_quickDriveClient83.Top==129);
                Sample("cold-reopened");CaptureUiReference74("quickdrive-window83-cold");
                Click("quick-close");Check("fresh ordinary close preserves the preference byte identity",!_quickDriveOpen&&Hash()==receipt.RootElement.GetProperty("sha256").GetString());
            });
        }
        else
        {
            Step("verify no implicit default preference write",()=>
            {
                Check("first open keeps exact default source client and no disk write",_quickDriveClient83==QuickDriveDefaultClient83&&!File.Exists(preference));
                for(int i=0;i<20;i++){LayoutShellControls();Pointer(PointerPhase.Move,Title());}
                Check("layout and hover never create a window preference",!File.Exists(preference));
            });
            for(int page=0;page<5;page++)
            {
                int tab=page;var source=page%2==0?PointerSource.Mouse:PointerSource.Touch;
                Step("move actual QuickDrive page "+tab+" through "+source,()=>
                {
                    Click("quick-tab-"+tab,source);LayoutShellControls();
                    var controls=_shellControls.ToDictionary(c=>c.Id,c=>(c.X,c.Y,c.W,c.H));
                    var before=CurrentQuickDriveDialogRect83(ShellUiW,ShellUiH);var oldNav=QuickDriveNavBandRect(ShellUiW,ShellUiH);
                    var oldDcc=QuickDriveDccArtRect(ShellUiW,ShellUiH);var oldCab=QuickDriveCabArtRect(ShellUiW,ShellUiH);
                    var p=Title();Pointer(PointerPhase.Down,p,source);
                    Check(source+" page"+tab+" captures source title without a button press",QuickDriveWindowPointerCaptured83&&_uiPressedControl is null&&_shellClickConsumed);
                    string? heldBefore=File.Exists(preference)?Hash():null;
                    Pointer(PointerPhase.Move,p+new Vector2(37.5f*density,29.5f*density),source);LayoutShellControls();
                    var after=CurrentQuickDriveDialogRect83(ShellUiW,ShellUiH);var nav=QuickDriveNavBandRect(ShellUiW,ShellUiH);
                    var dcc=QuickDriveDccArtRect(ShellUiW,ShellUiH);var cab=QuickDriveCabArtRect(ShellUiW,ShellUiH);
                    Check("page"+tab+" actual held delta matches original client endpoints",_quickDriveClient83==new QuickDriveClientRect83(87,129,587,579));
                    Check("page"+tab+" frame and original common art/nav share the moved pose",
                        Near(after.X-before.X,37*density)&&Near(after.Y-before.Y,29*density)&&
                        Near(nav.X-oldNav.X,37*density)&&Near(nav.Y-oldNav.Y,29*density)&&
                        Near(dcc.X-oldDcc.X,37*density)&&Near(dcc.Y-oldDcc.Y,29*density)&&
                        Near(cab.X-oldCab.X,37*density)&&Near(cab.Y-oldCab.Y,29*density));
                    Check("page"+tab+" every actual control translates with its painter",
                        _shellControls.Count==controls.Count&&_shellControls.All(c=>controls.TryGetValue(c.Id,out var old)&&
                            Near(c.X-old.X,37*density)&&Near(c.Y-old.Y,29*density)&&Near(c.W,old.W)&&Near(c.H,old.H)));
                    Check("page"+tab+" held movement never writes the preference",heldBefore is null?!File.Exists(preference):Hash()==heldBefore);
                    Pointer(PointerPhase.Up,p+new Vector2(37.5f*density,29.5f*density),source);
                    Check("page"+tab+" settled release consumes capture and commits",!QuickDriveWindowPointerCaptured83&&_shellClickConsumed&&File.Exists(preference));
                    int next=(tab+1)%5;Click("quick-tab-"+next,source);
                    Check("page"+tab+" moved tab hit runs the actual next-page callback",_quickDriveTab==next&&_quickDriveClient83.Left==87&&_quickDriveClient83.Top==129);
                    Click("quick-tab-"+tab,source);Sample("moved-page-"+tab);CaptureUiReference74("quickdrive-window83-page-"+tab);
                    RestoreDefaultByGesture();
                });
            }
            Step("release captured Touch above the viewport",()=>
            {
                var p=Title();Pointer(PointerPhase.Down,p,PointerSource.Touch);
                var outside=p+new Vector2(0,-2000.5f*density);Pointer(PointerPhase.Move,outside,PointerSource.Touch);
                Check("native upward limit keeps capture outside both frame and viewport",QuickDriveWindowPointerCaptured83&&_quickDriveClient83.Top==83&&outside.Y<0);
                Pointer(PointerPhase.Up,outside,PointerSource.Touch);
                Check("outside Touch release retires the owner without click-through",!QuickDriveWindowPointerCaptured83&&_uiPressedControl is null&&_quickDriveOpen&&_shellClickConsumed);
                RestoreDefaultByGesture();
            });
            Step("verify real close and minimize have title priority",()=>
            {
                LayoutShellControls();var close=Control("quick-close");var p=new Vector2(close.X+close.W/2,close.Y+close.H/2);
                Pointer(PointerPhase.Down,p);Check("close press is never a window drag",!QuickDriveWindowPointerCaptured83&&_quickDriveOpen);
                Pointer(PointerPhase.Up,p);Check("close release runs the real close callback",!_quickDriveOpen);Open();
                Click("quick-minimize",PointerSource.Touch);Check("minimize child wins without a title capture",_quickDriveMinimized&&!QuickDriveWindowPointerCaptured83);
                Open();Check("actual restore affordance preserves the source pose",!_quickDriveMinimized&&_quickDriveClient83==QuickDriveDefaultClient83);
            });
            Step("verify actual Select driver child retires its hidden parent title",()=>
            {
                Click("quick-tab-1");var p=Title();Pointer(PointerPhase.Down,p);OpenSelectDriverModal(0);LayoutShellControls();
                Pointer(PointerPhase.Move,p+new Vector2(40*density,40*density));
                Check("Select driver child prevents hidden parent title movement",SelectDriverModalOpen&&!QuickDriveWindowPointerCaptured83&&_quickDriveClient83==QuickDriveDefaultClient83);
                Pointer(PointerPhase.Up,p);Click("select-driver-close");
                Check("actual child close preserves the stationary parent page",!SelectDriverModalOpen&&_quickDriveOpen&&_quickDriveClient83==QuickDriveDefaultClient83);
            });
            Step("verify higher settings modal cancels existing title capture",()=>
            {
                var p=Title();Pointer(PointerPhase.Down,p);OpenNativeSettings();LayoutShellControls();
                Pointer(PointerPhase.Move,p+new Vector2(40*density,40*density));
                Check("higher modal consumes its sample before stale title movement",_shellSettingsOpen&&!QuickDriveWindowPointerCaptured83&&_quickDriveClient83==QuickDriveDefaultClient83);
                Pointer(PointerPhase.Up,p);CloseNativeSettings(false);LayoutShellControls();
            });
            Step("verify Escape cancels title capture before closing the window",()=>
            {
                var p=Title();Pointer(PointerPhase.Down,p);bool handled=ShellHandleEscape();
                Pointer(PointerPhase.Up,p);Check("Escape retires captured title and preserves its page",handled&&!QuickDriveWindowPointerCaptured83&&_quickDriveOpen);
            });
            Step("verify real focus router cancellation cannot resume stale movement",()=>
            {
                var p=Title();Pointer(PointerPhase.Down,p);ShellFocusChanged(false);ShellFocusChanged(true);
                Pointer(PointerPhase.Move,p+new Vector2(80*density,80*density));Pointer(PointerPhase.Up,p);
                Check("focus loss cancels the router and title owner",!QuickDriveWindowPointerCaptured83&&!_pointerRouter.Down&&_quickDriveClient83==QuickDriveDefaultClient83);
            });
            Step("preserve a malformed optional store through real UI movement",()=>
            {
                Click("quick-close");prior=File.ReadAllBytes(preference);File.WriteAllBytes(Path.Combine(captures,"window-valid-before-malformed83.json"),prior);
                ResetQuickDriveWindow83();byte[] malformed=[(byte)'{'];File.WriteAllBytes(preference,malformed);Open();
                Check("malformed store falls back to unchanged default and reports its boundary",_quickDriveClient83==QuickDriveDefaultClient83&&QuickDriveRememberError83.Length>0);
                Drag(37.5f,29.5f);Click("quick-close");
                Check("settled UI gesture cannot overwrite malformed prior data",File.ReadAllBytes(preference).SequenceEqual(malformed));
                File.WriteAllBytes(Path.Combine(captures,"window-malformed-preserved83.json"),File.ReadAllBytes(preference));
                ResetQuickDriveWindow83();File.WriteAllBytes(preference,prior);Open();
            });
            Step("commit a real final pose for fresh-process reopen",()=>
            {
                RestoreDefaultByGesture();Drag(37.5f,29.5f);Click("quick-close");
                Check("real settled final pose is available to the next process",_quickDriveClient83==new QuickDriveClientRect83(87,129,587,579)&&QuickDriveRememberError83.Length==0);
                File.WriteAllText(metadata,JsonSerializer.Serialize(new{sha256=Hash(),client=new[]{87,129,587,579},qualification="Actual warm source-window preference; no game-save schema involved."}));
                Open();var p=Title();Pointer(PointerPhase.Down,p);string hash=Hash();
                SetShellState(ShellStateKind.MainMenu,"QuickDrive title state reset acceptance");
                Check("actual world exit retires title capture and current UI cache",!QuickDriveWindowPointerCaptured83&&!_quickDriveOpen&&!_quickDriveRememberLoaded83&&_quickDriveClient83==QuickDriveDefaultClient83&&Hash()==hash);
            });
        }
        Step("finish actual QuickDrive window receipt",()=>
        {
            File.WriteAllText(Path.Combine(captures,"quickdrive-window83-"+(cold?"cold":"warm")+".json"),JsonSerializer.Serialize(new{
                qualification="Actual normal Game route, shared Mouse/Touch router, common QuickDrive geometry, original menu callbacks and isolated desktop preference store. Settings/focus/state are explicitly admitted fixture service inputs. Reference captures do not establish whole original-device raster or full native remember/resize lifecycle.",cold,samples},new JsonSerializerOptions{WriteIndented=true}));
            _pointerRouter.Clear();_pointerRouter.FixtureMode=false;_uiFixturePointer=null;_uiFixtureDown=null;
        });
    }
}
