using System.Text.Json;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void BuildOriginalReviewScenario(bool restore)
    {
        int begin=0;
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=900)
            =>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        void Wait(int frames)=>Step("draw "+frames+" frames",()=>begin=_shellFrame,()=>_shellFrame-begin>=frames);
        void Click(string id){Step("click "+id,()=>ShellSyntheticClick(id));Wait(2);}
        void Check(string name,Func<bool> test,Func<string>? detail=null)
            =>Step(name,()=>RecordShellCheck(name,test(),detail?.Invoke()));
        void Capture(string name)=>Step("capture "+name,()=>_shellPendingCapture=name,()=>_shellPendingCapture is null);
        if(restore)Check("3D sound preference survives a fresh process",()=>!_shellSettings.Sound3D);
        else
        {
            Click("main-routes");Click("route-outback-australia");Click("routes-sessions");
            Check("mobile session heading uses the route name",()=>_shellRoute?.Name=="Outback Australia");
            Check("mobile session actions use the reference labels",()=>
                _shellControls.Any(c=>c.Id=="sessions-drive"&&c.Text=="Drive Session") &&
                _shellControls.Any(c=>c.Id=="sessions-back"&&c.Text=="Back to Routes") &&
                _shellControls.Any(c=>c.Id=="browser-delete"&&c.Text=="Delete Session"));
            Capture("review-session-browser");
        }
        Step("load reviewed Outback session",()=>BeginShellLoad(_shellMenu!.Sessions("outback-australia").First()));
        Step("driver ready",done:()=>_shellState==ShellStateKind.Driver,max:4800);
        Step("focused driver",()=>ShellFocusChanged(true));Wait(8);
        if(restore)
        {
            Check("restored preference reaches the newly created audio backend",()=>_audio is {Enabled:true,SpatialSoundEnabled:false});
            Step("restore default after isolated preference test",()=>{_shellSettings.Sound3D=true;ApplyShellSettings();_shellSettings.Save(_options.StateDir);});
            return;
        }
        Click("hud-menu");
        Check("driver menu has the five reference actions and no added Load or Exit rows",()=>
        {
            string[] ids={"hud-options","hud-achievements","hud-menu-save","hud-find","hud-exit-driver"};
            return ids.All(id=>_shellControls.Any(c=>c.Id==id)) &&
                !_shellControls.Any(c=>c.Id is "hud-menu-load" or "hud-menu-exit");
        });
        Capture("review-driver-menu");Click("hud-menu");Click("hud-help");
        Check("Help opens the three reference entries",()=>_shellControls.Where(c=>c.Id.StartsWith("hud-help-"))
            .Select(c=>c.Text).SequenceEqual(new[]{"View Trainz Help","Get help on...","View Session Instructions"}));
        Check("Help keeps its toolbar button selected",()=>DriverButtonSelected("hud-help"));
        Click("hud-quickdrive");
        Check("opening QuickDrive dismisses Help",()=>_quickDriveOpen&&!_driverHelpOpen);
        Click("quick-close");Click("hud-help");
        Capture("review-help-menu");Click("hud-help-2");
        Check("session help opens the existing session instructions owner",()=>_driverAuxWindow=="Session instructions"&&!_driverHelpOpen);
        Click("aux-close");Click("hud-menu");Click("hud-find");
        Check("Find Object has type selection, a list and reference accept/cancel controls",()=>
            new[]{"hud-find-type-prev","hud-find-type-next","hud-find-name","hud-find-prev","hud-find-next","hud-find-accept","hud-find-cancel"}
                .All(id=>_shellControls.Any(c=>c.Id==id)));
        Capture("review-find-all");
        Check("Find omits unnamed KUID fallback entries",()=>!FindEntries().Any(r=>r.Name.StartsWith("kuid",StringComparison.OrdinalIgnoreCase)));
        string cameraMode="";
        Step("remember pre-selection camera",()=>cameraMode=_driverCameraMode);
        Click("hud-found-1");
        Check("selecting an object does not accept or move the camera",()=>_driverFindOpen&&_driverCameraMode==cameraMode);
        Click("hud-find-type-next");
        Check("type filter lists real trains only",()=>_driverFindType=="Trains"&&FindEntries().Count>0&&FindEntries().All(r=>r.Type=="Trains"));
        Click("hud-find-next");
        Check("the scrollbar advances actual list content",()=>_driverFindPage>0);
        Capture("review-find-trains");Click("hud-find-name");
        Step("type through the text-input consumer",()=>AppendFindText("SAR"));Wait(2);
        Check("typed search resolves existing route objects",()=>FindEntries().Count>0&&FindEntries().All(r=>r.Name.Contains("SAR",StringComparison.OrdinalIgnoreCase)));
        Capture("review-find-search");Click("hud-find-cancel");
        Check("Find cancel preserves the pre-dialog camera mode",()=>!_driverFindOpen&&_driverCameraMode==cameraMode);
        Click("hud-menu");Click("hud-find");Click("hud-found-0");Click("hud-find-accept");
        Check("Find accept enters the live free-roaming camera",()=>!_driverFindOpen&&FreeCameraActive);
        Click("hud-camera");
        Check("camera entry uses the mobile label without changing saved mode identity",()=>
            _shellControls.Any(c=>c.Id=="hud-view-0"&&c.Text=="Cab interior view")&&DriverCameraModes[0]=="Internal View");
        Click("hud-view-1");
        const string tag="review:spatial-sound";
        Vector3 original=default,updated=default;
        Step("play a controlled positional voice on the real backend",()=>
        {
            _shellSettings.Sound3D=true;ApplyShellSettings();
            original=_camera!.Position+new Vector3(20,0,0);updated=original+new Vector3(11,0,7);
            bool started=_audio!.Play("fx_slack0",original,.1f,loop:true,instanceKey:tag);
            RecordShellCheck("3D voice starts at its authored world position",started&&_audio.ReadVoice(tag) is {} v&&(v.Position-original).Length<.001f,null);
        });
        Click("hud-menu");Click("hud-options");Click("settings-tab-2");Click("set-3d");
        Check("Driver Trainz Settings retains the original browser anchor",()=>
        {
            float w=ClientSize.X/_ui!.Scale,h=ClientSize.Y/_ui.Scale;
            var(x,y,s)=SettingsBounds(w,h);
            return Math.Abs(x-w*.042f)<.01f && Math.Abs(y-h*.11f)<.01f;
        });
        Check("3D checkbox switches existing voices to a listener-relative position",()=>
            !_shellSettings.Sound3D&&_audio is {SpatialSoundEnabled:false}&&_audio.ReadVoice(tag) is {} v&&v.Position==Vector3.Zero);
        Step("move an existing voice while 3D is off",()=>_audio!.UpdateVoice(tag,position:updated));
        Check("2D mixing retains updates without leaking spatial position",()=>_audio!.ReadVoice(tag) is {} v&&v.Position==Vector3.Zero);
        Capture("review-sound-off");Click("settings-cancel");
        Check("settings Cancel restores 3D and each voice's latest world position",()=>
            _shellSettings.Sound3D&&_audio is {SpatialSoundEnabled:true}&&_audio.ReadVoice(tag) is {} v&&(v.Position-updated).Length<.001f);
        Click("hud-menu");Click("hud-options");Click("settings-tab-2");Click("set-3d");Click("settings-close");
        Check("accepting the 3D preference writes the settings file",()=>
        {
            using var doc=JsonDocument.Parse(File.ReadAllText(ShellSettings.PathFor(_options.StateDir)));
            return !doc.RootElement.GetProperty("Sound3D").GetBoolean()&&!_audio!.SpatialSoundEnabled;
        });
        Step("retire controlled test voice",()=>_audio!.Stop(tag));
    }
}
