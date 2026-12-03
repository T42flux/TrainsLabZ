using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    // Reads of previous owners here are ONLY rollback bookkeeping. They never
    // supply a missing converted field or prospective candidate packet.
    private Action PrepareLegacyWindowRollback86(NativeQuickDriveAdmissionStep roster,ShellSettings previousCanonical)
    {
        var sim=_sim;var gslSim=_gslState.Sim;var host=_gslHost;var native=_nativeSession;var drivers=_driverPool;
        var presentationHost=_compiledPresentationHost83;
        var settingsFov=(_settingsFovOwner136,_settingsFovApplied136);
        var clock=(_clock,_shellSimClock,_shellPausedSimClock,_shellRuleTimerAtPause);
        var camera=_camera!.CapturePose();float near=_camera.Near;
        var selection=(_consistIndex,_driverCameraMode,_driverCameraOffset,_driverLastDccSign,_driverDcc);
        var physicalSelection149=(_activeSelectionSim,_activeSelectedVehicleKey,_quickDriveNativeSelection,_restoredCameraSelection149);
        var interior=(_interiorLookTarget,_interiorLookYaw,_interiorLookPitch);
        var environment=(Hours:_environment.TimeOfDayHours,Rate:_environment.Rate,Source:_environment.Source,Palette:_environmentState,Date:_environment.WorldDate);
        var depth=new Dictionary<(int,int),float>(_portalDepth);var entered=_portalEntered.ToArray();
        var switches=_network!.ExplicitSwitchDirections.ToDictionary(p=>p.Key,p=>p.Value);
        long revision=_network.RoutingRevision83;var points=_network.JunctionController;
        var tables=_scene!.Turntables.Tables.Select(t=>(Owner:t,t.DeltaDeg,t.TargetDeltaDeg,t.SignedVelocityDegPerSec,
            t.Moving,t.Locked,t.TargetStop,t.LinearFrame98,t.LinearTargetStop98)).ToArray();
        var crossings=_scene.CrossingVisuals.Select(c=>(Owner:c,c.Phase,c.Closed,c.Updates)).ToArray();
        return ()=>
        {
            // Restore shared data owners even if a scene publisher failed midway.
            var failures=new List<Exception>();
            void Restore(Action action){try{action();}catch(Exception e){failures.Add(e);}}
            Restore(()=>roster.Rollback());
            Restore(()=>_network.RestoreDetachedSwitchState86(switches,revision,points));
            foreach(var t in tables)Restore(()=>
            {
                t.Owner.DeltaDeg=t.DeltaDeg;t.Owner.TargetDeltaDeg=t.TargetDeltaDeg;t.Owner.SignedVelocityDegPerSec=t.SignedVelocityDegPerSec;
                t.Owner.Moving=t.Moving;t.Owner.Locked=t.Locked;t.Owner.TargetStop=t.TargetStop;
                t.Owner.LinearFrame98=t.LinearFrame98;t.Owner.LinearTargetStop98=t.LinearTargetStop98;
            });
            foreach(var c in crossings)Restore(()=>
            {c.Owner.Phase=c.Phase;c.Owner.Closed=c.Closed;c.Owner.Updates=c.Updates;_scene.SetCrossingVisual(c.Owner.Kuid,c.Owner.Position,c.Closed,0);c.Owner.Updates=c.Updates;});
            _sim=sim;_gslState.Sim=gslSim;_gslHost=host;_nativeSession=native;_driverPool=drivers;_compiledPresentationHost83=presentationHost;
            (_clock,_shellSimClock,_shellPausedSimClock,_shellRuleTimerAtPause)=clock;
            _camera.RestorePose(camera);_camera.Near=near;
            (_consistIndex,_driverCameraMode,_driverCameraOffset,_driverLastDccSign,_driverDcc)=selection;
            (_activeSelectionSim,_activeSelectedVehicleKey,_quickDriveNativeSelection,_restoredCameraSelection149)=physicalSelection149;
            (_interiorLookTarget,_interiorLookYaw,_interiorLookPitch)=interior;
            _environment.SetTimeOfDay(environment.Hours,environment.Source);_environment.Rate=environment.Rate;_environmentState=environment.Palette;
            _environment.SetDate(environment.Date);
            _portalDepth.Clear();foreach(var p in depth)_portalDepth.Add(p.Key,p.Value);
            _portalEntered.Clear();foreach(var p in entered)_portalEntered.Add(p);
            Restore(()=>ApplyCanonicalSettings136(previousCanonical,preserveRestoredCamera:true));
            (_settingsFovOwner136,_settingsFovApplied136)=settingsFov;
            if(failures.Count!=0)throw new AggregateException("Legacy application/native rollback retained all failures.",failures);
        };
    }

    private void PublishLegacyWindow86(NormalSessionCandidateService.Result state,SessionSnapshotDoc doc,
        GslHost host,NativeNormalSession native,NativeQuickDriveAdmissionStep roster,ShellSettings canonical)
    {
        // These are the ordinary load's actual scene/network stores. Their exact
        // previous owners have already been retained by the application binding.
        var restoredSelection149=RestoredCameraSelection149.Prepare(state.Candidate,state.Candidate.Trains,doc);
        roster.Commit();_network!.ClearSwitchDirections();
        foreach(var commit in state.Commits)commit();
        _network.JunctionController=native.Junctions;native.Junctions?.SynchroniseCurrentState();
        _sim=state.Candidate;_gslState.Sim=state.Candidate;_gslHost=host;_nativeSession=native;
        AdoptRestoredCameraSelection149(restoredSelection149);
        _clock=doc.SimClock;_shellSimClock=doc.SimClock;_driverPool=state.RestoredDrivers;
        _compiledPresentationHost83=host; // do not reseed presentation on adoption
        _environment.SetTimeOfDay(doc.EnvironmentTimeHours,"restored save"+(doc.EnvironmentSource is null?"":$" (was {doc.EnvironmentSource})"));
        _environment.Rate=doc.EnvironmentRate;_environment.PublishGameTime(state.Candidate.WorldSettings);
        int restoredRateIndex92=Array.IndexOf(EnvironmentClock.NativeRateMultipliers,doc.EnvironmentRate);
        if(restoredRateIndex92>=0)state.Candidate.WorldSettings.SetRate(restoredRateIndex92);
        if(EnvironmentClock.ReadSavedDate92(doc.EnvironmentDate92) is {} date92)_environment.SetDate(date92);
        _environmentDraft92=null;
        _environmentState=EnvironmentPalette.Sample(_environment.TimeOfDayHours);
        _shellPausedSimClock=_clock;_shellRuleTimerAtPause=_shellRuleTimer;
        _consistIndex=restoredSelection149.ConsistIndex;_camera!.Position=state.Camera.Position;
        _camera.Yaw=state.Camera.Yaw;_camera.Pitch=state.Camera.Pitch;_camera.FovDegrees=state.Camera.FovDegrees;_camera.Near=state.Camera.Near;
        _driverCameraMode=CameraSaveAdmission137.UnderlyingMode(doc.Ui);_driverCameraOffset=state.Camera.Offset;_driverLastDccSign=state.Camera.LastDccSign;
        _interiorLookTarget=doc.Ui.InteriorLook?.Vehicle;_interiorLookYaw=doc.Ui.InteriorLook?.Yaw??0;_interiorLookPitch=doc.Ui.InteriorLook?.Pitch??0;
        _driverDcc=state.Candidate.Trains.Count==0?0:state.Candidate.Trains[_consistIndex].VmDccThrottle??0;
        _portalDepth.Clear();_portalEntered.Clear();foreach(var p in state.Portals)
        {_portalDepth[(p.Train,p.Portal)]=p.Depth;if(p.Entered)_portalEntered.Add((p.Train,p.Portal));}
        // Actual settings publication, on the asserted graphics owner thread.
        // The persisted file stays external/read-only and saved camera FOV wins.
        ApplyCanonicalSettings136(canonical,preserveRestoredCamera:true);
    }

    private void FinishLegacyWindowAdoption86(NormalSessionCandidateService.Result state,SessionSnapshotDoc doc,
        GslHost host,NativeNormalSession native,ContinuousMapSaveAdmission93.Prepared? continuousAdmission93=null)
    {
        // External effects follow successful complete-set publication. No second
        // native composition, source initializer/profile activation or replayed
        // gameplay outcome occurs here.
        ExitDecoupleMode();BindSourceScenarioLifecycle83();
        ResetSourceVehicleDetails78();ResetSourceAchievements78();ResetSourceSessionBrowser83();ResetSourceDriverTicker83();ResetQuickDriveWindow83();
        ResetFreeCameraState();_driverRosterOpen=false;_driverChaseTravel=Vector3.Zero;_driverCameraDragging=false;
        _renderer?.ApplyEnvironment(_environmentState);PublishCameraOwner();
        foreach(var consist in _scene!.Consists)consist.Hidden=false;
        _scene.UpdateTurntables(0);foreach(var train in state.Candidate.Trains){train.RefreshCommittedSceneState();ApplyTrainPoses(train);}
        _audio?.StopAll();_crossingLoops.Clear();_lastCrossing.Clear();
        _lastCrossingVisualSeconds=_clock;_lastLeverGeneration=-1;_lastCrossingGeneration=-1;
        host.NativeTriggerEvents=native.TrackTriggers;host.NativeTriggerIdentityKey=NativeTriggerIdentityKeys();
        host.NativePostedRouter=state.Candidate.SourcePostedRouter;host.NativePostedIdentityKey=NativeTriggerIdentityKeys();
        state.Candidate.NativeCabHornQuery=car=>car.NativeHornDemand;
        state.Candidate.NativeCabHornSetter=(car,value)=>
        {
            if(!state.Candidate.SetNativeHornDemand(car,value))
                throw new InvalidDataException("Restored cab horn has no actual per-vehicle native owner.");
        };
        if(native.Junctions is{}points)points.PositionChanged+=PlayCommittedJunctionSound;
        state.Candidate.BindQuickDrivePublication(plan=>_scene.PrepareQuickDriveActors(plan.Origin.SourceConsistIndex,plan.Train.Name,plan.Train.Vehicles));
        state.Candidate.BindQuickDriveRetirement(_scene.PrepareQuickDriveRetireActors);_scene.BindVehicleAnimations(state.Candidate);
        BindCompiledCommandEffects();BindCompiledPresentation83(host);_nativeRefusal=null;
        _driverNotice="Native world installed: "+$"{native.VehicleCount} vehicles, "+$"{native.SignalScheduleCount} signals";
        InitScenerySounds();
        if(doc.SceneryAudio is{}scenery&&_sceneryAudio is{}sceneryOwner)sceneryOwner.RestoreContinuation(scenery);
        if(doc.VehicleAudio is{}vehicles&&_vehicleSoundScripts is{}vehicleOwner)vehicleOwner.RestoreContinuation(vehicles);
        _audio?.PauseAll();
        if(_driverCameraMode is "Internal View" or "Cab interior view")
        {RestoreSavedCloneInteriorSelection119(doc.Ui.InteriorLook);UpdateInteriorCamera();}
        var roaming93=continuousAdmission93?.Native()??doc.Ui.RoamingCamera;
        if((_driverCameraMode=="Free roaming view"||continuousAdmission93 is not null)&&roaming93 is{}roaming)
        {
            if(!_nativeRoamingCamera.Restore(roaming,out string reason))throw new InvalidOperationException("Validated legacy camera restore failed: "+reason);
            _nativeRoamingCamera.StopTravel();_freeCameraMode=roaming.AutoSteer?FreeCameraMode.Roaming:FreeCameraMode.LockedLook;
            _freeCameraRememberedMode=_freeCameraMode;_freeCameraRestorePose=_camera!.CapturePose();
            _cameraService.UserSetCameraMode(NativeCameraService.CAMERA_ROAMING);
            _cameraService.PublishRoamingPose(_nativeRoamingCamera.Eye,_nativeRoamingCamera.Yaw,_nativeRoamingCamera.Pitch);_cameraService.ApplyTo(_camera);
            PlaceFreeRoamCompassAt(_nativeRoamingCamera.DesiredGroundPivot);
        }
        FinishSavedCameraUnderlay137(doc.Ui);
        if(continuousAdmission93 is not null)RestoreContinuousMapState93(continuousAdmission93.Metadata());
        if (doc.Ui.MapFollowVehicle10 is not null) RestoreSourceCameraSave89(doc.Ui.ManagerCameras89);
        RestoreDriverMapView10(doc.Ui);
        RestoreAutoCoupleArming(doc.Ui.AutoCoupleArmed??false);
        host.AdoptGameplayAchievements83(); // external committed ledger is never rolled back
        host.ReplayInProcessCheckpointAudio83(); // bell runtime already published, exact binder retained
        ShowRestoredSessionNotice();_sessionDirty=false;_lastShellRestoreSucceeded83=true;
    }
}
