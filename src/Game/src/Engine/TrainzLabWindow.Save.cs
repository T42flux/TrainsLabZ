using System.Text.Json;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private string ShellSavePath => _browserSaveOverride ?? UserQuickSavePath93() ?? Path.Combine(PlayerDataLayout98.Saves(_options.StateDir), _scene!.Assets.MapId,
        _scene.Assets.RoutePlaytest98 switch
        {
            { LocalSessionId98: { } id } => "local-session-" + id + "-quick.json",
            not null => "route-playtest-quick.json",
            _ => "quick.json"
        });
    /// <summary>The one save writer. Returns false and leaves the existing file untouched
    /// when capture or the atomic write refuses; the player-facing message never contains
    /// the raw exception (the full detail stays in the run log).</summary>
    private bool SaveShellSession()
    {
        try
        {
            if(_scene is null || _sim is null || _network is null || _camera is null)
                throw new InvalidOperationException("No active simulation to save");
            var userIdentity93=CaptureUserSaveIdentity93();
            RefuseSaveDuringSourceScenarioClose83();
            if(_options.Vm)
            {
                var liveHost=_gslHost??throw new InvalidOperationException("No live script owner for the save boundary.");
                if(!liveHost.SynchronizeFrame(_clock,new SimGslState{Sim=_sim},out string? syncError))
                    throw new InvalidOperationException("VM save boundary synchronization refused: "+syncError);
                ProcessGsl();
                RefuseSaveDuringSourceScenarioClose83();
                if(liveHost.ApplyDriverCommandAssetRequests(_sim))_sessionDirty=true;
                if(ShellActive&&_shellState==ShellStateKind.Paused)_audio?.PauseAll();
            }
            // Native vehicle mirrors reference class0 rails only. Avoid building
            // hundreds of thousands of unused fence/road reverse-map entries;
            // legacy/application-only saves keep the complete typed index.
            var refs=new SourceRefIndex(_scene.Assets,_network,railOnly922:_nativeSession is{Suspended:false}&&_scene.Assets.NativeSplineIdentities);
            string saveName=string.IsNullOrWhiteSpace(_shellSaveName)
                ?BrowserSessionsText.DefaultSaveName:_shellSaveName;
            var continuousMap93=CaptureContinuousMapState93();
            var doc=new SessionSnapshotDoc {DynamicMembership=true,Identity=SnapshotIdentityBuilder.Capture(_scene.Assets),UserSession93=userIdentity93,
                RoutePlaytest98=_scene.Assets.RoutePlaytest98,SimClock=_clock,
                DriverCommandAssetKuids=_sim.DriverCommandAssets.Initialized?_sim.DriverCommandAssets.Used.ToList():null,
                UnassignedDrivers=_driverPool.Values.Where(d=>!_sim.Trains.Any(t=>t.Driver?.IdentityKey==d.IdentityKey)).ToList(),
                EnvironmentTimeHours=_environment.TimeOfDayHours,EnvironmentRate=_environment.Rate,
                EnvironmentSource=_environment.Source,
                EnvironmentDate92=_environment.WorldDate.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture),
                Weather=_sim.WorldSettings.CaptureWeather(),DerailLevel=_sim.WorldSettings.DerailLevel,
                HelperIconScale98=_sim.WorldSettings.HelperIconScale98==1f?null:_sim.WorldSettings.HelperIconScale98,
                Ui=new SnapshotUi {SaveName=saveName,ContinuousMap93=continuousMap93,ConsistIndex=_consistIndex,CameraPosition=SourceRefIndex.ToArray(_camera.Position),
                    MapViewport10=DriverMapVisible && continuousMap93 is null ? new(_mapCentre.X, _mapCentre.Y, _mapScale, _mapHeading) : null,
                    MapCameraModeBeforeOverlay=_driverCameraMode=="Map view"?_mapCameraModeBeforeOverlay:null,
                    CameraMode=_driverCameraMode,CameraOffset=SourceRefIndex.ToArray(_driverCameraOffset),LastDccSign=_driverLastDccSign,
                    RoamingCamera=continuousMap93 is not null||(_driverCameraMode=="Free roaming view"||
                        _driverCameraMode=="Map view"&&_mapCameraModeBeforeOverlay=="Free roaming view")&&
                        _freeCameraMode!=FreeCameraMode.Off?_nativeRoamingCamera.Capture():null,
                    InteriorLook=CaptureSavedInteriorLook137(),
                    CameraYaw=_camera.Yaw,CameraPitch=_camera.Pitch,CameraFovDegrees=_camera.FovDegrees,CameraNear=_camera.Near,
                    SimActive=true,Paused=true,AutoCoupleArmed=AutoCoupleArmed}};
            if(_options.Vm)
            {
                _gslHost?.Poll();
                if(_gslHost is { } commandHost && commandHost.ApplyDriverCommandAssetRequests(_sim))
                {
                    _sessionDirty=true;
                    doc.DriverCommandAssetKuids=_sim.DriverCommandAssets.Used.ToList();
                }
                // M6 stage-2 (default OFF): exactly one statics read for the save boundary. The
                // typed token records the digest/bytes/clock/generation/pre-teardown flag; the v2
                // validator later refuses statics-after-teardown, missing statics and hash drift.
                CompiledSaveStaticsToken83? compiledSaveStaticsToken=null;
                if(CompiledGameplaySave83.Requested&&_gslHost is{IsInProcess83:false} compiledSaveHost)
                {
                    // M6 stage-3: durable world generation (identity-pool ceiling, persisted as
                    // SessionSnapshotDoc.IdentityCeiling below); never capture generation 0.
                    long compiledSaveGeneration=_sim?.IdentityPool?.Ceiling is{} compiledSaveCeiling
                        ?(long)compiledSaveCeiling
                        :throw new InvalidDataException(
                            CompiledGameplaySave83.RefusalWorldGeneration+
                            ": no durable world generation (identity pool ceiling) at save");
                    var compiledSaveCapture=compiledSaveHost.CaptureCompiledSaveStatics83(doc.SimClock,
                        worldGeneration:compiledSaveGeneration, capturedAfterTeardown:false,
                        identity:CompiledSaveV2Identity83.FromSnapshot(doc.Identity));
                    if(!compiledSaveCapture.Ok||compiledSaveCapture.Token is null)
                        throw new InvalidDataException("Compiled-save statics capture refused ["+
                            compiledSaveCapture.RefusalCode+"]: "+compiledSaveCapture.Message);
                    compiledSaveStaticsToken=compiledSaveCapture.Token;
                    doc.VmStatics=compiledSaveCapture.StaticsJson;
                }
                else
                    doc.VmStatics=_gslHost?.SaveStatics() ?? throw new InvalidOperationException("VM checkpoint failed; session was not saved");
                doc.SignalQueryTransport83=_sim.CaptureSignalQueryPublications83();
                doc.SignalQueryRegistry83=_sim.CaptureSignalQueryRegistry83();
                _gslHost?.Poll();
                if (string.IsNullOrEmpty(doc.VmStatics))
                    throw new InvalidDataException("VM checkpoint missing");
                using var vm=JsonDocument.Parse(doc.VmStatics);
                bool directCheckpoint=_gslHost is{IsInProcess83:true};
                if(directCheckpoint)
                {
                    var actual=InProcessCheckpoint83.ReadVerifiedDocument(doc.VmStatics);
                    if(actual.MapId!=_scene.Assets.MapId||actual.Clock!=doc.SimClock)
                        throw new InvalidDataException("The direct checkpoint belongs to another actual route/clock.");
                }
                else if(vm.RootElement.GetProperty("schema").GetString()!="gsl-vm-statics/v2")
                    throw new InvalidDataException("Incomplete VM checkpoint");
                // Direct C# owners already carry their typed, content-bound
                // continuations. The old opcode/thread projection remains for
                // interpreter saves; it must not invent VM frames for C# state.
                if(!directCheckpoint&&!SnapshotContinuation83Acceptance.DisableTyped)
                {
                    // M2.1: capture the typed continuation document beside the opaque
                    // interpreter checkpoint. The opaque VmStatics stays authoritative for
                    // execution until the compiled runtime takes over (ExecutionOwnership
                    // "reference-vm"); the typed record is the migrated/durable schema and
                    // the PendingEvents list becomes real (D1). An unreadable checkpoint
                    // keeps the legacy path with a named warning instead of refusing a save.
                    doc.Continuations83=SnapshotContinuation83Codec.Capture(
                        doc.VmStatics,doc.SimClock,out string continuationReason);
                    doc.PendingEvents=SnapshotContinuation83Codec.MaterialisePendingEvents(
                        doc.Continuations83);
                    if(CompiledGameplaySave83.Requested&&compiledSaveStaticsToken is not null&&
                       doc.Continuations83 is not null)
                    {
                        // M6 stage-2 (default OFF): additive v2 sidecar beside the v1 typed record.
                        // RNG stays named unavailable until the durable VM/native owner is wired.
                        var compiledSaveVmClock=
                            SnapshotContinuation83Codec.ReadVmClock(doc.VmStatics);
                        doc.ContinuationsV2=CompiledGameplaySaveBuilder83.FromV1(doc.Continuations83,
                            new CompiledSaveCaptureContext83{
                                Identity=CompiledSaveV2Identity83.FromSnapshot(doc.Identity),
                                Clocks=new CompiledSaveV2Clocks83{
                                    SimClockSeconds=doc.SimClock,
                                    VmClockSeconds=compiledSaveVmClock.Clock??doc.SimClock,
                                    EnvironmentTimeHours=doc.EnvironmentTimeHours,
                                    EnvironmentRate=doc.EnvironmentRate,
                                    NativeSessionSeconds=doc.SimClock,CompletedFrames=0,
                                    Source="single-sim-clock"},
                                Rng=new CompiledSaveV2Rng83{
                                    Source=CompiledSaveV2Rng83.SourceUnavailable,
                                    RngUnavailable=true,
                                    RngProvenance=CompiledSaveStage3Rng83.ProvenanceUnavailable,
                                    Unknown=new List<string>{
                                        "rng durable owner pending M6 window wiring"}},
                                StaticsSha256=compiledSaveStaticsToken.StaticsSha256,
                                StaticsBytes=compiledSaveStaticsToken.StaticsBytes,
                                StaticsCaptureCalls=compiledSaveStaticsToken.CaptureCalls,
                                StaticsIdentitySha256=doc.Identity.AuthoredRouteSha256,
                                StaticsPresent=compiledSaveStaticsToken.IsPresent,
                                CapturedAfterTeardown=compiledSaveStaticsToken.CapturedAfterTeardown,
                                WorldGeneration=compiledSaveStaticsToken.WorldGeneration});
                        DebugLog.Add(DebugSeverity.Info,"session-save",
                            "compiled-save v2 block captured: "+
                            (doc.ContinuationsV2.ContentSha256?[..12]??"unsealed"));
                    }
                    if(doc.Continuations83 is null)
                    {
                        doc.Warnings.Add("typed continuation unavailable: "+continuationReason);
                        DebugLog.Add(DebugSeverity.Info,"session-save",
                            "legacy save path: "+continuationReason);
                    }
                    else
                    {
                        DebugLog.Add(DebugSeverity.Info,"session-save",
                            $"typed continuation captured: {doc.Continuations83.Continuations.Count} " +
                            $"continuations, {doc.Continuations83.PendingEvents.Count} pending events, " +
                            $"clock {doc.Continuations83.ClockSeconds:R}, " +
                            $"sha {doc.Continuations83.ContentSha256?[..12]}");
                    }
                }
                else
                {
                    // A/B evidence only (TRAINZLAB_M2_DISABLE_TYPED=1): behave like the
                    // pre-M2.1 path on the same build/tree.
                    doc.Continuations83=null;
                    doc.PendingEvents.Clear();
                    doc.Warnings.Add("typed continuation disabled by " +
                        "TRAINZLAB_M2_DISABLE_TYPED (A/B evidence only)");
                    DebugLog.Add(DebugSeverity.Info,"session-save",
                        "typed continuation DISABLED (A/B evidence mode)");
                }
            }
            SnapshotPoseRef Capture(TrackPose pose)
            {
                if(!refs.TryCapturePose(pose,out var r))throw new InvalidDataException("No durable source reference for this track pose");
                return r;
            }
            // I4/R10-SAVE-1: capture the native continuation block BEFORE the application rows.
            // A save taken while a train is split must carry the source manager's PRE-SPLIT
            // application roster (its current cars plus the active clone's moved members, in the
            // recorded pre-split order). The moved members still own live per-car physics/pose
            // owners and the world solver still integrates them; writing only the post-split
            // application roster would drop them and the restore would have to refuse.
            SnapshotNativeContinuation? nativeBlock=null;
            if(_nativeSession is { Suspended: false } liveNativeSession &&
                ReferenceEquals(liveNativeSession.World,_sim))
                nativeBlock=liveNativeSession.CaptureContinuation(
                    _scene.Assets.HighlandProfile498 is not null ? HighlandProfile4Session98.InputFingerprint :
                        _scene.Assets.NativeRemainingPlan93?.Vehicles.SourceSha256??_scene.Assets.NativeVehicleInitialInputs?.Sha256??"");
            foreach(var train in _sim.Trains)
            {
                IReadOnlyList<TrainVehicle> cars=nativeBlock is null
                    ?train.Vehicles
                    :NativeSplitRestorePlan.PreSplitCars(_sim,train,nativeBlock);
                var t=new SnapshotTrain {Driver=train.Driver,Name=train.Name,ConsistIndex=train.ConsistIndex,Direction=train.Direction,Speed=train.Speed,
                    Distance=train.Distance,Throttle=train.Throttle,Brake=train.Brake,Consumed=train.Consumed,Headlight=train.Headlight,Highbeam=train.Highbeam,DitchFlashing=train.DitchFlashing,
                    VmDccThrottle=train.VmDccThrottle,VmAutopilotLabel=train.VmAutopilotLabel,VmAutopilotError=train.VmAutopilotError,
                    VmAutopilotTargetKind=train.VmAutopilotTargetKind,VmAutopilotTargetObjectId=train.VmAutopilotTargetObjectId,
                    VmAutopilotTargetMinimumSpeed=train.VmAutopilotTargetMinimumSpeed,VmAutopilotTargetMinimumDistance=train.VmAutopilotTargetMinimumDistance,
                    VmAutopilotReached=train.VmAutopilotReached,VmAutopilotStop=train.VmAutopilotStop,
                    ControlOwner=train.ControlOwner.ToString(),LastCommandedDcc=train.LastCommandedDcc,
                    NativeAutopilotMode=train.NativeAutopilotMode,DccAutomaticBrake=train.Physics.DccAutomaticBrake,
                    PhysicsVersion=SnapshotPhysics.CurrentVersion,EngineControls=train.Physics.EngineControls.Capture(),ThrottleNotch=train.Physics.ThrottleNotch,Reverser=train.Physics.Reverser,
                    TrainBrake=train.Physics.TrainBrake,IndependentBrake=train.Physics.IndependentBrake,
                    DynamicBrakeMode=train.Physics.DynamicBrakeMode,DynamicBrakeLevel=train.Physics.DynamicBrakeLevel,
                    Handbrake=train.Physics.Handbrake,StartupParkingBrake=train.Physics.StartupParkingBrake,Sanding=train.Physics.Sanding,DccLoad=train.Physics.DccLoad,BrakePipe=train.Physics.Pipe,
                    BrakeCylinders=cars.Select(v=>v.Dynamics!.Cylinder).ToArray(),
                    IndependentCylinders=cars.Select(v=>v.Dynamics!.Independent).ToArray(),
                    VehicleDynamics=cars.Select(NativeSplitRestorePlan.CaptureVehiclePhysics).ToArray(),
                    BrakeVehiclePipes=cars.Select(v=>v.Dynamics!.Pipe).ToArray(),
                    CouplerGraph=train.Coupler.Enabled?train.Coupler.ToSnapshot():null};
                foreach(var vehicle in cars)
                {
                    var v=new SnapshotVehicle {SourceConsistIndex=vehicle.SourceConsistIndex,SourceVehicleIndex=vehicle.SourceVehicleIndex,Name=vehicle.Name,Length=vehicle.Length,Reversed=vehicle.Reversed,Dir=vehicle.Pose.Dir,AuthoredSeed=vehicle.AuthoredSeed,BodyInputs=vehicle.BodyInputs.Copy(),BodyDynamics=vehicle.BodyDynamics.Copy(),NativeIdentity=vehicle.NativeIdentity,Highbeam=vehicle.Highbeam,DitchFlashing=vehicle.DitchFlashing,HeadlightPower=vehicle.HeadlightPower,
                        Class47HighIntensityLight=vehicle.Class47HighIntensityLight98};
                    
                    var deck=_scene.Turntables.Tables.FirstOrDefault(table=>table.DeckEdges.Contains(vehicle.Pose.Edge));
                    if(deck is not null) { v.TurntableOffset=deck.Record.RecordOffset;v.DeckEdgeIndex=Array.IndexOf(deck.DeckEdges,vehicle.Pose.Edge);v.DeckEdgeS=vehicle.Pose.S; }
                    else if(refs.TryCaptureVehiclePose(vehicle,out var vehicleSource))v.Source=vehicleSource;
                    else throw new InvalidDataException("No durable source reference for the native vehicle handle.");
                    t.Vehicles.Add(v);t.VehicleNames.Add(v.Name);
                }
                if(train.VmAutopilotTarget is { } target)t.VmAutopilotTarget=Capture(new TrackPose {Edge=target.Edge,S=target.S,Dir=1});
                if(train.VmAutopilotTargetRequested is { } requested)t.VmAutopilotTargetRequested=Capture(new TrackPose {Edge=requested.Edge,S=requested.S,Dir=1});
                if(train.NativeManager is { } manager)
                    t.NativeManager=NativeSnapshotState.Capture(manager.State,train.NativeIdentity);
                doc.Trains.Add(t);
            }
            foreach(var entry in _network.ExplicitSwitchDirections)
            {
                int vertex=(int)(entry.Key>>32),incoming=(int)(entry.Key&0xffffffff);
                doc.Junctions.Add(new SnapshotJunction {Vertex=SourceRefIndex.ToArray(_network.Vertex(vertex)),
                    Incoming=Capture(new TrackPose {Edge=incoming,S=_network.Edge(incoming).Length*.5f,Dir=1}),Direction=entry.Value});
            }
            foreach(var table in _scene.Turntables.Tables)
                doc.Turntables.Add(new SnapshotTurntable {Kuid=table.Record.Kuid,RecordOffset=table.Record.RecordOffset,
                    CompoundOwner98=table.Record.CompoundOwner98,
                    DeltaDeg=table.DeltaDeg,TargetDeltaDeg=table.TargetDeltaDeg,SignedVelocityDegPerSec=table.SignedVelocityDegPerSec,
                    Moving=table.Moving,Locked=table.Locked,TargetStop=table.TargetStop,
                    LinearFrame98=table.Record.Linear98 is null ? null : table.LinearFrame98,
                    LinearTargetStop98=table.Record.Linear98 is null ? null : table.LinearTargetStop98});
            foreach(var crossing in _scene.CrossingVisuals)
                doc.Crossings.Add(new SnapshotCrossing {Kuid=crossing.Kuid,Position=SourceRefIndex.ToArray(crossing.Position),
                    NativeOwner98=crossing.NativeOwner98,
                    Closed=crossing.Closed,Phase=crossing.Phase,Updates=crossing.Updates});
            foreach(var entry in _portalDepth)
                doc.Portals.Add(new SnapshotPortal {Train=entry.Key.Train,Portal=entry.Key.Portal,Depth=entry.Value,Entered=_portalEntered.Contains(entry.Key)});
            if(_sim.IdentityPool is { } livePool)doc.IdentityCeiling=livePool.Ceiling;
            // I4 save contract for a native-installed session: the native world's CURRENT state
            // is the primary persisted continuation state. It is captured through the installed
            // session's own owners; a capture that cannot be completed refuses the whole save
            // instead of writing a mirror-only document that would silently restore inconsistent
            // state. A session without the native world keeps the legacy application save.
            doc.SceneryAudio=_sceneryAudio?.CaptureContinuation();
            doc.VehicleAudio=_vehicleSoundScripts?.CaptureContinuation();
            if(nativeBlock is not null)
            {
                doc.Native=nativeBlock;
                doc.Ui.ManagerCameras89=CaptureSourceCameraSave89();
                doc.Ui.ManagerCameras89?.Validate(doc.Native);
                Console.WriteLine("native-world: save captured the native continuation state " +
                    $"({doc.Native.Vehicles.Count} cars, {doc.Native.Managers.Count} managers, " +
                    $"{doc.Native.Clones.Count} split clones, version {doc.Native.Version}); " +
                    "the native graph is primary and the application fields are its readback mirror");
                DebugLog.Add(DebugSeverity.Info,"session-save",
                    "native-installed save: native continuation captured (primary); readback mirror retained");
            }
            else if(NativeReadbackOwnsPoses)
            {
                throw new InvalidDataException(
                    "The native readback owns the poses but no live native session can capture " +
                    "its continuation state; refusing to write an inconsistent save.");
            }
            if (CaptureMapFollow10() is { } followed && DriverMapViewport10.FollowMatches10(doc.Ui, doc.Native, followed))
                doc.Ui.MapFollowVehicle10 = followed;
            DriverMapViewport10.ValidateState(doc.Ui, doc.Native);
            if(!SnapshotStore.SaveAtomic(ShellSavePath,doc,out string error))throw new IOException(error);
            // M2.1 acceptance hook (no-op unless TRAINZLAB_M2_CONTINUATION_DIR is set):
            // proves the typed continuation round-trips through the save file, the
            // PendingEvents mirror is reachable, the mission-checkpoint wait has the
            // exact due clock, and legacy documents keep the opaque path.
            SnapshotContinuation83Acceptance.OnSaved(doc,ShellSavePath);
            DebugLog.Add(DebugSeverity.Info,"session-save","Session save committed: "+ShellSavePath);
            DebugLog.Flush();
            _shellMessage="Session saved.";
            _sessionDirty=false;
            return true;
        }
        catch(Exception e)
        {
            _shellMessage="Save refused: "+HumanReadableRefusal(e,saving:true);
            DebugLog.Add(DebugSeverity.Error,"session-save",e.ToString());
            return false;
        }
    }
    private bool _lastShellRestoreSucceeded83;
    private string _lastShellRestoreError922="";
    // Atomic restore adoption is observable before this outer frame pumps
    // paused source work. No simulation-clock deduplication on later frames.
    private int _shellRestoreCommitFrame89=int.MinValue;
    private double _shellRestoreCommitClock89=double.NaN;

    private void LoadShellSession()
    {
        // Cold browser restore happens inside ShellTick, before its usual
        // post-return collection. Release completed constructor JSON/staging
        // before creating the transactional candidate; retain the live world
        // and every rollback/save validation guard until candidate acceptance.
        _lastShellRestoreSucceeded83=false;
        _lastShellRestoreError922="";
        // M2.1H: refusal evidence/rollback state for the typed restore verification.
        SnapshotContinuationRestoreReport83? m2RestoreReport = null;
        string? m2RollbackStatus = null;
        SessionSnapshotDoc? m2DocForRefusal = null;
        NativeQuickDriveAdmissionStep? sceneRoster=null;
        bool sceneRosterCommitted=false;
        try
        {
            if(RouteUserHotRestoreThroughLoading93(ShellSavePath))return;
            var doc=SnapshotStore.Load(ShellSavePath,out string error)??throw new InvalidDataException(error);
            var verifiedUserSession93=RequireUserSnapshotBeforeRestore93(doc.UserSession93,ShellSavePath);
            if (doc.RoutePlaytest98 != _scene?.Assets.RoutePlaytest98)
                throw new InvalidDataException("Saved Driver state requires its exact edited route envelope.");
            var continuousAdmission93=ValidateContinuousMapSave93(doc.Ui);
            ReclaimColdSourceWorld922();
            if(_scene is null || _sim is null || _network is null || _camera is null)throw new InvalidOperationException("No route loaded");
            var restoredDate92=EnvironmentClock.ReadSavedDate92(doc.EnvironmentDate92);
            doc.Ui.ManagerCameras89?.Validate(doc.Native);
            var legacyOrdinaryInput85=LegacyOrdinaryLoadInput85.Read(ShellSavePath,DriverSourceAssetsRoot93,doc);
            m2DocForRefusal=doc;
            if(!SnapshotStore.ValidateIdentity(doc,_scene.Assets,out error,out var sceneryAppend))
                throw new InvalidDataException(error);
            if(!double.IsFinite(doc.SimClock)||doc.SimClock<0)throw new InvalidDataException("Invalid saved clock");
            if(!double.IsFinite(doc.EnvironmentTimeHours)||doc.EnvironmentTimeHours<0||doc.EnvironmentTimeHours>=24)
                throw new InvalidDataException("Invalid saved environment time");
            if(!double.IsFinite(doc.EnvironmentRate)||doc.EnvironmentRate<0||doc.EnvironmentRate>1440)
                throw new InvalidDataException("Invalid saved environment rate");
            // A fresh source lifecycle may have requested command assets just
            // before the player loads a save. Settle that old world's pending
            // authoritative requests before replacing its VM checkpoint.
            // Poll alone can run before an outstanding frame's reply arrives.
            // The same no-extra-tick boundary used by Save drains it first.
            if(_options.Vm&&_gslHost is{}restoreHost&&
               !restoreHost.SynchronizeFrame(_clock,new SimGslState{Sim=_sim},out string? settleError))
                throw new InvalidOperationException("Current world restore boundary refused: "+settleError);
            _gslHost?.Poll();
            ProcessGsl();
            if(_gslHost is {} currentHost)currentHost.ApplyDriverCommandAssetRequests(_sim);
            var candidateState=NormalSessionCandidateService.Build(_scene,_network,doc,UserScenerySoundPlan93,
                verifiedUserSession93,sceneryAppend);
            var restoredSelection149=RestoredCameraSelection149.Prepare(candidateState.Candidate,candidateState.Candidate.Trains,doc);
            legacyOrdinaryInput85?.ValidateDetachedDocument(doc);
            sceneRoster=_scene.PrepareQuickDriveRestoreActors(candidateState.Candidate);
            // M2.1: a typed continuation document was validated inside the detached
            // candidate (typed block + PendingEvents mirror). Legacy documents keep the
            // documented refusal for non-empty engine events (previously unreachable).
            if(doc.Continuations83 is null&&doc.PendingEvents.Count!=0)
                throw new InvalidDataException("Unsupported engine events in snapshot");
            if(legacyOrdinaryInput85 is not null)
            {
                LoadLegacyDetachedSession86(legacyOrdinaryInput85,candidateState,doc,sceneRoster,continuousAdmission93);
                ObserveRunaroundRestoreAdoption93();
                return;
            }
            // M2.1H: keep the pre-restore live VM checkpoint so a typed-identity
            // refusal can roll the VM back to the old world (rollback-safe refusal:
            // the world commit below must not happen and the VM must not stay on the
            // saved checkpoint while the old world remains live).
            string? previousVmStatics=null;
            double previousVmClock=_clock;
            if((doc.Continuations83 is not null||_gslHost is{IsInProcess83:true})&&_options.Vm&&_gslHost is not null)
                previousVmStatics=_gslHost.SaveStatics();
            if(CompiledGameplaySave83.Requested&&doc.ContinuationsV2 is{} compiledSaveV2&&
               _gslHost is{} compiledSaveHost)
            {
                // M6 stage-2: candidate-bound validate -> atomic publish. Validation runs on the
                // detached candidate before any live mutation; a refusal here throws before
                // sceneRoster.Commit and the old checkpoint is restored by the seam on commit
                // failure. The token is derived from the checkpoint actually loaded.
                var compiledSaveGeneration=CompiledSaveWorldGeneration83.FromDocument(doc);
                var compiledSaveToken=CompiledSaveStaticsToken83.FromSavedCheckpoint(doc.VmStatics,
                    doc.SimClock,compiledSaveGeneration,
                    CompiledSaveV2Identity83.FromSnapshot(doc.Identity));
                var compiledSaveContext=compiledSaveToken.ToValidationContext(
                    CompiledSaveV2Identity83.FromSnapshot(doc.Identity),doc.SimClock,
                    detached:true,requireStatics:true,
                    expectedWorldGeneration:compiledSaveGeneration);
                var compiledSaveValidation=compiledSaveHost.ValidateCompiledSave83(
                    compiledSaveV2,compiledSaveToken,compiledSaveContext);
                if(!compiledSaveValidation.Ok)
                    throw new InvalidDataException("Compiled-save v2 refused ["+
                        compiledSaveValidation.RefusalCode+"]: "+compiledSaveValidation.Message);
                if(!compiledSaveHost.RestoreCompiledSaveCandidate83(
                    new CompiledSavePublishCandidate83{Document=compiledSaveV2,
                        ClockSeconds=doc.SimClock,HostCheckpointHash=compiledSaveV2.ContentSha256??"",
                        WorldGeneration=compiledSaveV2.WorldGeneration},compiledSaveContext,
                    compiledSaveToken,() => {
                        bool restored=compiledSaveHost.RestoreCheckpointWithSceneryProof98(doc.VmStatics!,doc.SimClock,
                            out string restoreError,candidateState.Candidate.DriverCommandAssets,
                            candidateState.Candidate.NativeDrivers,doc,_scene.Assets,candidateState.Candidate,sceneryAppend);
                        return (restored,restoreError);
                    },out error))
                    throw new InvalidDataException("Compiled-save v2 restore refused: "+error);
            }
            else if(_options.Vm&&(doc.VmStatics is null||_gslHost is null||
                !_gslHost.RestoreCheckpointWithSceneryProof98(doc.VmStatics,doc.SimClock,out error,
                    candidateState.Candidate.DriverCommandAssets,candidateState.Candidate.NativeDrivers,
                    doc,_scene.Assets,candidateState.Candidate,sceneryAppend)))
                throw new InvalidDataException("VM restore refused: "+error);
            // M2.1H: independent restore verification (no saved-document tautology):
            //  * ALWAYS enforced: VM-clock bit-identity read back from the restored
            //    checkpoint, session-clock bit-identity, every pending event preserved
            //    exactly (id/kind/due/remaining/sequence), independent no-early-fire;
            //  * TRAINZLAB_M2_STRICT_RESTORE=1 additionally enforces rule-thread identity
            //    (frames, typed locals, instruction pointers, owner/children, wake).
            // A refusal throws BEFORE sceneRoster.Commit(); the VM is rolled back to the
            // pre-restore checkpoint so the old world is not left desynchronized.
            var restoredMapViewTransition98 = _gslHost?.ReadRestoredMapViewTransition98();
            string? restoredVmStatics=null;
            if(doc.Continuations83 is not null&&_options.Vm&&_gslHost is not null)
            {
                try{restoredVmStatics=_gslHost.SaveStatics();}
                catch(Exception e){throw new InvalidDataException(
                    "Typed continuation restore verification could not read the restored VM checkpoint: "+e.Message);}
                m2RestoreReport=SnapshotContinuation83Acceptance.VerifyRestore(
                    doc,restoredVmStatics,doc.SimClock);
                if(SnapshotContinuation83Acceptance.ForcedRestoreMismatch&&m2RestoreReport is not null)
                    m2RestoreReport=SnapshotContinuation83Acceptance.ForceNegativeTest(m2RestoreReport);
                string? refusalCode=m2RestoreReport is null?null:
                    SnapshotContinuation83Codec.EnforcedRefusalCode(
                        m2RestoreReport,SnapshotContinuation83Acceptance.StrictRestore);
                if(refusalCode is not null)
                {
                    DebugLog.Add(DebugSeverity.Warning,"session-load",
                        $"typed continuation restore refused code={refusalCode}: "+
                        (m2RestoreReport?.Message??"unknown"));
                    if(previousVmStatics is not null&&_gslHost is not null)
                    {
                        try
                        {
                            bool rolledBack=_gslHost.RestoreCheckpoint(previousVmStatics,
                                previousVmClock,out string rollbackError,
                                _sim.DriverCommandAssets,_sim.NativeDrivers);
                            m2RollbackStatus=rolledBack
                                ?"vm-restored-to-pre-load-checkpoint"
                                :"rollback-failed: "+rollbackError;
                        }
                        catch(Exception rollbackException)
                        {
                            m2RollbackStatus="rollback-exception: "+rollbackException.Message;
                        }
                    }
                    else m2RollbackStatus="no-pre-restore-checkpoint";
                    throw new InvalidDataException(
                        "Typed continuation restore refused ["+refusalCode+"]: "+
                        (m2RestoreReport?.Message??"identity mismatch"));
                }
                DebugLog.Add(DebugSeverity.Info,"session-load",
                    "typed continuation restore: "+(m2RestoreReport?.Message??"legacy"));
            }
            // Commit after all engine and VM validation has succeeded.
            continuousAdmission93?.RequireUnchanged(doc.Ui.ContinuousMap93,doc.Ui.RoamingCamera,doc.Ui.CameraMode);
            BeginUserHeightNativeRestore93(doc,candidateState.Candidate,ShellSavePath);
            sceneRoster.Commit();sceneRosterCommitted=true;
            _network.ClearSwitchDirections();
            foreach(var action in candidateState.Commits)action();
            // The live world's native composition belongs to the old sim; the commit replaces
            // that sim, so the world's lifetime ends here (one composition per session).
            StopOriginalCabSounds();
            _scene?.UnbindVehicleAnimations();
            MarkUserHeightNativeCutover93();
            _nativeSession?.Dispose();_nativeSession=null;
            ExitDecoupleMode();
            _sim=candidateState.Candidate;_gslState.Sim=candidateState.Candidate;_clock=doc.SimClock;_shellSimClock=doc.SimClock;
            AdoptRestoredCameraSelection149(restoredSelection149);
            BindSourceScenarioLifecycle83();
            ResetSourceVehicleDetails78();ResetSourceAchievements78();ResetSourceSessionBrowser83();ResetSourceDriverTicker83();
            ResetQuickDriveWindow83();
            _driverPool=candidateState.RestoredDrivers;
            _sim.NativeDrivers.BindPool(_driverPool);
            BindUserRestoredWorld93(doc.UserSession93,_sim);
            _environment.SetTimeOfDay(doc.EnvironmentTimeHours,
                "restored save" + (doc.EnvironmentSource is null?"":$" (was {doc.EnvironmentSource})"));
            _environment.Rate=doc.EnvironmentRate;
            int restoredRateIndex92=Array.IndexOf(EnvironmentClock.NativeRateMultipliers,doc.EnvironmentRate);
            if(restoredRateIndex92>=0)_sim.WorldSettings.SetRate(restoredRateIndex92);
            if(restoredDate92 is {} date92)_environment.SetDate(date92);
            _environmentDraft92=null;
            _environment.PublishGameTime(_sim.WorldSettings);
            _environmentState=EnvironmentPalette.Sample(_environment.TimeOfDayHours);
            _renderer?.ApplyEnvironment(_environmentState);
            _shellPausedSimClock=_clock;_shellRuleTimerAtPause=_shellRuleTimer;
            _consistIndex=restoredSelection149.ConsistIndex;_camera.Position=candidateState.Camera.Position;_camera.Yaw=candidateState.Camera.Yaw;_camera.Pitch=candidateState.Camera.Pitch;_camera.FovDegrees=candidateState.Camera.FovDegrees;_camera.Near=candidateState.Camera.Near;
            ResetFreeCameraState();_driverRosterOpen=false;
            _driverCameraMode=CameraSaveAdmission137.UnderlyingMode(doc.Ui);_driverCameraOffset=candidateState.Camera.Offset;_driverLastDccSign=candidateState.Camera.LastDccSign;
            _interiorLookTarget=doc.Ui.InteriorLook?.Vehicle;
            _interiorLookYaw=doc.Ui.InteriorLook?.Yaw??0;_interiorLookPitch=doc.Ui.InteriorLook?.Pitch??0;
            _driverDcc=candidateState.Candidate.Trains.Count==0?0:candidateState.Candidate.Trains[_consistIndex].VmDccThrottle??0;
            _driverChaseTravel=Vector3.Zero;_driverCameraDragging=false;
            foreach(var consist in _scene.Consists)consist.Hidden=false;
            _scene.UpdateTurntables(0);foreach(var train in candidateState.Candidate.Trains)
            { train.RefreshCommittedSceneState();ApplyTrainPoses(train); }
            _audio?.StopAll();_crossingLoops.Clear();_lastCrossing.Clear();
            _portalDepth.Clear();_portalEntered.Clear();
            foreach(var p in candidateState.Portals) { _portalDepth[(p.Train,p.Portal)]=p.Depth;if(p.Entered)_portalEntered.Add((p.Train,p.Portal)); }
            _lastCrossingVisualSeconds=_clock;_lastLeverGeneration=-1;_lastCrossingGeneration=-1;
            ShowRestoredSessionNotice();
            // The restored session goes through the same production entry point. A save that
            // carries the native continuation block installs the native world from the saved
            // CURRENT state (no initial seed is reapplied). A save without it -- an older save
            // or a session that never composed the native world -- keeps the documented legacy
            // policy: the application mover continues from the readback mirror.
            StartNativeNormalWorldWithSceneryProof98(NativeNormalSessionOrigin.Restored,doc.Native,sceneryAppend);
            RestoreSourceCameraSave89(doc.Ui.ManagerCameras89);
            _cabRestoreBoundary89.Restore(_sim,_clock,doc.Native?.World.CabControls?.Select(c=>c.Vehicle));
            if(doc.SceneryAudio is {} sceneryContinuation&&_sceneryAudio is {} scenery)
                scenery.RestoreContinuation(sceneryContinuation,sceneryAppend);
            if(doc.VehicleAudio is {} vehicleContinuation&&_vehicleSoundScripts is {} vehicleAudio)
                vehicleAudio.RestoreContinuation(vehicleContinuation);
            _audio?.PauseAll();
            if(_driverCameraMode is "Internal View" or "Cab interior view")
            {
                RestoreSavedCloneInteriorSelection119(doc.Ui.InteriorLook);
                UpdateInteriorCamera();
            }
            var roaming93=continuousAdmission93?.Native()??doc.Ui.RoamingCamera;
            if((_driverCameraMode=="Free roaming view"||continuousAdmission93 is not null) && roaming93 is {} roaming)
            {
                // Already validated on the detached candidate, before live commit.
                if(!_nativeRoamingCamera.Restore(roaming,out string reason))
                    throw new InvalidOperationException("Validated camera restore failed: "+reason);
                _nativeRoamingCamera.StopTravel(); // a saved pointer hold is not held in the new process
                _freeCameraMode=roaming.AutoSteer?FreeCameraMode.Roaming:FreeCameraMode.LockedLook;
                _freeCameraRememberedMode=_freeCameraMode;_freeCameraRestorePose=_camera.CapturePose();
                _cameraService.UserSetCameraMode(NativeCameraService.CAMERA_ROAMING);
                _cameraService.PublishRoamingPose(_nativeRoamingCamera.Eye,_nativeRoamingCamera.Yaw,_nativeRoamingCamera.Pitch);
                _cameraService.ApplyTo(_camera);
                PlaceFreeRoamCompassAt(_nativeRoamingCamera.DesiredGroundPivot);
            }
            FinishSavedCameraUnderlay137(doc.Ui);
            RestoreContinuousMapState93(continuousAdmission93?.Metadata()??doc.Ui.ContinuousMap93);
            RestoreDriverMapView10(doc.Ui);
            _gslHost?.RestartDriverPacketWaits98(doc.SimClock);
            _gslHost?.RestoreCouplerHudRules98();
            if (restoredMapViewTransition98 is {} mapViewTransition98 && _gslHost is {} mapHost98)
                mapHost98.MapViewTransition98 = mapViewTransition98;
            RestoreAutoCoupleArming(doc.Ui.AutoCoupleArmed??false);
            _gslHost?.AdoptGameplayAchievements83();
            // Derived stock guidance is read-only; prepare after the actual
            // native/camera restore, not on the first HUD frame. User/unknown
            // profiles are explicit no-ops and original goals remain untouched.
            _gslHost?.PrepareStockObjectiveNavigation93();
            // Loop replay is an external audio effect: only the adopted world
            // and successfully restored owners may publish it.
            if(_gslHost is{IsInProcess83:true} directRestoredHost)
                directRestoredHost.ReplayInProcessCheckpointAudio83();
            // M2.1 acceptance hook (no-op unless TRAINZLAB_M2_CONTINUATION_DIR is set):
            // records the saved-vs-restored typed identity, pending-event preservation,
            // exact clock and the zero-fires-during-restore check.
            SnapshotContinuation83Acceptance.OnRestored(doc,m2RestoreReport,true,m2RollbackStatus);
            _sessionDirty=false;
            CompleteUserHeightNativeRestore93();
            _lastShellRestoreSucceeded83=true;
            _shellRestoreCommitFrame89=_shellFrame;
            _shellRestoreCommitClock89=_clock;
        }
        catch(Exception e)
        {
            try{if(sceneRosterCommitted)sceneRoster!.Rollback();}
            finally{AbortUserHeightNativeRestore93();}
            _lastShellRestoreError922=e.ToString();
            Console.Error.WriteLine("session-load: "+_lastShellRestoreError922);
            _shellMessage="Load refused: "+HumanReadableRefusal(e,saving:false);
            if(m2RestoreReport is not null&&m2DocForRefusal is not null)
                SnapshotContinuation83Acceptance.OnRefused(m2DocForRefusal,m2RestoreReport,
                    sceneRosterCommitted,m2RollbackStatus,e.Message);
            DebugLog.Add(DebugSeverity.Error,"session-load",e.ToString());
        }
        // Test observer runs after success and outside rollback/refusal handling,
        // before the caller can enter the legitimate paused-context pump.
        ObserveRunaroundRestoreAdoption93();
    }

    /// <summary>EXACT-1: the exact original-language restore notice. It is not a general
    /// status line: it names one saved file and is only valid until the player leaves the
    /// paused restored session or that file is deleted.</summary>
    internal const string RestoredSessionNotice = "Session restored. Resume when ready.";

    /// <summary>Path of the save named by the live restore notice, or null when no notice
    /// is pending. The draw site (BrowserUi) is a plain status line; lifetime is owned here
    /// so the browser cannot keep showing a stale "Session restored. Resume when ready.".</summary>
    private string? _restoredSessionNoticeSave;

    private void ShowRestoredSessionNotice()
    {
        _restoredSessionNoticeSave=ShellSavePath;
        _shellMessage=RestoredSessionNotice;
    }

    /// <summary>Retire the restore notice. <paramref name="leavingRestoredSession"/> is set
    /// when the shell leaves the paused restored session (resume, or any browser state:
    /// Main menu / Routes / Sessions / Loading / Error). Without it the notice only expires
    /// when the save it refers to has been deleted. The status text is cleared only while it
    /// is still exactly this notice, so later save/refusal messages are never touched.</summary>
    internal void ExpireRestoredSessionNotice(bool leavingRestoredSession=false)
    {
        if(_restoredSessionNoticeSave is not string save)return;
        if(_shellMessage!=RestoredSessionNotice){_restoredSessionNoticeSave=null;return;}
        if(!leavingRestoredSession&&File.Exists(save))return;
        _restoredSessionNoticeSave=null;
        _shellMessage="";
    }
}
