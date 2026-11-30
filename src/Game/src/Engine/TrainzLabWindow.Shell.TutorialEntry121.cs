using System.Security.Cryptography;
using System.Text.Json;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    // One actual selected tutorial load per process; run the three dispatch
    // names serially. No source goal, player value or runtime state is injected.
    private void BuildTutorialEntry121Scenario(string profile)
    {
        string[] ids=["447264-100024","61119-100002","61119-100008"];
        int initialDriverSetup=profile=="447264-100024"?25:profile=="61119-100002"?1:0;
        var observations=new List<object>();int frame=0;
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=4800)
            =>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        void Check(string name,bool passed,string? detail=null)=>RecordShellCheck(name,passed,detail);
        void Require(bool ok,string message){if(!ok)throw new InvalidDataException(message);}
        void Draw()=>Step("wait actual browser paint",()=>frame=_shellFrame,()=>_shellFrame-frame>=2);
        void Click(string id)=>Step("actual tutorial entry click "+id,()=>ShellSyntheticClick(id));
        void WaitTutorials()=>Step("wait ordinary Tutorials whoosh callback",done:()=>
        {
            if(_shellState==ShellStateKind.Error)throw new InvalidDataException(_shellMessage);
            return _shellState==ShellStateKind.Sessions&&_browserTutorials121;
        });
        void Capture(string name)=>Step("capture "+name,()=>_shellPendingCapture=name,()=>_shellPendingCapture is null);
        Step("prepare ordinary Tutorials main menu",()=>
        {
            Require(ids.Contains(profile),"Unknown finite tutorial acceptance profile.");
            _shellSettings.AutoPauseOnFocusLoss=false;ShellFocusChanged(true);
            _uiFixturePointer=new Vector2(-10,-10);_uiFixtureDown=false;
            _browserSaved=_browserExtraContent78=_browserPopup=false;
            SetShellState(ShellStateKind.MainMenu,"tutorial-entry121");
        });Draw();
        Step("verify ordinary Tutorials entry is live",()=>
        {
            Check("Tutorials tile has a real enabled input owner",_shellControls.Single(c=>c.Id=="main-tutorials") is{Enabled:true,OnClick:not null});
            Check("all five real menu tiles draw enabled",BrowserTileDraws.Count==5&&BrowserTileDraws.All(t=>t.Enabled&&t.Luma>.99f));
        });
        Click("main-tutorials");WaitTutorials();Draw();
        Step("verify source tutorial catalogue reaches actual browser",()=>
        {
            Check("Tutorials browser contains exactly three source tutorial profiles",_shellSessions.Select(s=>s.AuthoredProfileId).Order().SequenceEqual(ids.Order())&&
                _shellSessions.All(s=>s.IsTutorial121&&s.Kind=="authored-profile"&&s.State=="playable"&&s.RouteId=="outback-australia"));
            Check("Tutorials Back uses the ordinary main menu action",_shellControls.Single(c=>c.Id=="sessions-back").Text==BrowserSessionsText.Back);
        });
        foreach(string id in ids)
        {
            string current=id;
            Click("session-"+current);Draw();
            Step("verify actual source preview and selection "+current,()=>
            {
                var selected=_browserSession;
                string expected="session_preview83_"+current+".png";
                Check("source tutorial selection retains identity "+current,selected?.AuthoredProfileId==current&&selected.SourceIdentity==current.Replace('-',':'));
                Check("actual browser draws original tutorial thumbnail "+current,_browserPreviewDrawn83==expected&&_shellArt.ContainsKey(expected),_browserPreviewDrawn83);
                Check("source tutorial has description and live load consumer "+current,!string.IsNullOrWhiteSpace(selected?.Description)&&
                    _shellControls.Single(c=>c.Id=="sessions-drive") is{Enabled:true,OnClick:not null}&&
                    _shellControls.Single(c=>c.Id=="browser-open-session-"+current) is{Enabled:true,OnClick:not null});
                observations.Add(new{profile=current,kuid=selected?.SourceIdentity,preview=_browserPreviewDrawn83,description=selected?.Description});
            });
        }
        Capture("tutorial-entry121-list");
        Click("sessions-back");Draw();
        Step("verify tutorial Back and normal Routes remain distinct",()=>
            Check("Tutorials Back returns to main menu and releases filtered owner",_shellState==ShellStateKind.MainMenu&&!_browserTutorials121));
        Click("main-routes");Step("wait real Routes callback",done:()=>_shellState==ShellStateKind.Routes);Draw();
        Step("verify ordinary route population is not tutorial-filtered",()=>
            Check("Routes selection restores its complete source session list",!_browserTutorials121&&_shellSessions.Count==_shellMenu!.Sessions(_shellRoute!.Id).Count));
        Click("routes-back");Draw();Click("main-tutorials");WaitTutorials();Draw();
        Step("exercise actual tutorial Escape back",()=>ShellHandleEscape());Draw();
        Step("verify tutorial Escape",()=>Check("Tutorials Escape returns to main menu",_shellState==ShellStateKind.MainMenu&&!_browserTutorials121));
        Click("main-tutorials");WaitTutorials();Draw();Click("session-"+profile);Draw();Click("sessions-drive");
        Step("wait selected actual tutorial native world and source DriverSetup",done:()=>
        {
            if(_shellState==ShellStateKind.Error)throw new InvalidDataException(_shellMessage);
            return _shellState==ShellStateKind.Driver&&_gslHost is{Available:true,IsInProcess83:true} host&&
                host.DirectSessionRuntime83 is{}runtime&&runtime.Sessions.TryGetValue(profile,out var session)&&
                session.Rules.Values.Single(r=>r.RuleIndex==initialDriverSetup) is{ClassName:"DriverSetupRule",State:CompiledSessionRuleState83.Ended};
        });
        Step("verify ordinary selected profile loaded without substitution",()=>
        {
            Check("actual tutorial load owns the selected profile",_shellSession?.AuthoredProfileId==profile&&_shellSession.IsTutorial121&&
                _scene is not null&&_sim?.NativeWorld is not null&&_nativeSession is{Suspended:false});
            Check("actual native tutorial population matches its selected source profile",_sim?.NativeWorld is{}world&&
                _shellSession is{}selected&&world.MovementWorldOrder.Count==selected.VehicleCount);
            if(SessionBrowserOwnsInput83)ShellHandleEscape();
        });Draw();Capture("tutorial-entry121-driver-"+profile);
        Click("hud-menu");Draw();Click("hud-exit-driver");Draw();
        Step("accept ordinary no-save exit confirmation if presented",()=>
        {
            if(DriverConfirmOpen)ShellSyntheticClick(_driverConfirmSecondaryLabel is not null?"confirm-secondary":"confirm-accept");
        });Draw();
        Step("verify actual tutorial unload and retain receipt",()=>
        {
            Check("ordinary Exit Driver returns to menu and releases world",_shellState==ShellStateKind.MainMenu&&_scene is null&&_sim is null&&_nativeSession is null);
            string directory=_options.StateDir??throw new InvalidDataException("Isolated state directory required.");
            Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(directory,"tutorial-entry121.json"),JsonSerializer.Serialize(new{
                profile,process=Environment.ProcessId,assembly=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(typeof(TrainzLabWindow).Assembly.Location))).ToLowerInvariant(),observations,
                qualification="Actual normal tile/selection/preview/load/DriverSetup/exit consumers. Original TutorialMenu three-column thumbnail grid, completion icon raster, whole tutorial natural progression and audible equivalence remain separate."
            },new JsonSerializerOptions{WriteIndented=true}));
            _uiFixturePointer=null;_uiFixtureDown=null;
        });
    }
}
