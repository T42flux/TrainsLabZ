using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private sealed record CouplerWindowReceipt120(int Process,string Assembly,string SaveSha,string StaticsSha,
        string Vehicle,uint VehicleIdentity,uint Manager,int Coupling,int Decoupling,byte Show,string[] Members,string[] Topology);

    // Finite acceptance through current production callbacks. Existing/external
    // watchdogs own time; building this queue does not start an elapsed timer.
    private void BuildCouplerGlobal120Scenario(bool cold)
    {
        const string profile="447264-100028";string directory=_options.StateDir??".";
        string save=Path.Combine(directory,"coupler-global120-save.json"),receiptFile=Path.Combine(directory,"coupler-global120-receipt.json");
        Train? original=null,queueTrain=null;DriverAssignment? sourceDriver=null,queueDriver=null;
        TrainVehicle? lead=null,peer=null,cloneLead=null,saveCar=null;NativeCouplerSceneEnd119? pressedEnd=null,nestedEnd=null;
        NativeManagerClone? firstClone=null;object? savedManager=null;int changedAt=-1;var evidence=new List<object>();CouplerWindowReceipt120? receipt=null;
        string Hash(string text)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();
        string FileHash(string path)=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();
        void Require(bool ok,string why){if(!ok)throw new InvalidDataException(why);}
        void Check(string label,bool ok,string? detail=null){RecordShellCheck(label,ok,detail);evidence.Add(new{label,ok,detail});Retain("progress");}
        void Step(string label,Action? run=null,Func<bool>? done=null,int max=600)=>_shellSteps.Enqueue(new(){Name=label,Run=run,Done=done,MaxFrames=max});
        NativeProductionWorld.Manager Manager(TrainVehicle car)=>_sim!.NativeWorld!.Managers.Single(manager=>manager.Members.Contains(car));
        TrainVehicle Car(string key)=>_sim!.NativeWorld!.MovementWorldOrder.Single(car=>car.SourceKey==key);
        NativeCouplerSceneEnd119 End(TrainVehicle car,TrainVehicle other,bool connected)=>_sim!.NativeCouplerScene119().Single(end=>ReferenceEquals(end.Vehicle,car)&&ReferenceEquals(end.Peer,other)&&end.Connected==connected);
        void Api(string method,uint? manager,string? vehicle,int value)=>Require(JsonSerializer.SerializeToElement(_gslHost!.InvokeOriginalCouplerApi119(method,manager,vehicle,value)).GetProperty("status").GetString()=="Applied","Canonical source API refused "+method);
        void Relayout(){LayoutShellControls();changedAt=_shellFrame;}
        void Aim(NativeCouplerSceneEnd119 end)
        {
            Require(TryNativeCouplerMarkerCentre119(end,out var point),"No actual displayed a.lim* body frame for "+end.Vehicle.SourceKey);
            _driverCameraMode="Free roaming view";TeleportCamera(point,new Vector3(12,5,12));Relayout();
        }
        CouplerMarker Marker(NativeCouplerSceneEnd119 end)=>_couplerMarkers.Single(marker=>marker.NativeEnd is{}row&&ReferenceEquals(row.Vehicle,end.Vehicle)&&ReferenceEquals(row.Peer,end.Peer)&&row.End==end.End&&row.Connected==end.Connected);
        void Click(NativeCouplerSceneEnd119 end)
        {
            Relayout();ObserveUi("before-real-marker-click",end);
            Require(!DriverUiOwnsInput&&!SourceHelpOwnsInput78,"Another actual UI owner blocks the marker; see ui-diagnostics.");
            Require(_shellControls.Any(control=>control.Id==NativeCouplerControlId119(end)),"No real retained marker control; see ui-diagnostics.");
            ShellSyntheticClick(NativeCouplerControlId119(end));
        }
        void Pointer(Vector2 point,bool pressed,bool down){_uiFixturePointer=point;_uiFixtureDown=down;HandleUiPointer(point,pressed,down);}
        void ClearPointer(){_uiFixturePointer=null;_uiFixtureDown=null;_uiPressedControl=_uiPressActivatedControl=null;}
        void PumpDriverReferences(){foreach(var manager in _sim!.NativeWorld!.Managers.ToArray())if(manager.DeferredReady())manager.Deferred();}
        void Capture(string label){if(Environment.GetEnvironmentVariable("TRAINZLAB_COUPLER_CAPTURE120")=="1")Step("reference-sized "+label,()=>CaptureUiReference74(label));}
        void Retain(string phase)=>File.WriteAllText(Path.Combine(directory,"coupler-global120-"+phase+".json"),JsonSerializer.Serialize(new{process=Environment.ProcessId,assembly=FileHash(typeof(TrainzLabWindow).Assembly.Location),phase,evidence,
            qualification="Actual current source Window/physical managers/marker callbacks/audio request/save owners. Declared network permission word isolates its original no-op gate. Synthetic widget dispatch and retained pointer samples are not OS touch, audible or measured original raster parity."},new JsonSerializerOptions{WriteIndented=true}));
        void ObserveUi(string phase,NativeCouplerSceneEnd119? target=null)
        {
            string? id=target is null?null:NativeCouplerControlId119(target);
            evidence.Add(new{phase,frame=_shellFrame,state=_shellState.ToString(),logicalWidth=ShellUiW,logicalHeight=ShellUiH,
                DriverUiOwnsInput,DriverOtherUiOwnsInput,SourceHelpOwnsInput78,SessionBrowserOwnsInput83,GameplayAwardOwnsInput83,
                _quickDriveOpen,_quickDriveMinimized,_quickDriveTipOpen,pendingSourceHelp=_quickDriveHelpQueue111.Count,
                _driverMenuOpen,_driverCameraOpen,_driverToolsOpen,_driverHelpOpen,_driverRosterOpen,_driverCommandMenuOpen,
                _driverSettingsOpen,_shellSettingsOpen,_driverSaveNameOpen,DriverConfirmOpen,
                target=id,vehicle=target?.Vehicle.SourceKey,peer=target?.Peer.SourceKey,end=target?.End,
                allowed=target?.Allowed,connected=target?.Connected,
                activeControlIds=_shellControls.Select(c=>c.Id).ToArray(),backdropControlIds=_driverBackdropControls.Select(c=>c.Id).ToArray(),
                controls=_shellControls.Where(c=>id is null||c.Id==id).Select(c=>new{c.Id,c.Enabled,c.HitOnly,c.X,c.Y,c.W,c.H,callback=c.OnClick is not null}).ToArray(),
                markerIds=_couplerMarkers.Select(m=>m.NativeEnd is{}e?NativeCouplerControlId119(e):null).ToArray(),
                markers=_couplerMarkers.Where(m=>m.NativeEnd is{}e&&id==NativeCouplerControlId119(e)).Select(m=>new{point=new[]{m.Screen.X,m.Screen.Y},m.WidthPx,m.SizePx,m.Depth,m.Alpha}).ToArray(),
                endpointCalls=_sim?.CouplerBreakEndpointCalls,queued=_queuedDecouple is not null,queuedIndex=_queuedDecouple?.Driver.Index});
            Retain("ui-diagnostics");
        }
        void AcceptSourceHelp(string label)=>Step(label,done:()=>
        {
            if(!_quickDriveTipOpen)return _quickDriveHelpQueue111.Count==0;
            LayoutShellControls();ObserveUi("before-ordinary-source-help-accept");
            Require(_shellControls.Any(c=>c.Id=="quick-tip-accept"),"Original source-help accept control is missing; see ui-diagnostics.");
            ShellSyntheticClick("quick-tip-accept");
            return !_quickDriveTipOpen&&_quickDriveHelpQueue111.Count==0;
        },max:30);
        string[] Topology()
        {
            // Read physical peers directly: the scene marker list intentionally
            // suppresses some ends and cannot prove reciprocal saved topology.
            var sim=_sim!;var cars=sim.NativeWorld!.MovementWorldOrder;
            var identities=cars.ToDictionary(car=>car.SourceGeometry!.Motion,car=>car.SourceKey);
            return cars.Select(car=>
            {
                var motion=car.SourceGeometry!.Motion;
                string front=motion.Front is{}f?identities[f]:"<none>",rear=motion.Rear is{}r?identities[r]:"<none>";
                return car.SourceKey+":"+sim.NativeManagerIdentityOf(car)+":"+front+":"+motion.FrontConnected+":"+rear+":"+motion.RearConnected;
            }).OrderBy(value=>value,StringComparer.Ordinal).ToArray();
        }
        void CheckSavedWorldPhysics(string phase)
        {
            var saved=SnapshotStore.Load(save,out string error)??throw new InvalidDataException(error);
            var current=_sim!.NativeWorld!.MovementWorldOrder.ToDictionary(car=>car.SourceKey,StringComparer.Ordinal);
            var rows=saved.Trains.SelectMany(train=>train.Vehicles.Select((car,index)=>new{Car=car,Key=car.SourceConsistIndex+":"+car.SourceVehicleIndex,
                Physics=train.VehicleDynamics is{}physics&&index<physics.Length?physics[index]:null})).ToArray();
            var keys=rows.Select(row=>row.Key).ToArray();var missing=current.Keys.Except(keys).ToArray();var extra=keys.Except(current.Keys).ToArray();
            bool complete=rows.Length==current.Count&&keys.Distinct(StringComparer.Ordinal).Count()==keys.Length&&missing.Length==0&&extra.Length==0;
            evidence.Add(new{phase=phase+"-all-car-save",nativeCars=current.Count,savedCars=rows.Length,missing,extra,keys});Retain("save-population");
            Check(phase+" ordinary per-car save covers every current native owner exactly once",complete,"native="+current.Count+" saved="+rows.Length+" missing="+string.Join(",",missing));
            Require(complete,"Ordinary save omitted or duplicated current native-owned cars; see save-population receipt.");
            Check(phase+" saved native identities match every current physical vehicle",rows.All(row=>row.Car.NativeIdentity==current[row.Key].NativeIdentity));
            Check(phase+" every current owner raw coupling/decoupling mask and pipe gate matches save",rows.All(row=>row.Physics is{}p&&current[row.Key].Dynamics is{}d&&
                p.CouplerCapabilities==d.CouplerCapabilities&&p.DecouplerCapabilities==d.DecouplerCapabilities&&p.FrontPipeConnected==d.FrontPipeConnected&&p.RearPipeConnected==d.RearPipeConnected));
        }
        void RestoreChecks(string phase)
        {
            Require(receipt is not null,"Exact writer receipt required.");CheckSavedWorldPhysics(phase);var car=Car(receipt!.Vehicle);var manager=Manager(car);
            Check(phase+" exact source vehicle and current clone manager restore",car.NativeIdentity==receipt.VehicleIdentity&&manager.Key is NativeManagerClone&&_sim!.NativeManagerIdentityOf(car)==receipt.Manager);
            Require(receipt.Members is not null&&receipt.Topology is not null,"Successor writer receipt with physical topology is required; do not reuse an older receipt.");
            Check(phase+" exact current clone member identities restore",manager.Members.Select(member=>member.SourceKey).SequenceEqual(receipt.Members));
            Check(phase+" reciprocal physical peer ends and connection gates restore",Topology().SequenceEqual(receipt.Topology));
            Check(phase+" raw32 coupling and optional decoupling masks restore",car.Dynamics!.CouplerCapabilities==receipt.Coupling&&car.Dynamics.DecouplerCapabilities==receipt.Decoupling);
            Check(phase+" optional ShowInConsistMenu hidden byte restores",manager.ManagerGraph.State.ShowInConsistMenu==receipt.Show);
            Check(phase+" actual compiled native session adopted",_lastShellRestoreSucceeded83&&_nativeSession is{Origin:NativeNormalSessionOrigin.Restored,Suspended:false}&&_gslHost is{Available:true,IsInProcess83:true},_shellMessage);
            Check(phase+" writer file and source Statics fingerprint remain unchanged",FileHash(save)==receipt.SaveSha&&Hash((SnapshotStore.Load(save,out _)??throw new InvalidDataException("Saved document disappeared.")).VmStatics??"")==receipt.StaticsSha);
        }
        Step("load actual authored USA coupler world",()=>{Directory.CreateDirectory(directory);_shellSettings.AutoPauseOnFocusLoss=false;ShellFocusChanged(true);BeginShellLoad(_shellMenu!.Sessions("usa-city-and-country").Single(session=>session.AuthoredProfileId==profile));});
        Step("wait actual compiled source driver setup",done:()=>
        {
            if(_shellState==ShellStateKind.Error)
            {
                evidence.Add(new{phase="startup-error",frame=_shellFrame,state=_shellState.ToString(),message=_shellMessage});Retain("startup-error");
                throw new InvalidDataException("Actual coupler startup failed: "+_shellMessage);
            }
            bool ready=_shellState==ShellStateKind.Driver&&_gslHost is{Available:true,IsInProcess83:true}host&&host.DirectSessionRuntime83 is{}runtime&&runtime.Sessions.TryGetValue(profile,out var session)&&session.Rules.Values.Single(rule=>rule.ClassName=="DriverSetupRule").State==CompiledSessionRuleState83.Ended;
            if(ready)return true;
            if(_gslHost?.DirectSessionRuntime83 is{} observed&&observed.Sessions.TryGetValue(profile,out var observedSession)&&
                observedSession.Rules.Values.Any(rule=>rule.State is CompiledSessionRuleState83.Faulted or CompiledSessionRuleState83.Refused))
            {
                evidence.Add(new{phase="startup-rule-fault",frame=_shellFrame,rules=observedSession.Rules.Values.Select(rule=>new{rule.ClassName,state=rule.State.ToString()}).ToArray()});Retain("startup-error");
                throw new InvalidDataException("Actual coupler startup source rule fault/refusal; see startup-error receipt.");
            }
            return false;
        },max:4800);
        Step("pause finite coupler source acceptance",()=>{PauseShell("coupler global current source acceptance");Require(_sim?.NativeWorld is not null&&_scene is not null&&_nativeSession is{Suspended:false},"Actual native Window/Scene owners required.");_browserSaveOverride=save;});
        // The modal owns active controls even while real marker rows remain
        // available for painting. Follow the same ordinary startup callbacks as
        // the exercised HST/full-Window consumers, never clear flags or FIFO.
        AcceptSourceHelp("accept actual initial source help before coupler controls");
        Step("close actual startup browser through its ordinary button",done:()=>
        {
            if(!_quickDriveOpen&&!_quickDriveMinimized)return true;
            LayoutShellControls();ObserveUi("before-ordinary-startup-browser-navigation");
            string id=_quickDriveMinimized?"quickdrive-restore":"quick-close";
            Require(_shellControls.Any(c=>c.Id==id),"Original browser close/restore control is missing; see ui-diagnostics.");
            ShellSyntheticClick(id);return !_quickDriveOpen&&!_quickDriveMinimized;
        },max:30);
        AcceptSourceHelp("accept source help queued by actual startup browser close");
        Step("verify actual marker input owner after ordinary startup navigation",()=>
        {
            LayoutShellControls();ObserveUi("after-ordinary-startup-navigation");
            Check("ordinary startup callbacks release browser and source help input",!_quickDriveOpen&&!_quickDriveMinimized&&!_quickDriveTipOpen&&_quickDriveHelpQueue111.Count==0);
            Require(!DriverUiOwnsInput&&!SourceHelpOwnsInput78,"Unexpected actual UI owner after normal startup navigation; see ui-diagnostics.");
        });
        if(cold)
        {
            Step("fresh process refuses invalid optional visibility without replacing live owners",()=>
            {
                var expected=JsonSerializer.Deserialize<CouplerWindowReceipt120>(File.ReadAllText(receiptFile))??throw new InvalidDataException("No exact writer receipt for negative fixture.");
                Require(expected.Process!=Environment.ProcessId&&expected.Assembly==FileHash(typeof(TrainzLabWindow).Assembly.Location)&&expected.SaveSha==FileHash(save),"Negative reader needs exact writer bytes and a fresh process on the same assembly.");
                var invalid=SnapshotStore.Load(save,out string loadError)??throw new InvalidDataException(loadError);
                invalid.Native!.Clones.Single(clone=>clone.ManagerIdentity==expected.Manager).State!.ShowInConsistMenu=2;
                string bad=Path.Combine(directory,"coupler-global120-invalid-show.json");
                Require(SnapshotStore.SaveAtomic(bad,invalid,out string writeError),writeError);
                var previous=_sim;var session=_nativeSession;var host=_gslHost;var scene=_scene;var renderer=_renderer;var before=Topology();
                long diagnosticHighWater=DebugLog.Snapshot().Select(entry=>entry.Id).DefaultIfEmpty(0).Max();
                try{_browserSaveOverride=bad;LoadShellSession();}
                finally{_browserSaveOverride=save;}
                string expectedDiagnostic="System.IO.InvalidDataException: Invalid saved consist-menu visibility byte for clone "+expected.Manager;
                var loadErrors=DebugLog.Snapshot().Where(entry=>entry.Id>diagnosticHighWater&&entry.Source=="session-load"&&entry.Severity==DebugSeverity.Error).ToArray();
                // The friendly UI deliberately hides internal details. Require
                // this load's exact native guard, not a stale or generic error.
                bool specificallyRefused=!_lastShellRestoreSucceeded83&&loadErrors.Any(entry=>entry.Message.Split('\r','\n')[0].Equals(expectedDiagnostic,StringComparison.Ordinal));
                evidence.Add(new{phase="cold-rejection-diagnostic",diagnosticHighWater,expectedDiagnostic,restoreSucceeded=_lastShellRestoreSucceeded83,friendlyMessage=_shellMessage,loadErrors});
                Check("actual cold malformed Show byte is specifically refused",specificallyRefused,JsonSerializer.Serialize(new{expectedDiagnostic,diagnosticHighWater,loadErrors}));
                Check("actual cold refusal preserves world session host scene renderer owners",ReferenceEquals(previous,_sim)&&ReferenceEquals(session,_nativeSession)&&ReferenceEquals(host,_gslHost)&&ReferenceEquals(scene,_scene)&&ReferenceEquals(renderer,_renderer));
                Check("actual cold refusal preserves physical topology and valid writer bytes",Topology().SequenceEqual(before)&&FileHash(save)==expected.SaveSha);
                Retain("cold-negative");
            });
            Step("fresh process loads exact coupler writer bytes and Statics",()=>
            {
                receipt=JsonSerializer.Deserialize<CouplerWindowReceipt120>(File.ReadAllText(receiptFile))??throw new InvalidDataException("No coupler writer receipt.");
                Require(receipt.Process!=Environment.ProcessId&&receipt.Assembly==FileHash(typeof(TrainzLabWindow).Assembly.Location)&&receipt.SaveSha==FileHash(save),"Cold reader process, assembly or save bytes differ.");
                var previous=_sim;LoadShellSession();Require(!ReferenceEquals(previous,_sim),"Actual cold Window restore refused: "+_shellMessage);RestoreChecks("fresh cold");Retain("cold");
            });
            return;
        }
        Step("global mode belongs to every current native manager",()=>
        {
            var sim=_sim!;int authored=_scene!.Assets.Consists.Sum(consist=>consist.Vehicles.Count);
            Check("native physical population equals loaded authored source",sim.NativeWorld!.MovementWorldOrder.Count==authored,"actual="+sim.NativeWorld.MovementWorldOrder.Count+" source="+authored);
            var candidates=sim.NativeWorld.Managers.Where(manager=>manager.Key is Train&&manager.Members.Count>=5&&manager.Members.Take(2).All(car=>car.Spec.Powered)&&sim.QuickDriveRouteDriver(new(sim,manager.Key,manager.Train.NativeIdentity)) is not null).ToArray();
            var chosen=candidates.First(manager=>sim.NativeCouplerScene119().Any(end=>end.Connected&&end.Allowed&&ReferenceEquals(end.Vehicle,manager.Members[0])&&ReferenceEquals(end.Peer,manager.Members[1])));
            original=chosen.Train;lead=chosen.Members[0];peer=chosen.Members[1];sourceDriver=sim.QuickDriveRouteDriver(new(sim,chosen.Key,original.NativeIdentity));
            queueTrain=sim.Trains.First(train=>!ReferenceEquals(train,original)&&train.Driver is not null&&train.Vehicles.Count>=3&&train.ControlOwner==TrainControlOwner.Manual&&MathF.Abs(train.Speed)<=.01f);queueDriver=queueTrain.Driver;
            var view=sim.Trains.First(train=>train.Driver is null&&train.Vehicles.Count==1);SelectActiveTrain(sim.Trains.IndexOf(view),view.Vehicles[0].SourceKey);
            ResolveDecoupleEntryGating(out bool enabled,out _);ToggleDecoupleMode();pressedEnd=End(lead,peer,true);Aim(pressedEnd);
            Check("global source mode enters with selected undriven single car",enabled&&DecoupleModeActive&&view.Driver is null&&view.Vehicles.Count==1&&_decoupleTrain is null);
            Check("global markers include a different current physical manager",_couplerMarkers.Any(marker=>marker.NativeEnd is{}end&&ReferenceEquals(end.Vehicle,lead)));
            Check("both original64x64 marker assets bind",Art(NativeCoupledArt119)is UiImage{Width:64,Height:64}&&Art(NativeDecoupledArt119)is UiImage{Width:64,Height:64});
        });
        Step("wait actual global marker paint",done:()=>_shellFrame>changedAt+1&&_couplerMarkers.Any(marker=>marker.NativeEnd?.Vehicle==lead));Capture("coupler-global120-on");
        Step("actual masks hidden byte modes and error2 callbacks",()=>
        {
            var sim=_sim!;var end=End(lead!,peer!,true);var manager=Manager(lead!);var audio=_audio??throw new InvalidDataException("Actual AudioEngine required.");Require(audio.Enabled,"Actual OpenAL backend required for source error2 request check: "+audio.Status);
            Api("Vehicle.SetDecouplingMask",null,lead!.SourceKey,0);Aim(end);int played=audio.Played,calls=sim.CouplerBreakEndpointCalls,messages=_playerMessages.Count;float action=_couplerFade119[(lead,end.End)].LastAction;
            var denied=End(lead,peer!,true);Check("decoupling mask greys actual retained closed-end marker",!denied.Allowed&&Marker(denied).NativeEnd is{Allowed:false});Click(denied);
            Check("refused actual marker requests exact original error2 audio once",audio.Played==played+1&&audio.HasSound(NativeCouplerErrorId119)&&audio.SoundSeconds(NativeCouplerErrorId119)>0,"playedDelta="+(audio.Played-played));
            Check("mask refusal leaves endpoint time and UI text unchanged",sim.CouplerBreakEndpointCalls==calls&&_couplerFade119[(lead,end.End)].LastAction==action&&_playerMessages.Count==messages);
            Api("Vehicle.SetDecouplingMask",null,lead.SourceKey,3);Api("Train.ShowInConsistMenu",manager.Key is NativeManagerClone c?c.ManagerIdentity:manager.Train.NativeIdentity,null,0);Relayout();played=audio.Played;Click(End(lead,peer!,true));
            Check("hidden source manager tap stays silent without endpoint or timestamp",audio.Played==played&&sim.CouplerBreakEndpointCalls==calls&&_couplerFade119[(lead,end.End)].LastAction==action);
            Api("Train.ShowInConsistMenu",sim.NativeManagerIdentityOf(lead),null,1);
            uint mode=manager.ManagerGraph.State.ControlType;manager.ManagerGraph.State.ControlType=2;Relayout();Check("actual source manager mode refuses red action",!End(lead,peer!,true).Allowed);manager.ManagerGraph.State.ControlType=mode;
            var permission=sim.ScenarioLifecycle83Permission;uint active=permission.Active;byte unrestricted=permission.Unrestricted;
            try
            {
                permission.Active=1;permission.Unrestricted=0;Relayout();var noop=End(lead,peer!,true);Require(noop.Allowed,"Source UI client/mode must admit independent native endpoint no-op case.");
                float before=_couplerFade119[(lead,noop.End)].LastAction;played=audio.Played;Click(noop);
                Check("void native endpoint no-op is accepted and timestamped",_couplerFade119[(lead,noop.End)].LastAction>before&&LastMarkerSplitEndpointDelta==0&&sim.CouplerBreakEndpointCalls==calls&&End(lead,peer!,true).Connected&&audio.Played==played,LastNativeCouplerUiDetail119);
            }
            finally{permission.Active=active;permission.Unrestricted=unrestricted;}
            Relayout();Retain("gates");
        });
        Step("retain real pointer down before source topology changes",()=>
        {
            pressedEnd=End(lead!,peer!,true);Aim(pressedEnd);var marker=Marker(pressedEnd);ObserveUi("before-real-retained-pointer-down",pressedEnd);
            Require(!DriverUiOwnsInput&&!SourceHelpOwnsInput78,"Another actual UI owner blocks the retained pointer; see ui-diagnostics.");Pointer(marker.Screen,true,true);
            // Two authored end quads can overlap. Retain whichever real hit
            // control the production input path chose, rather than a list index.
            string? id=_uiPressedControl;pressedEnd=_couplerMarkers.Single(candidate=>candidate.NativeEnd is{}end&&NativeCouplerControlId119(end)==id).NativeEnd!;
            Require((ReferenceEquals(pressedEnd.Vehicle,lead)&&ReferenceEquals(pressedEnd.Peer,peer)||ReferenceEquals(pressedEnd.Vehicle,peer)&&ReferenceEquals(pressedEnd.Peer,lead)),"Actual pointer hit another physical coupling.");
        });
        Step("external actual endpoint changes graph while press is retained",()=>
        {
            var sim=_sim!;int before=sim.CouplerBreakEndpointCalls;
            Require(sim.TrySplitQuickDriveRouteConsist(new(sim,original!,original!.NativeIdentity),1,out string detail),detail);
            firstClone=sim.ActiveCloneManagers.Single(clone=>clone.Members.Contains(peer!));cloneLead=peer;
            Relayout();Check("real source split creates current clone with same physical IDs",sim.CouplerBreakEndpointCalls==before+1&&!sim.Trains.Any(train=>train.Vehicles.Contains(peer!))&&sim.NativeManagerIdentityOf(peer!)==firstClone.ManagerIdentity);
            var open=End(pressedEnd!.Vehicle,pressedEnd.Peer,false);Check("stable control ID changes on same-end closed-to-open transition",NativeCouplerControlId119(open)!=NativeCouplerControlId119(pressedEnd));
        });
        Step("release after relayout cannot activate a replacement closure",()=>
        {
            var sim=_sim!;int before=sim.CouplerBreakEndpointCalls;int generation=sim.MembershipGeneration;var open=End(pressedEnd!.Vehicle,pressedEnd.Peer,false);Aim(open);Pointer(Marker(open).Screen,false,false);ClearPointer();
            Check("real retained release neither splits another end nor recouples",sim.CouplerBreakEndpointCalls==before&&sim.MembershipGeneration==generation&&!End(lead!,peer!,false).Connected&&_uiPressedControl is null);
        });
        Step("move actual source driver to its current split clone",()=>
        {
            Require(_gslHost!.SetDriverLocation(sourceDriver!,cloneLead!.SourceKey,out string? error),error??"Actual driver location refused.");PumpDriverReferences();
            var manager=Manager(cloneLead!);Check("actual registered driver reference belongs to current clone",manager.Key is NativeManagerClone&&_sim!.DriverOwnerFor(manager.Key).IsLive()&&sourceDriver!.VehicleKey==cloneLead!.SourceKey);
            nestedEnd=_sim!.NativeCouplerScene119().First(end=>end.Connected&&end.Allowed&&ReferenceEquals(end.Vehicle,cloneLead)&&manager.Members.Contains(end.Peer));Aim(nestedEnd);
        });
        Step("actual Window marker splits a current nested clone",()=>
        {
            var sim=_sim!;int before=sim.CouplerBreakEndpointCalls,count=sim.ActiveCloneManagers.Count;var expected=nestedEnd!;Click(expected);
            Check("actual native marker callback creates nested manager",LastMarkerSplitPath=="native-0x5437ec"&&LastMarkerSplitEndpointDelta==1&&sim.CouplerBreakEndpointCalls==before+1&&sim.ActiveCloneManagers.Count==count+1);
            saveCar=expected.Peer;savedManager=Manager(saveCar).Key;Check("nested tail is current route-only clone",savedManager is NativeManagerClone&&!sim.Trains.Any(train=>train.Vehicles.Contains(saveCar))&&sim.NativeManagerIdentityOf(saveCar)!=sim.NativeManagerIdentityOf(cloneLead!));
        });
        Step("fresh open-end Window callback uses retained native Couple",()=>
        {
            var sim=_sim!;var open=End(lead!,peer!,false);Aim(open);Click(open);
            Check("actual open-end marker rejoins retained physical peers",LastMarkerSplitPath=="native-0x523664"&&End(lead!,peer!,true).Connected,LastNativeCouplerUiDetail119);
            Check("global manual mode survives accepted source marker actions",DecoupleModeActive&&_queuedDecouple is null);
        });
        Step("real queued driver command retains its remote selection",()=>
        {
            ExitDecoupleMode();Require(_gslHost!.SetDriverQueue(queueDriver!,new[]{new DriverCommandState{Kuid="-3:10082",Label="Decouple",Properties=JsonSerializer.SerializeToElement(new{})}},false,out string? error),error??"Original queue setter refused.");
            var command=queueDriver!.Commands.Single();int index=queueDriver.Index;string pending=BeginQueuedDecouple(queueTrain!,queueDriver,command);
            Require(pending==DriverCommandPending,"Actual queued UI refused: "+pending);var retained=_queuedDecouple;
            SelectActiveTrain(_sim!.Trains.IndexOf(original!));SelectQuickDriveRouteTarget(_sim.QuickDriveRouteTargets().Single(target=>target.ManagerIdentity==_sim.NativeManagerIdentityOf(saveCar!)));
            Check("view and current-clone reselection preserve exact queued owner",ReferenceEquals(_queuedDecouple,retained)&&ReferenceEquals(_queuedDecouple?.Train,queueTrain)&&ReferenceEquals(_queuedDecouple?.Command,command)&&queueDriver.Index==index&&ValidateDecoupleSelection118(out _));
            var a=queueTrain!.Vehicles[0];var b=queueTrain.Vehicles[1];var end=_sim.NativeCouplerScene119().Single(row=>row.Connected&&ReferenceEquals(row.Vehicle,a)&&ReferenceEquals(row.Peer,b));Aim(end);
        });
        Capture("coupler-global120-queued-before");
        Step("actual retained queued marker completes exactly its command",()=>
        {
            var a=_queuedDecouple!.Members[0];var b=_queuedDecouple.Members[1];int index=queueDriver!.Index,before=_sim!.CouplerBreakEndpointCalls;var end=End(a,b,true);Click(end);
            Check("actual queued native split advances only retained driver command",queueDriver.Index==index+1&&_queuedDecouple is null&&!DecoupleModeActive&&_sim.CouplerBreakEndpointCalls==before+1&&LastMarkerSplitEndpointDelta==1);
            Require(_gslHost!.ClearDriverQueue(queueDriver,out string? error),error??"Actual queue cleanup refused.");ClearPointer();
        });
        Capture("coupler-global120-queued-after");
        Step("canonical raw32 masks and hidden current clone save normally",()=>
        {
            var sim=_sim!;saveCar=Car(saveCar!.SourceKey);var manager=Manager(saveCar);Require(manager.Key is NativeManagerClone,"Saved optional fields must exercise an actual current clone.");
            const int coupling=unchecked((int)0x80000003),decoupling=unchecked((int)0xa0000003);uint id=sim.NativeManagerIdentityOf(saveCar);
            Api("Train.SetCouplingMask",id,null,0x10000003);Check("Train mask API writes only actual current clone members",manager.Members.All(car=>car.Dynamics!.CouplerCapabilities==0x10000003)&&sim.NativeWorld!.MovementWorldOrder.Where(car=>!manager.Members.Contains(car)).All(car=>car.Dynamics!.CouplerCapabilities!=0x10000003));
            Api("Train.SetDecouplingMask",id,null,decoupling);Api("Vehicle.SetCouplingMask",null,saveCar.SourceKey,coupling);Api("Train.ShowInConsistMenu",id,null,0);
            Require(SaveShellSession(),"Ordinary coupler Save refused: "+_shellMessage);CheckSavedWorldPhysics("writer");var doc=SnapshotStore.Load(save,out string error)??throw new InvalidDataException(error);
            Check("normal save retains real source Statics and active clone show byte",!string.IsNullOrEmpty(doc.VmStatics)&&doc.Native!.Clones.Single(clone=>clone.ManagerIdentity==id).State!.ShowInConsistMenu==0);
            var physics=doc.Trains.SelectMany(train=>train.Vehicles.Select((car,index)=>new{Car=car,Physics=train.VehicleDynamics?[index]})).Single(row=>row.Car.SourceConsistIndex==saveCar.SourceConsistIndex&&row.Car.SourceVehicleIndex==saveCar.SourceVehicleIndex).Physics;
            Check("normal save carries legal raw32 and optional decoupling mask",physics?.CouplerCapabilities==coupling&&physics.DecouplerCapabilities==decoupling);
            receipt=new(Environment.ProcessId,FileHash(typeof(TrainzLabWindow).Assembly.Location),FileHash(save),Hash(doc.VmStatics??""),saveCar.SourceKey,saveCar.NativeIdentity,id,coupling,decoupling,0,manager.Members.Select(member=>member.SourceKey).ToArray(),Topology());
            File.WriteAllText(receiptFile,JsonSerializer.Serialize(receipt,new JsonSerializerOptions{WriteIndented=true}));Retain("writer");
        });
        Step("actual warm Window restores source optional mask show fields",()=>{var previous=_sim;LoadShellSession();Require(!ReferenceEquals(previous,_sim),"Actual warm coupler restore refused: "+_shellMessage);RestoreChecks("warm");Retain("warm");});
    }
}
