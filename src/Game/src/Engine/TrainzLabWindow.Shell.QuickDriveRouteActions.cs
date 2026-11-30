using System.Security.Cryptography;
using System.Text.Json;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private sealed record RouteActionsReceipt(string Map,string Profile,string SaveSha256,uint DeletedManager,
        string RetainedDriver,uint LiveClone,string LiveDriver,string LiveVehicle,int OriginCount);

    /// <summary>Actual local UI, physical manager owners and ordinary saves.
    /// The cold variant only consumes the exact retained warm inputs.</summary>
    private void BuildQuickDriveRouteActionsScenario(bool cold)
    {
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=1800)
            =>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        void Capture(string name)=>Step("capture "+name,()=>_shellPendingCapture=name,()=>_shellPendingCapture is null);
        string HashSave()=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(ShellSavePath))).ToLowerInvariant();
        // Input/owner acceptance uses the actual desktop client. Reference-size
        // measurements use CaptureUiReference74's FBO, not a monitor resize.
        Step("route actions viewport",()=>ShellResize(ClientSize.X,ClientSize.Y),
            ()=>ClientSize.X>0&&ClientSize.Y>0&&ShellUiW>0&&ShellUiH>0);
        foreach(var profile in new[]{("outback-australia","447264-100021"),("british-midlands","447264-100011"),("usa-city-and-country","447264-100007")})
        {
            string map=profile.Item1,id=profile.Item2;
            string receiptPath=Path.Combine(_options.StateDir??".","current-route-actions-"+map+".json");
            NativeQuickDriveRouteTarget? original=null,firstClone=null,liveClone=null;
            DriverAssignment? retained=null,liveDriver=null;Train? copy=null;
            string descriptorHash="";NativeTrackCoordinate placement=default;
            RouteActionsReceipt? receipt=null;TrainSim? prior=null;int appCount=0;
            void Check(string name,Func<bool> predicate)=>Step("assert "+name+" "+map,()=>RecordShellCheck(name+" "+map,predicate(),
                JsonSerializer.Serialize(new{notice=_driverNotice,message=_shellMessage,refusal=_sim?.NativeWorldRefusal,host=_gslHost?.Status})));
            void Show(NativeQuickDriveRouteTarget target)
            {
                OpenQuickDriveOptions();_quickDriveTab=1;_quickDriveTipsDismissed=true;_quickDriveTipOpen=false;
                var rows=BuildConsistPageRows();int at=rows.FindIndex(row=>ReferenceEquals(row.Target.Manager,target.Manager));
                if(at<0)throw new InvalidDataException("No actual current-manager row.");
                _quickDriveConsistsScroll=rows.Take(at).Sum(row=>row.H);LayoutShellControls();
            }
            string RowId(NativeQuickDriveRouteTarget target)=>"quick-consist-"+BuildConsistPageRows().Single(row=>ReferenceEquals(row.Target.Manager,target.Manager)).Index;
            void Place()
            {
                var route=_sim!.AuthoredGeometry!.Route;
                foreach(var key in route.Source.Links.Keys.OrderByDescending(key=>route.Route.TryLength((int)key,out float length)?length:0))
                {
                    if(!route.Route.TryLength((int)key,out float length))continue;
                    var coordinate=new NativeTrackCoordinate((int)key,length*.75f,false);
                    try{_=NativeQuickDrivePlacement.Prepare(_sim,_scene!.Assets,_quickDrivePlacementRoute!,coordinate,_quickDrivePlacementForward);}
                    catch(InvalidDataException){continue;}
                    HandleQuickDrivePlacementTrackClick(coordinate);placement=coordinate;
                    if(_quickDriveLastPlacedTrain is null)throw new InvalidDataException(_quickDrivePlacementComment+" "+_driverNotice);
                    copy=_quickDriveLastPlacedTrain;return;
                }
                throw new InvalidDataException("No original source track accommodates this route descriptor.");
            }
            Step("load route actions "+map,()=>BeginShellLoad(_shellMenu!.Sessions(map).Single(session=>session.AuthoredProfileId==id)));
            Step("wait source route actions "+map,done:()=>_shellState==ShellStateKind.Driver&&_gslHost is{Available:true},max:4800);
            if(!cold)Step("wait original authored driver setup completion "+map,done:()=>
            {
                if(_gslHost!.IsInProcess83)
                    return _gslHost.DirectSessionRuntime83 is{}direct&&direct.Sessions.TryGetValue(id,out var session)&&
                        session.Rules.Values.Single(r=>r.ClassName=="DriverSetupRule").State==CompiledSessionRuleState83.Ended;
                using var runtime=JsonDocument.Parse(_gslHost.CaptureSessionRuntime());
                var setup=runtime.RootElement.GetProperty("ruleStates").EnumerateArray()
                    .Where(row=>row.GetProperty("className").GetString()=="DriverSetupRule").ToArray();
                // Original ScenarioBehavior.SetComplete changes bit1 of the
                // retained stateFlags. DriverSetup calls it only after its
                // initial remove/create loop and CharactersDone publication.
                return setup.Length==1&&setup[0].GetProperty("fields").GetProperty("stateFlags").TryGetInt32(out int flags)&&(flags&2)!=0;
            });
            Step("pause route actions "+map,()=>PauseShell("current-route actions acceptance"));
            if(cold)
            {
                Step("restore exact route action input "+map,()=>
                {
                    receipt=JsonSerializer.Deserialize<RouteActionsReceipt>(File.ReadAllText(receiptPath))??throw new InvalidDataException("Missing route action receipt.");
                    if(receipt.Map!=map||receipt.Profile!=id||receipt.SaveSha256!=HashSave())throw new InvalidDataException("Cold route input differs.");
                    prior=_sim;LoadShellSession();
                    liveClone=_sim!.QuickDriveRouteTargets().SingleOrDefault(target=>target.ManagerIdentity==receipt.LiveClone);
                });
                Check("fresh ordinary route restore installs a different native world",()=>!ReferenceEquals(prior,_sim)&&_nativeSession is{Suspended:false,Origin:NativeNormalSessionOrigin.Restored});
                Check("fresh restore retains actual native clone and source actor",()=>liveClone?.Manager is NativeManagerClone&&
                    _sim!.QuickDriveRouteDriver(liveClone) is{} actor&&actor.IdentityKey==receipt!.LiveDriver&&actor.VehicleKey==receipt.LiveVehicle);
                Check("fresh restore retains deleted-target actor without reviving target",()=>_sim!.NativeDrivers.Drivers.Any(d=>d.IdentityKey==receipt!.RetainedDriver)&&
                    !_sim.QuickDriveRouteTargets().Any(target=>target.ManagerIdentity==receipt!.DeletedManager));
                Check("fresh restore validates every captured parent model",()=>_sim!.QuickDriveOrigins.Count==receipt!.OriginCount&&_sim.QuickDriveOrigins.Keys.All(_sim.ValidateQuickDriveVehicleOrigin));
                Step("select fresh native clone row "+map,()=>{Show(liveClone!);ShellSyntheticClick(RowId(liveClone!));});
                Check("fresh native clone UI retains exact source driver",()=>HasSelectedNativeRouteManager&&ActiveUiDriver()?.IdentityKey==receipt!.LiveDriver&&
                    DriverHudVisible&&ActiveDriverPortrait()==ActiveUiDriver()?.Portrait);
                Check("fresh input remains unchanged",()=>HashSave()==receipt!.SaveSha256);
                Check("fresh source runtime remains strict",()=>_gslHost is{Available:true,NativeDriverCallsRefused:0,NativeControlIdentityRefusals:0}&&_gslHost.VmErrors.Count==0);
                Capture("current-route-actions-"+map+"-cold");
                continue;
            }
            Step("capture original route through real Clone link "+map,()=>
            {
                original=_sim!.QuickDriveRouteTargets().First(target=>target.Manager is Train train&&train.Vehicles.Count>=3&&train.Vehicles.Count(car=>car.Spec.Powered)>=2);
                var unused=FindQuickDriveDriver()??throw new InvalidDataException("No unused original driver asset.");
                if(!_gslHost!.CreateDriver(unused.Kuid,out retained,out string? error))throw new InvalidDataException(error);
                Show(original);ShellSyntheticClick(RowId(original)+"-clone");
                descriptorHash=_quickDrivePlacementRoute!.Origin.DescriptorSha256;
            });
            Check("Clone opens actual placement with route provenance",()=>QuickDrivePlacementCatching&&_quickDrivePlacementConsist?.Kuid==""&&_quickDrivePlacementRoute is not null);
            Check("unassigned source actor still occupies its asset",()=>retained is{VehicleKey:null}&&FindQuickDriveDriver()?.Kuid!=retained.Kuid);
            Step("native membership change after immutable capture "+map,()=>
            {
                if(!_sim!.TrySplitQuickDriveRouteConsist(original!,1,out string error))throw new InvalidDataException(error);
                firstClone=_sim.QuickDriveRouteTargets().Last(target=>target.Manager is NativeManagerClone&&
                    _sim.TryQuickDriveRouteMembers(target,out var members)&&members.Count>=2&&members.Any(car=>car.Spec.Powered));
                AssignQuickDriveRouteDriver(firstClone,retained!);
                if(_sim.QuickDriveRouteDriver(firstClone)?.IdentityKey!=retained!.IdentityKey)throw new InvalidDataException(_driverNotice);
                int wire=_sim.Trains.Count+_sim.ActiveCloneManagers.Where(_sim.IsSplitCloneActive).ToList().IndexOf((NativeManagerClone)firstClone.Manager);
                _gslHost!.SendControl(wire,dcc:-.125f,autopilotMode:NativeTrainControl.Manual);
            });
            Step("wait producing clone control request "+map,done:()=>
            {
                // The paused outer update deliberately stops before its normal
                // Poll. Drain the actual async reply without a VM/world tick or
                // applying controls; application remains after the slot shift.
                _gslHost!.Poll();
                return _gslHost.Controls.Any(control=>control.NativeIdentity==firstClone!.ManagerIdentity&&control.Dcc== -.125f);
            });
            Check("captured descriptor survives real membership change",()=>_quickDrivePlacementRoute!.Origin.DescriptorSha256==descriptorHash&&
                _quickDrivePlacementRoute.Origin.Vehicles.Count>((NativeManagerClone)firstClone!.Manager).Members.Count);
            Step("place full captured route after clone wire slot "+map,()=>{appCount=_sim!.Trains.Count;Place();ApplyTrainControls();});
            Check("route factory appends fresh manager without borrowed driver",()=>copy is{Consumed:false,Driver:not null}&&_sim!.Trains.Count==appCount+1&&
                copy.Driver.IdentityKey!=retained!.IdentityKey&&copy.Driver.Kuid!=retained.Kuid&&copy.NativeIdentity!=original!.ManagerIdentity);
            Check("retained produced control follows canonical clone after append",()=>copy!.VmDccThrottle!= -.125f&&
                ((NativeManagerClone)firstClone!.Manager).State.Reverser==0&&((NativeManagerClone)firstClone.Manager).State.Demand==.125f);
            Check("new route cars have validated immutable provenance",()=>copy!.Vehicles.All(_sim!.ValidateQuickDriveVehicleOrigin)&&
                copy.Vehicles.All(car=>car.SourceConsistIndex==copy.ConsistIndex)&&_sim.QuickDriveOrigins[copy.Vehicles[0]].Route?.DescriptorSha256==descriptorHash);
            Step("stop source clone and close placement "+map,()=>
            {
                SelectQuickDriveRouteTarget(firstClone!);SetDriverDcc(0);CloseQuickDrivePlacement();ResumeShell("deliver real OperationsComplete");
            });
            Step("wait compiled placement completion "+map,done:()=>!_quickDriveReopenPending&&_quickDriveOpen&&_sim!.QuickDriveRouteSpeed(firstClone!)<=.01f,max:2400);
            Step("pause and open actual clone Driver modal "+map,()=>
            {PauseShell("typed native modal acceptance");Show(firstClone!);ShellSyntheticClick(RowId(firstClone!)+"-driver");});
            Check("native clone Driver link retains exact target",()=>SelectDriverModalOpen&&ReferenceEquals(_selectDriverRouteTarget?.Manager,firstClone!.Manager));
            Step("select retained actual source driver "+map,()=>
            {
                var rows=BuildDriverPageRows();int at=rows.FindIndex(row=>ReferenceEquals(row.Driver,retained));
                if(at<0)throw new InvalidDataException("The retained source actor has no actual roster row.");
                _selectDriverScroll=rows.Take(at).Sum(row=>row.H);LayoutShellControls();
                if(!ActivateSelectDriverRow(retained!.Name))throw new InvalidDataException("The actual source actor row was not clickable.");
            });
            Step("select actual native clone row "+map,()=>{Show(firstClone!);ShellSyntheticClick(RowId(firstClone!));});
            Check("native clone selection has its own HUD and portrait",()=>HasSelectedNativeRouteManager&&DriverHudVisible&&
                ActiveUiDriver()?.IdentityKey==retained!.IdentityKey&&ActiveDriverPortrait()==retained.Portrait&&_driverCameraMode=="Chase view");
            Step("probe actual clone gentle-stop owner without advancing physics "+map,()=>
            {
                var clone=(NativeManagerClone)firstClone!.Manager;
                byte hold=clone.State.Hold,sourceHold=clone.Source.Physics.EngineControls.Graph.State.Hold;
                uint speed=BitConverter.SingleToUInt32Bits(clone.State.SignedSpeed);
                bool applied;
                try
                {
                    clone.State.Hold=0; // Explicit component input on this real admitted clone.
                    _sim!.NativeDrivers.Apply("gentle-stop",JsonSerializer.SerializeToElement(new{nativeIdentity=clone.ManagerIdentity}));
                    applied=clone.State.Hold==1&&clone.Source.Physics.EngineControls.Graph.State.Hold==sourceHold&&
                        BitConverter.SingleToUInt32Bits(clone.State.SignedSpeed)==speed;
                }
                finally{clone.State.Hold=hold;}
                RecordShellCheck("canonical clone gentle-stop sets its own Hold without speed reset "+map,applied,
                    "Actual installed clone graph; explicit Hold=0 input restored before the next simulation frame.");
            });
            Step("native source queue through its existing owner "+map,()=>MutateDriverQueue(retained!,"wait"));
            Check("native selected source queue paints its actual command",()=>DriverOrderItems().Count==retained!.Commands.Count&&retained.Commands.Count>0);
            Step("native clone Turnaround through real HUD "+map,()=>ShellSyntheticClick("hud-reverse"));
            Check("native clone Turnaround keeps original manager identity",()=>_quickDriveNativeSelection?.ManagerIdentity==firstClone!.ManagerIdentity&&
                _sim!.NativeManagerIdentityOf(SelectedNativeRouteCameraVehicle()!)==firstClone.ManagerIdentity);
            Step("restore original native facing through HUD "+map,()=>ShellSyntheticClick("hud-reverse"));
            Step("frame drawn native car for real pointer selection "+map,()=>
            {
                var car=SelectedNativeRouteCameraVehicle()!;var group=_scene!.Consists[car.SourceConsistIndex];
                var part=group.Parts[group.VehiclePartStarts[car.SourceVehicleIndex]];
                var centre=Vector4.TransformRow(new Vector4((part.LocalMin+part.LocalMax)*.5f,1),part.Model).Xyz;
                _driverCameraMode="Route selection fixture";ExitFreeCamera();_camera!.Position=centre+new Vector3(22,10,22);_camera.LookAt(centre);
                _pointerRouter.Clear();_pointerRouter.FixtureMode=true;
            });
            Step("tap actual drawn native clone "+map,()=>
            {
                Vector2 pixel=new(ClientSize.X*.5f,ClientSize.Y*.5f);
                _pointerRouter.EnqueueFixture(PointerPhase.Down,pixel);_pointerRouter.Poll(_shellWall.Elapsed.TotalSeconds);
                HandleUiPointer(UiPointer,true,true);
                _pointerRouter.EnqueueFixture(PointerPhase.Up,pixel);_pointerRouter.Poll(_shellWall.Elapsed.TotalSeconds+.1);
                HandleUiPointer(UiPointer,false,false);_pointerRouter.Clear();_pointerRouter.FixtureMode=false;
            });
            Check("real drawn-car tap selects actual native manager",()=>_quickDriveNativeSelection?.ManagerIdentity==firstClone!.ManagerIdentity&&_driverCameraMode=="Chase view");
            Step("open native marker mode "+map,()=>ShellSyntheticClick("hud-decouple"));
            Step("wait actually painted native marker "+map,done:()=>DecoupleModeActive&&_couplerMarkers.Count>0,max:600);
            Step("hit actual native clone coupling marker "+map,()=>ShellSyntheticClick("coupler-marker-"+_couplerMarkers[0].Cut));
            Check("native clone marker calls original endpoint and closes mode",()=>LastMarkerSplitEndpointDelta>0&&LastMarkerSplitPath=="native-0x5437ec"&&!DecoupleModeActive);
            Step("split placed original capture into another actual native manager "+map,()=>
            {
                var copyTarget=new NativeQuickDriveRouteTarget(_sim!,copy!,copy!.NativeIdentity);
                if(!_sim!.TrySplitQuickDriveRouteConsist(copyTarget,1,out string error))throw new InvalidDataException(error);
                liveClone=_sim.QuickDriveRouteTargets().Last(target=>target.Manager is NativeManagerClone&&
                    !ReferenceEquals(target.Manager,firstClone!.Manager)&&_sim.TryQuickDriveRouteMembers(target,out var members)&&members.Any(car=>car.Spec.Powered));
                var definition=FindQuickDriveDriver()??throw new InvalidDataException("No source driver remains for native cold acceptance.");
                if(!_gslHost!.CreateDriver(definition.Kuid,out liveDriver,out string? createError))throw new InvalidDataException(createError);
                AssignQuickDriveRouteDriver(liveClone,liveDriver!);
            });
            Step("open actual current clone Delete confirmation "+map,()=>{Show(firstClone!);ShellSyntheticClick(RowId(firstClone!)+"-delete");});
            Check("Delete requires confirmation without immediate release",()=>QuickDriveDeleteConfirmationOpen&&_sim!.TryQuickDriveRouteMembers(firstClone!,out _));
            Step("cancel actual deletion "+map,()=>ShellSyntheticClick("quick-route-delete-cancel"));
            Check("cancel retains exact target and source actor",()=>!QuickDriveDeleteConfirmationOpen&&_sim!.TryQuickDriveRouteMembers(firstClone!,out _)&&_sim.NativeDrivers.Drivers.Contains(retained!));
            Step("reopen deletion for close "+map,()=>{Show(firstClone!);ShellSyntheticClick(RowId(firstClone!)+"-delete");});
            Step("close actual deletion "+map,()=>ShellSyntheticClick("quick-route-delete-close"));
            Check("close retains current manager",()=>!QuickDriveDeleteConfirmationOpen&&_sim!.TryQuickDriveRouteMembers(firstClone!,out _));
            Step("reopen deletion for confirmation "+map,()=>{Show(firstClone!);ShellSyntheticClick(RowId(firstClone!)+"-delete");});
            Step("confirm exact native clone deletion "+map,()=>ShellSyntheticClick("quick-route-delete-confirm"));
            Check("confirm removes only target and retains its source actor",()=>!_sim!.TryQuickDriveRouteMembers(firstClone!,out _)&&
                _sim.NativeDrivers.Drivers.Contains(retained!)&&_sim.TryQuickDriveRouteMembers(liveClone!,out _)&&
                _sim.QuickDriveRouteDriver(liveClone!)?.IdentityKey==liveDriver!.IdentityKey);
            Step("save ordinary route action world "+map,()=>
            {
                prior=_sim;if(!SaveShellSession())throw new InvalidDataException(_shellMessage);
                receipt=new(map,id,HashSave(),firstClone!.ManagerIdentity,retained!.IdentityKey,liveClone!.ManagerIdentity,
                    liveDriver!.IdentityKey,liveDriver.VehicleKey!,_sim!.QuickDriveOrigins.Count);
                File.WriteAllText(receiptPath,JsonSerializer.Serialize(receipt,new JsonSerializerOptions{WriteIndented=true}));
                LoadShellSession();liveClone=_sim!.QuickDriveRouteTargets().Single(target=>target.ManagerIdentity==receipt.LiveClone);
            });
            Check("ordinary restore preserves canonical clone driver and retirement",()=>!ReferenceEquals(prior,_sim)&&_nativeSession is{Suspended:false}&&
                _sim!.QuickDriveRouteDriver(liveClone!)?.IdentityKey==receipt!.LiveDriver&&
                _sim.NativeDrivers.Drivers.Any(d=>d.IdentityKey==receipt.RetainedDriver)&&!_sim.QuickDriveRouteTargets().Any(t=>t.ManagerIdentity==receipt.DeletedManager));
            Check("ordinary restore keeps every route model parent valid",()=>_sim!.QuickDriveOrigins.Keys.All(_sim.ValidateQuickDriveVehicleOrigin));
            Check("actual source runtime has no errors or identity refusals",()=>_gslHost is{Available:true,NativeDriverCallsRefused:0,NativeControlIdentityRefusals:0}&&_gslHost.VmErrors.Count==0);
            Step("select restored actual native clone "+map,()=>{Show(liveClone!);ShellSyntheticClick(RowId(liveClone!));});
            Capture("current-route-actions-"+map+"-warm-restored");
        }
    }
}
