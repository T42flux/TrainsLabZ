using OpenTK.Mathematics;
using OpenTK.Windowing.GraphicsLibraryFramework;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void BuildEveningRepairReview(Action<string,Action?,Func<bool>?,int> stepRaw,
        Action<string> capture,Action<string,Func<bool>,Func<string>?> assertRaw,
        Action<int,string> waitFrames,Action<ShellStateKind,string,int> waitState)
    {
        void Step(string name,Action action)=>stepRaw(name,action,null,900);
        void Check(string name,Func<bool> pass)=>assertRaw(name,pass,null);
        void Click(string id)=>Step("click "+id,()=>ShellSyntheticClick(id));
        double clock=1;
        void Pointer(PointerPhase phase,Vector2 point,PointerSource source=PointerSource.Mouse,PointerButton button=PointerButton.Primary)
        {
            clock+=.1;
            _pointerRouter.EnqueueFixture(phase,point,source,button:button);
            _pointerRouter.Poll(clock);
            HandleUiPointer(point/(_ui?.Scale??1),phase==PointerPhase.Down,phase!=PointerPhase.Up);
            UpdateFreeCameraPointer(.1f);
        }
        Step("inspect original browser menu hierarchy",()=>{_browserPopup=true;LayoutShellControls();});
        Check("browser menu has Options and Achievements without Driver Settings",()=>
            _shellControls.Any(c=>c.Id=="main-settings")&&_shellControls.Any(c=>c.Id=="main-achievements")&&
            !_shellControls.Any(c=>c.Id=="main-driver-settings"));
        capture("browser-menu-hierarchy");
        Step("load evening repair route",()=>{_browserPopup=false;BeginShellLoad(_shellMenu!.Sessions("outback-australia").First());});
        waitState(ShellStateKind.Driver,"evening repair route",4800);
        Step("freeze simulation and focus",()=>{_shellSettings.AutoPauseOnFocusLoss=false;PauseShell("repair review");_shellFocus=true;});
        Click("hud-quickdrive");waitFrames(2,"book dropdown");
        Check("book opens one QuickDrive entry before its options",()=>_quickDriveMenuOpen&&!_quickDriveOpen&&
            _shellControls.Count(c=>c.Id=="quickdrive-menu-entry")==1&&!DriverCameraPadVisible);
        capture("quickdrive-book-dropdown");
        Click("quickdrive-menu-entry");waitFrames(2,"QuickDrive options");
        Check("QuickDrive entry opens options and dismisses dropdown",()=>_quickDriveOpen&&!_quickDriveMenuOpen&&
            _shellControls.Any(c=>c.Id=="quick-close"));
        Click("quick-close");
        Step("assign real roster identities for two-row scroll check",()=>
        {
            var trains=_sim!.Trains.Where(t=>!t.Consumed&&
                t.Vehicles.Any(v=>v.Spec.OriginalDccDisabledByte==0)).Take(4).ToArray();
            for(int i=0;i<trains.Length;i++)AssignDriver(trains[i],_driverCatalog[i]);
            SelectActiveTrain(_sim.Trains.IndexOf(trains[0]));
        });
        Click("hud-driver");
        stepRaw("wait actual painted two-row roster",null,()=>_driverRosterVisibleRows==2,900);
        Check("expanded roster shows at most two drivers and scroll controls",()=>
            _driverRosterOpen&&_shellControls.Count(c=>c.Id.StartsWith("driver-roster-select-"))==2&&
            _shellControls.Any(c=>c.Id=="driver-roster-up")&&_shellControls.Any(c=>c.Id=="driver-roster-down"));
        capture("driver-roster-two-rows");
        Click("driver-roster-down");waitFrames(2,"second roster page");
        Check("roster arrows shift contents without closing selector",()=>_driverRosterOpen&&_driverRosterPage==1&&
            _shellControls.All(c=>c.Id!="driver-roster-select-0"));
        Click("hud-driver");
        Step("unassigned driver uses original question-mark asset",UnassignDriver);
        Check("driverless train has the original null-driver silhouette",()=>ActiveDriverPortrait()=="hud_ai_null_driver.png");
        capture("driver-unassigned");
        int selected=0;
        Step("temporarily inspect no-selected-train HUD state",()=>{selected=_consistIndex;_consistIndex=-1;LayoutShellControls();});
        Check("no active train hides telemetry and bottom driver controls",()=>!DriverHudVisible&&
            ActiveDriverPortrait() is null&&!_shellControls.Any(c=>c.Id is "hud-dcc" or "hud-driver"));
        capture("no-active-train");
        Step("restore selected train, its driver and dim headlights",()=>
        {
            SelectActiveTrain(selected);
            // The preceding driverless case intentionally hides its controls.
            // Subsequent real HUD Turnaround/save checks require a real driver.
            AssignDriver(_driverCatalog.Single(d=>d.Name=="Andrew"));
            SetHeadlightMode(true);
        });
        Check("dim is a per-train highbeam state",()=>ActiveShellTrain() is {Headlight:true,Highbeam:false}&&HeadlightDim);
        Step("set independent per-car lighting overrides before saving",()=>
        {
            Train train=ActiveShellTrain()!;
            train.DitchFlashing=true;
            train.Vehicles[0].Highbeam=true;
            train.Vehicles[0].DitchFlashing=false;
            train.Vehicles[0].HeadlightPower=false;
            // The original setters do not broadcast a repeated manager value.
            train.Highbeam=false;train.DitchFlashing=true;train.Headlight=true;
        });
        Check("repeated manager lighting state preserves car overrides",()=>
            ActiveShellTrain() is {Highbeam:false,DitchFlashing:true} t&&
            t.Vehicles[0].Highbeam&&!t.Vehicles[0].DitchFlashing&&!t.Vehicles[0].HeadlightPower);
        Step("save actual native continuation with dim state",()=>{if(!SaveShellSession())throw new InvalidOperationException("save failed");});
        Step("Save Game with existing slot opens naming surface first",RequestSaveShellSession);
        waitFrames(2,"save naming existing slot");
        Check("existing save no longer diverts to overwrite popup on entry",()=>_driverSaveNameOpen&&!DriverConfirmOpen&&
            _shellControls.Any(c=>c.Id=="save-name-accept"));
        capture("save-existing-name-dialog");
        byte[] saved=Array.Empty<byte>();
        Step("check replacement only on explicit accept",()=>{saved=File.ReadAllBytes(ShellSavePath);AcceptDriverSaveName();});
        Check("accept asks before replacing while retaining naming context",()=>DriverConfirmOpen&&_driverSaveNameOpen);
        Step("cancel replacement",CancelDriverConfirm);
        Check("cancel replacement leaves bytes and naming window intact",()=>!DriverConfirmOpen&&_driverSaveNameOpen&&
            File.ReadAllBytes(ShellSavePath).SequenceEqual(saved));
        Step("cancel naming and restore dim state",()=>{CancelDriverSaveName();ActiveShellTrain()!.Highbeam=true;LoadShellSession();});
        Check("saved dim state restores with native continuation",()=>ActiveShellTrain() is {Headlight:true,Highbeam:false});
        Check("native save restores manager flags and independent car overrides",()=>
            ActiveShellTrain() is {Highbeam:false,DitchFlashing:true} t&&
            t.Vehicles[0].Highbeam&&!t.Vehicles[0].DitchFlashing&&!t.Vehicles[0].HeadlightPower&&
            t.Vehicles.Skip(1).All(c=>!c.Highbeam&&c.DitchFlashing&&c.HeadlightPower));
        string[] facingOrder=Array.Empty<string>();
        Dictionary<string,TrackPose> facingPoses=new();
        Dictionary<string,byte> facingControls=new();
        int initialFacing=0;
        Step("retain physical state before actual HUD Turnaround",()=>
        {
            Train train=ActiveShellTrain()!;
            facingOrder=train.Vehicles.Select(c=>c.SourceKey).ToArray();
            facingPoses=train.Vehicles.ToDictionary(c=>c.SourceKey,c=>c.Pose);
            facingControls=train.Vehicles.ToDictionary(c=>c.SourceKey,c=>_sim!.PhysicalMembership!.ControlOrientation(c));
            initialFacing=train.Direction;
        });
        Click("hud-reverse");
        Check("HUD Turnaround reverses native roster and controls without moving bodies",()=>
            ActiveShellTrain() is {} train&&train.Direction==-initialFacing&&train.FrontVehicleIndex==0&&
            train.Vehicles.Select(c=>c.SourceKey).SequenceEqual(facingOrder.Reverse())&&
            train.Vehicles.All(c=>c.Pose.Equals(facingPoses[c.SourceKey])&&
                _sim!.PhysicalMembership!.ControlOrientation(c)==(facingControls[c.SourceKey]^1)));
        Step("save and restore after actual native Turnaround",()=>
        {
            if(!SaveShellSession())throw new InvalidOperationException("Turnaround save failed");
            LoadShellSession();
        });
        Check("ordinary save restores the reversed native member graph",()=>
            ActiveShellTrain() is {} train&&train.Direction==-initialFacing&&train.FrontVehicleIndex==0&&
            train.Vehicles.Select(c=>c.SourceKey).SequenceEqual(facingOrder.Reverse())&&
            train.Vehicles.All(c=>c.Pose.Equals(facingPoses[c.SourceKey])&&
                _sim!.PhysicalMembership!.ControlOrientation(c)==(facingControls[c.SourceKey]^1)));
        Click("hud-reverse");
        Check("second HUD Turnaround restores member order and control orientation",()=>
            ActiveShellTrain() is {} train&&train.Direction==initialFacing&&
            train.Vehicles.Select(c=>c.SourceKey).SequenceEqual(facingOrder)&&
            train.Vehicles.All(c=>c.Pose.Equals(facingPoses[c.SourceKey])&&
                _sim!.PhysicalMembership!.ControlOrientation(c)==facingControls[c.SourceKey]));
        Step("frame a real vehicle for selection",()=>
        {
            var train=_sim!.Trains.First(t=>!t.Consumed&&t.Vehicles.Count>0&&_sim.Trains.IndexOf(t)!=_consistIndex);
            var v=train.Vehicles[0];var c=_scene!.Consists[v.SourceConsistIndex];var part=c.Parts[c.VehiclePartStarts[v.SourceVehicleIndex]];
            Vector3 centre=Vector4.TransformRow(new Vector4((part.LocalMin+part.LocalMax)*.5f,1),part.Model).Xyz;
            _driverCameraMode="Selection render fixture";ExitFreeCamera();
            _camera!.Position=centre+new Vector3(22,10,22);_camera.LookAt(centre);
            _pointerRouter.Clear();_pointerRouter.FixtureMode=true;
        });
        Train? picked=null;
        Step("pick the drawn train and select through a real tap",()=>
        {
            Vector2 p=new(ClientSize.X*.5f,ClientSize.Y*.5f);
            TryPickDriverTrain(p,out picked);Pointer(PointerPhase.Down,p);Pointer(PointerPhase.Up,p);
        });
        Check("world train tap selects the current owner of that drawn car",()=>picked is not null&&ReferenceEquals(ActiveShellTrain(),picked));
        Step("reset pointer after selection",()=>{_pointerRouter.Clear();_pointerRouter.FixtureMode=false;SelectDriverCamera("Chase view");});
        capture("telemetry-new-android-font");

        Vector2 ground=default;Vector3 pivot=default,destination=default;float yaw=0;
        Step("enter ground roaming with obsolete preferences deliberately enabled",()=>
        {
            SelectDriverCamera("Free roaming view");_shellSettings.FreeCameraKeyboardFly=true;_shellSettings.SwapFreeCameraMouseButtons=true;
            _cameraService.SetCameraAngle(_camera!.Yaw,-.65f,1);_cameraService.ApplyTo(_camera);AdoptNativeRoamingPose();
            _pointerRouter.Clear();_pointerRouter.FixtureMode=true;_shellClickConsumed=false;
            ground=new(ClientSize.X*.6f,ClientSize.Y*.7f);pivot=_nativeRoamingCamera.CurrentGroundPivot;
            Pointer(PointerPhase.Down,ground,button:PointerButton.Secondary);destination=_nativeRoamingCamera.DesiredGroundPivot;
            PublishNativeRoamingCamera(.1f);
        });
        Check("right press selects actual ground and moves without mouse delta",()=>_nativeRoamingCamera.TravelEnabled&&
            (_nativeRoamingCamera.CurrentGroundPivot-pivot).Length>.01f&&destination!=pivot);
        Step("release selected destination",()=>{Pointer(PointerPhase.Up,ground,button:PointerButton.Secondary);pivot=_nativeRoamingCamera.CurrentGroundPivot;PublishNativeRoamingCamera(.1f);});
        Check("click release retains and approaches the clicked destination",()=>_nativeRoamingCamera.TravelEnabled&&
            _nativeRoamingCamera.DesiredGroundPivot==destination&&(_nativeRoamingCamera.CurrentGroundPivot-pivot).Length>.001f);
        Step("opposed look axes cancel despite legacy fly preference",()=>
        {CancelFreeCameraGesture();pivot=_nativeRoamingCamera.CurrentGroundPivot;yaw=_nativeRoamingCamera.Yaw;ApplyFreeCameraMovement(new(true,true,true,true,true,true,true),.1f);});
        Check("opposed look axes do not move or turn ground-roaming pivot",()=>_nativeRoamingCamera.CurrentGroundPivot==pivot&&_nativeRoamingCamera.Yaw==yaw);
        Step("test touch uses the same ground-target consumer",()=>
        {_pointerRouter.Clear();_shellClickConsumed=false;Pointer(PointerPhase.Down,ground,PointerSource.Touch);destination=_nativeRoamingCamera.DesiredGroundPivot;Pointer(PointerPhase.Up,ground,PointerSource.Touch);});
        Check("touch tap retains a terrain destination",()=>_nativeRoamingCamera.TravelEnabled&&_nativeRoamingCamera.DesiredGroundPivot==destination);
        Step("verify native distance-proportional rate",()=>
        {
            var near=new NativeRoamingCamera();var far=new NativeRoamingCamera();
            near.Adopt(new Vector3(0,20,20),-MathF.PI/2,-.5f,Vector3.Zero);far.Adopt(new Vector3(0,20,20),-MathF.PI/2,-.5f,Vector3.Zero);
            near.SetTarget(new Vector3(10,0,0));far.SetTarget(new Vector3(20,0,0));near.Tick(.1f,(_,_)=>0);far.Tick(.1f,(_,_)=>0);
            RecordShellCheck("farther target moves faster under recovered native rate",far.CurrentGroundPivot.Length>near.CurrentGroundPivot.Length*1.9f,null);
        });
        Step("Rotate keyboard holds its compass pivot",()=>
        {EnterFreeCameraLockedLook();pivot=_nativeRoamingCamera.CurrentGroundPivot;yaw=_nativeRoamingCamera.Yaw;ApplyFreeCameraMovement(new(false,false,false,true,false,false,false),.1f);});
        Check("Rotate keyboard turns around a fixed pivot",()=>_nativeRoamingCamera.CurrentGroundPivot==pivot&&_nativeRoamingCamera.Yaw!=yaw);
        Step("return to Move and test terrain height",()=>
        {
            EnterFreeCameraRoaming();Vector3 p=_nativeRoamingCamera.CurrentGroundPivot;
            float best=TerrainHeightAt(p.X,p.Z)??p.Y;
            for(int x=-200;x<=200;x+=20)for(int z=-200;z<=200;z+=20)
                if(TerrainHeightAt(p.X+x,p.Z+z) is float y&&y>best){best=y;destination=new Vector3(p.X+x,y,p.Z+z);}
            if(destination.Y<best)destination=new Vector3(p.X,best,p.Z);
            _nativeRoamingCamera.SetTarget(destination);PlaceFreeRoamCompassAt(destination);
            for(int i=0;i<100;i++)PublishNativeRoamingCamera(.1f);
        });
        Check("hill target retains actual terrain height and camera clearance",()=>
            TerrainHeightAt(destination.X,destination.Z) is float y&&MathF.Abs(destination.Y-y)<.01f&&
            _camera!.Position.Y>=y+.9f&&MathF.Abs(FreeRoamCompassPosition.Y-y)<.1f);
        capture("roaming-terrain-height");
        Step("finish pointer fixture",()=>{_pointerRouter.Clear();_pointerRouter.FixtureMode=false;});
        Click("hud-camera");waitFrames(2,"camera menu");
        Check("menu takeover stops travel and hides maneuver buttons",()=>!_nativeRoamingCamera.TravelEnabled&&
            !_shellControls.Any(c=>c.Id is "hud-free-move" or "hud-free-look"));
        capture("camera-menu-no-maneuver-buttons");
    }
}
