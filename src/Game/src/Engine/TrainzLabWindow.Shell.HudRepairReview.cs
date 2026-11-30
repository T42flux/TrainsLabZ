using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void BuildHudRepairReviewScenario(Action<string,Action?,Func<bool>?,int> stepRaw,
        Action<string> click,Action<string> capture,
        Action<string,Func<bool>,Func<string>?> assertRaw,Action<int,string> waitFrames,
        Action<ShellStateKind,string,int> waitState)
    {
        void Step(string name,Action action)=>stepRaw(name,action,null,900);
        void Check(string name,Func<bool> check)=>assertRaw(name,check,null);
        double time=0;
        void ResetPointer()
        {
            CancelFreeCameraGesture();_pointerRouter.Clear();_pointerRouter.FixtureMode=true;
            _shellFocus=true;_uiFixturePointer=null;_uiFixtureDown=null;
        }
        void Sample(PointerPhase phase,PointerSource source,PointerButton button,Vector2 p,float dt)
        {
            time+=dt;_pointerRouter.EnqueueFixture(phase,p,source,button:button);
            _pointerRouter.Poll(time);UpdateFreeCameraPointer(dt);
        }
        Step("load HUD repair session",()=>BeginShellLoad(_shellMenu!.Sessions("outback-australia").First()));
        waitState(ShellStateKind.Driver,"HUD repair",4800);
        Step("disable focus-autopause for isolated acceptance",()=>_shellSettings.AutoPauseOnFocusLoss=false);
        if(_shellScenario=="dialog-chrome-review")
        {
            Step("open native Find Object",OpenFindObject);
            waitFrames(3,"Find Object frame");
            Check("Find controls use the measured title and footer geometry",()=>
                _shellControls.Single(c=>c.Id=="hud-find-close").W>31 &&
                _shellControls.Single(c=>c.Id=="hud-find-accept").W>35 &&
                !_shellControls.Any(c=>c.Id is "hud-free-move" or "hud-free-look"));
            capture("find-native-footer");
            click("hud-find-minimize");waitFrames(2,"Find minimized");
            Check("Find minimize retains its window and hides body controls",()=>
                _driverFindOpen&&_driverFindMinimized&&!_shellControls.Any(c=>c.Id=="hud-find-accept"));
            click("hud-find-minimize");waitFrames(2,"Find restored");
            click("hud-find-cancel");waitFrames(2,"Find closed");
            Step("open native save-name frame",()=>OpenDriverSaveNameDialog(null));
            waitFrames(3,"save-name frame");capture("save-native-footer");
            Check("save-name has check and cancel in the raised footer",()=>
                _driverSaveNameOpen&&_shellControls.Single(c=>c.Id=="save-name-accept").W>35&&
                _shellControls.Single(c=>c.Id=="save-name-close").W>31&&
                !_shellControls.Any(c=>c.Id is "hud-free-move" or "hud-free-look"));
            click("save-name-cancel");waitFrames(2,"save canceled");
            Step("open native settings frame",OpenNativeSettings);
            waitFrames(3,"settings frame");capture("settings-native-footer");
            Check("settings owns input and retains both footer actions",()=>
                _shellSettingsOpen&&_shellControls.Any(c=>c.Id=="settings-close")&&
                _shellControls.Any(c=>c.Id=="settings-cancel")&&
                !_shellControls.Any(c=>c.Id is "hud-free-move" or "hud-free-look"));
            click("settings-cancel");waitFrames(2,"settings canceled");
            return;
        }
        if(_shellScenario=="hud-repair-restore")
        {
            NativeRoamingCamera.Snapshot? expected=null;
            Step("read preceding process camera checkpoint",()=>
            {
                expected=SnapshotStore.Load(ShellSavePath,out string error)?.Ui.RoamingCamera
                    ??throw new InvalidDataException("Run hud-repair-review in this state directory first: "+error);
                PauseShell("fresh-process camera restore");LoadShellSession();
            });
            waitFrames(2,"fresh camera owner");
            Check("fresh process restores the typed orbit checkpoint",()=>
                _shellMessage==RestoredSessionNotice&&FreeCameraActive&&expected is not null&&
                (_nativeRoamingCamera.CurrentGroundPivot-new Vector3(expected.CurrentGroundPivot[0],expected.CurrentGroundPivot[1],expected.CurrentGroundPivot[2])).Length<.001f&&
                MathF.Abs(_nativeRoamingCamera.CurrentDollyDistance-expected.CurrentDollyDistance)<.001f&&
                !_nativeRoamingCamera.TravelEnabled);
            capture("fresh-native-roaming-restored");
            byte[] good=Array.Empty<byte>();object? sim=null;Vector3 eye=default,pivot=default;
            Step("exercise malformed camera without touching the live owners",()=>
            {
                good=File.ReadAllBytes(ShellSavePath);sim=_sim;eye=_camera!.Position;
                pivot=_nativeRoamingCamera.CurrentGroundPivot;
                var bad=SnapshotStore.Load(ShellSavePath,out string error)??throw new InvalidDataException(error);
                bad.Ui.RoamingCamera!.CurrentDollyDistance=-1;
                if(!SnapshotStore.SaveAtomic(ShellSavePath,bad,out error))throw new IOException(error);
                try{LoadShellSession();}finally{File.WriteAllBytes(ShellSavePath,good);}
            });
            Check("invalid orbit is refused before live session mutation",()=>
                _shellMessage.StartsWith("Load refused:")&&ReferenceEquals(sim,_sim)&&
                _camera!.Position==eye&&_nativeRoamingCamera.CurrentGroundPivot==pivot&&
                File.ReadAllBytes(ShellSavePath).SequenceEqual(good));
            return;
        }
        Check("pause full quad matches original registration",()=>
        {
            UiControl c=_shellControls.Single(c=>c.Id=="driver-pause");
            return MathF.Abs(c.X-183.3f)<.6f && MathF.Abs(c.Y-6.4f)<.6f && MathF.Abs(c.W-32.85f)<.6f;
        });
        int selected=0;string? driver=null;Camera.Pose? pose=null;
        Step("assign two distinct drivers for selector acceptance",()=>
        {
            AssignDriver(_sim!.Trains[0],_driverCatalog.First(d=>d.Name=="Andrew"));
            AssignDriver(_sim.Trains[1],_driverCatalog.First(d=>d.Name=="Harry"));
            selected=_consistIndex;driver=ActiveShellTrain()?.Driver?.Kuid;
        });
        click("hud-driver");waitFrames(2,"expanded driver selector");
        Check("portrait expands roster without cycling or reassigning a train",()=>
            _driverRosterOpen && _consistIndex==selected && ActiveShellTrain()?.Driver?.Kuid==driver &&
            _shellControls.Any(c=>c.Id.StartsWith("driver-roster-select-")) && !DriverCameraPadVisible);
        capture("driver-roster-expanded");
        click("hud-driver");waitFrames(2,"collapsed driver selector");
        Check("portrait toggles the same selector closed",()=>!_driverRosterOpen&&_consistIndex==selected);
        Step("enter original terrain-roaming input",()=>
        {
            SelectDriverCamera("Free roaming view");_shellSettings.FreeCameraKeyboardFly=false;
            _shellSettings.SwapFreeCameraMouseButtons=false;
            _cameraService.SetCameraAngle(_camera!.Yaw,-.6f,1);_cameraService.ApplyTo(_camera);
            AdoptNativeRoamingPose();
            ResetPointer();
        });
        Vector2 ground=default;Vector3 before=default;
        Step("left mouse hold remains the selection button",()=>
        {
            ground=new(ClientSize.X*.65f,ClientSize.Y*.75f);before=_camera!.Position;
            Sample(PointerPhase.Down,PointerSource.Mouse,PointerButton.Primary,ground,.4f);
            UpdateFreeCameraPointer(.4f);ApplyFreeCameraMovement(default,.1f);
        });
        Check("ordinary left mouse does not start terrain travel",()=>
            !_freeCameraGestureActive && _freeCameraButton is null && _camera!.Position==before);
        Step("right held pointer follows a ground destination",()=>
        {
            ResetPointer();Sample(PointerPhase.Down,PointerSource.Mouse,PointerButton.Secondary,ground,.01f);
            before=_camera!.Position;ApplyFreeCameraMovement(default,.1f);
        });
        Check("right press starts immediate terrain travel through the live pointer router",()=>
            _freeCameraGestureActive && _freeCameraButton==OpenTK.Windowing.GraphicsLibraryFramework.MouseButton.Right &&
            _nativeRoamingCamera.TravelEnabled && _camera!.Position!=before);
        Step("toolbar takes the held gesture",()=>ShellSyntheticClick("hud-camera"));
        waitFrames(2,"camera menu owns input");
        Check("camera popup removes both maneuver controls and cancels travel",()=>
            _driverCameraOpen && !_freeCameraGestureActive &&
            !_shellControls.Any(c=>c.Id is "hud-free-move" or "hud-free-look"));
        capture("camera-popup-no-maneuver-controls");
        click("hud-view-3");waitFrames(2,"free camera again");
        Step("legacy swapped-button preference cannot change the requested right-click binding",()=>
        {
            _shellSettings.SwapFreeCameraMouseButtons=true;ResetPointer();
            Sample(PointerPhase.Down,PointerSource.Mouse,PointerButton.Primary,ground,.01f);
        });
        Check("legacy swapped left button remains selection-only",()=>!_freeCameraGestureActive&&_freeCameraButton is null);
        Step("touch keeps its own hold delay",()=>
        {
            _shellSettings.SwapFreeCameraMouseButtons=false;ResetPointer();
            Sample(PointerPhase.Down,PointerSource.Touch,PointerButton.Primary,ground,.01f);
        });
        Check("touch down remains a tap candidate",()=>!_freeCameraGestureActive);
        Step("hold real touch",()=>UpdateFreeCameraPointer(.31f));
        Check("touch hold activates terrain movement",()=>_freeCameraGestureActive&&_freeCameraHold.Active);
        Step("finish input fixture",()=>{CancelFreeCameraGesture();_pointerRouter.Clear();_pointerRouter.FixtureMode=false;});
        Vector3 orbitPivot=default,orbitEye=default;float dolly=0,fov=0,zoom=0;
        Step("rotate around the native ground pivot",()=>
        {
            EnterFreeCameraLockedLook();orbitPivot=_nativeRoamingCamera.CurrentGroundPivot;
            orbitEye=_camera!.Position;RotateFreeCamera(90,-25);
        });
        Check("Rotate holds the ground pivot and orbits the eye",()=>
            _nativeRoamingCamera.CurrentGroundPivot==orbitPivot&&_camera!.Position!=orbitEye&&
            _camera.Position==_cameraService.Position&&!_cameraService.PositionLocked);
        Step("wheel requests native dolly instead of FOV magnification",()=>
        {
            dolly=_nativeRoamingCamera.DesiredDollyDistance;fov=_camera!.FovDegrees;zoom=_camera.Zoom;
            ZoomFreeCamera(1);
        });
        Check("wheel changes orbit distance without altering video FOV or magnification",()=>
            _nativeRoamingCamera.DesiredDollyDistance<dolly&&_nativeRoamingCamera.CurrentGroundPivot==orbitPivot&&
            _camera!.FovDegrees==fov&&_camera.Zoom==zoom);
        capture("native-roaming-orbit-dolly");
        Step("settle dolly before camera-neutral driver selection",()=>
        {for(int i=0;i<60;i++)PublishNativeRoamingCamera(.1f);});
        Step("remember free pose before driver selection",()=>pose=_camera!.CapturePose());
        click("hud-driver");waitFrames(2,"roster in free roam");
        stepRaw("wait for actual source roster rows to finish expanding",null,()=>
            _driverRosterVisibleRows>=2&&_driverRosterMotion is {} motion&&
            motion.Position==_driverRosterOpenTarget,900);
        Step("choose another assigned driver",()=>
        {
            var row=_shellControls.First(c=>c.Id.StartsWith("driver-roster-select-")&&c.Id!="driver-roster-select-"+selected);
            ShellSyntheticClick(row.Id);
        });
        waitFrames(2,"new selected driver");
        Check("roster chooses a particular driver and remains open without forcing a camera view",()=>
            _driverRosterOpen&&_consistIndex!=selected&&ActiveShellTrain()?.Driver is not null&&
            FreeCameraActive&&pose is {} p&&(_camera!.Position-p.Position).Length<.01f);
        click("hud-driver");waitFrames(2,"close roster after selecting a driver");
        click("hud-train");waitFrames(2,"train header opens the same driver selector");
        Check("train header opens roster without cycling or changing camera mode",()=>
            _driverRosterOpen && _consistIndex!=selected && FreeCameraActive &&
            !_shellControls.Any(c=>c.Id.StartsWith("driver-roster-focus-")));
        click("hud-train");waitFrames(2,"close selector through train header");
        Step("chase view for pause capture",()=>SelectDriverCamera("Chase view"));
        click("driver-pause");waitFrames(2,"pause native glyph");
        Step("freeze original pulse minimum",()=>_pauseGlowFixtureSeconds=0);
        waitFrames(2,"pulse dim");capture("pause-native-dim");
        Step("freeze original pulse peak",()=>_pauseGlowFixtureSeconds=1);
        waitFrames(2,"pulse bright");capture("pause-native-bright");
        Check("pause uses recovered play sprite and measured two-second pulse",()=>
            UiSpriteFile(_shellControls.Single(c=>c.Id=="driver-pause"))=="hud_pause_on.png"&&
            PauseGlowAlpha(0)<.001f&&PauseGlowAlpha(1)>.99f&&PauseGlowAlpha(2)<.001f);
        Step("release animation fixture",()=>_pauseGlowFixtureSeconds=null);
        click("driver-pause");waitFrames(2,"resume");
        Check("pause returns to native pause bars",()=>_shellState==ShellStateKind.Driver&&
            UiSpriteFile(_shellControls.Single(c=>c.Id=="driver-pause"))=="hud_pause_off.png");
        NativeRoamingCamera.Snapshot? savedRoaming=null;Vector3 savedEye=default;
        Step("save the native roaming owner through the normal writer",()=>
        {
            SelectDriverCamera("Free roaming view");EnterFreeCameraLockedLook();
            RotateFreeCamera(30,-15);ZoomFreeCamera(-1);
            for(int i=0;i<60;i++)PublishNativeRoamingCamera(.1f);
            PauseShell("native-roaming-save");
            savedRoaming=_nativeRoamingCamera.Capture();savedEye=_camera!.Position;
            if(!SaveShellSession())throw new InvalidOperationException(_shellMessage);
        });
        Step("change the orbit and reload saved state",()=>
        {RotateFreeCamera(100,10);ZoomFreeCamera(2);LoadShellSession();});
        waitFrames(2,"native camera restore");
        Check("normal restore preserves native pivot distance and rendered eye",()=>
            _shellMessage.StartsWith("Session restored")&&FreeCameraLockedLook&&savedRoaming is not null&&
            _nativeRoamingCamera.CurrentGroundPivot==new Vector3(savedRoaming.CurrentGroundPivot[0],savedRoaming.CurrentGroundPivot[1],savedRoaming.CurrentGroundPivot[2])&&
            MathF.Abs(_nativeRoamingCamera.CurrentDollyDistance-savedRoaming.CurrentDollyDistance)<.001f&&
            (_camera!.Position-savedEye).Length<.002f&&!_nativeRoamingCamera.TravelEnabled);
        capture("native-roaming-restored");
    }
}
