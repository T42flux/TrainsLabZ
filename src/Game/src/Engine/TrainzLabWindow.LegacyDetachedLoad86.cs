using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;
using Section=TrainzLab.Engine.LegacyVmV2Transaction83.Section83;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private const string LegacyApplicationNativeSchema86="trainzlab-legacy-application-native/1";
    private static string LegacyHash86(string text)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();

    /// <summary>The ordinary VM-v2 branch. Old owners remain installed until
    /// real native composition and EVERY configured host owner have prepared.
    /// Publication is the application/native participant of that transaction;
    /// old native/host retirement happens only after all publishers succeed.</summary>
    private void LoadLegacyDetachedSession86(LegacyOrdinaryLoadInput85 input,
        NormalSessionCandidateService.Result state,SessionSnapshotDoc doc,NativeQuickDriveAdmissionStep roster,
        ContinuousMapSaveAdmission93.Prepared? continuousAdmission93=null)
    {
        continuousAdmission93??=ValidateContinuousMapSave93(doc.Ui);
        continuousAdmission93?.RequireUnchanged(doc.Ui.ContinuousMap93,doc.Ui.RoamingCamera,doc.Ui.CameraMode);
        var scene=_scene??throw new InvalidOperationException("No actual loaded scene.");
        var network=_network??throw new InvalidOperationException("No actual loaded network.");
        var oldWorld=_sim??throw new InvalidOperationException("No previous application world.");
        var oldHost=_gslHost;var oldNative=_nativeSession;
        double oldClock=_clock;
        var oldNetworkRows=network.ExplicitSwitchDirections.ToDictionary(p=>p.Key,p=>p.Value);
        long oldNetworkRevision=network.RoutingRevision83;var oldNetworkPoints=network.JunctionController;
        var archive=input.Archive;LegacyVmV2SeedRecipe83.Validate(archive);
        string originalVm=doc.VmStatics??throw new InvalidDataException("No exact original VM payload.");
        AssertSettingsOwner136();
        if(_settingsBefore is not null||_driverSettingsBefore is not null)
            throw new InvalidOperationException("Close the actual pending settings draft before session restoration.");
        var previousCanonical=_shellSettings; // real previous canonical owner, rollback only
        var canonical=CanonicalSettingsInput86.Read(_options.StateDir,previousCanonical);
        _=RenderSettingsPolicy136.From(canonical.Owner);
        var prospectiveUi=new SourceMiscToolsUiContext83(_messageWindowVisible,_junctionOverlayVisible,canonical.Owner.MetricUnits,false);
        if(!CompiledGameplayBackend83.Requested||!_options.Vm)
            throw new InvalidOperationException("Original VM-v2 migration requires the real direct gameplay owner.");
        string authority=Path.GetFullPath(GameplayAchievementStorePath83);string? authoritySha;
        try{_=File.GetAttributes(authority);authoritySha=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(authority))).ToLowerInvariant();}
        catch(FileNotFoundException){authoritySha=null;}
        catch(DirectoryNotFoundException){authoritySha=null;}
        // This scope begins BEFORE construction, preventing retrospective awards.
        using var bootstrap=LegacyUpgradeBootstrap83.Begin(archive,authority,authoritySha,doc.SimClock);
        string map=Path.Combine(_options.AssetsDir,"maps",scene.Assets.MapId);
        string log=_options.VmLogPath??Path.Combine(_options.LogDir??PlayerDataLayout98.Logs(_options.StateDir),"engine_host.log");
        GslHost? candidateHost=null;NativeNormalSession? candidateNative=null;
        LegacyVmV2HostProjection83.InitializedStore83? sourceStore=null;
        bool adopted=false;
        try
        {
            var world=state.Candidate;
            if(ReferenceEquals(world,oldWorld))throw new InvalidDataException("Legacy restore did not produce a detached application candidate.");
            world.NativeDrivers.BindPool(state.RestoredDrivers);
            var driverUi=InitialSourceDriverUiContext83() with{Metric=canonical.Owner.MetricUnits,MiscTools=prospectiveUi};
            candidateHost=GslHost.StartInProcess83(map,RuntimePaths.CompiledBridge83(_options.AssetsDir),
                _options.VmFrameRate,log,authority,driverUi);
            var host=candidateHost;
            host.SourceDriverContextExpected83=true;
            host.ClassicHtmlStateDirectory98 = _options.StateDir;
            host.NativeWorldService=ApplyNativeWorldService;
            host.CompiledHornResolver=car=>_audio?.ResolveHornForTraincar(car.Spec?.Traincar??"");
            host.BindNativeWorld(world);host.Turntables=scene.Turntables;
            world.BindIndustrySource83(map);
            // The native composition has the actual prospective camera, actual
            // candidate members, real source host and actual AudioEngine. No live
            // _sim/current selection/host Capture supplies candidate state.
            var prospective=new Camera(state.Camera.Position,state.Camera.Yaw,state.Camera.Pitch)
                {FovDegrees=state.Camera.FovDegrees,Near=state.Camera.Near};
            var prospectiveService=new NativeCameraService();prospectiveService.Adopt(prospective);
            var nativeHost=new NativeNormalSessionHost
            {
                Paused=()=>ShellActive&&_shellState==ShellStateKind.Paused,
                Signals=host.Signals,SignalRuntime=host,
                BellOn=train=>(byte)(host.InProcessBellState83(train.NativeIdentity)?1:0),
                MemberBellOn83=car=>(byte)(host.InProcessBellState83(world.NativeManagerIdentityOf(car))?1:0),
                AudioEnabled=()=>_audio is{Enabled:true},
                AudioClock=()=>ReferenceEquals(_sim,world)?_clock:doc.SimClock,
                Audio=BuildLegacyNativeAudio86(world),PlaySlack=PlayNativeSlackSound,
                HornValue=car=>car.NativeHornDemand,
                DriverCamera=()=>ReferenceEquals(_sim,world)?NativeDriverCameraOwner():prospectiveService.WorldSnapshot(),
                ResetEngineSound=car=>
                {
                    var train=world.Trains.FirstOrDefault(t=>t.Vehicles.Contains(car))??
                        world.ActiveCloneManagers.FirstOrDefault(c=>c.Members.Contains(car))?.Source;
                    if(train is not null)_trainAudio?.ResetEngine(train);
                },
                ActorSink=scene,
            };
            var savedNative=doc.Native??throw new InvalidDataException("Legacy input has no actual native continuation.");
            candidateNative=NativeNormalSession.Start(new NativeNormalSessionRequest
            {
                World=world,Assets=scene.Assets,Host=nativeHost,Origin=NativeNormalSessionOrigin.Restored,
                Restored=savedNative,LegacyGraphOnlyImport83=savedNative.World.TrackGraph is null&&savedNative.World.SourceScriptRouter is not null,
                DetachedPublication86=true,
            });
            var native=candidateNative;
            if(native.Suspended||!ReferenceEquals(native.World,world)||world.NativeWorld is null)
                throw new InvalidDataException("Actual detached native admission did not install its real world.");
            doc.Native=native.CaptureContinuation(savedNative.VehicleInputsSha256);
            // Validate byte-for-byte old native fields before any publisher. Only
            // specifically permitted additive current metadata may be introduced.
            var constructedGraph87=LegacyGraphIdentityAdmission87.Validate(archive.OriginalSnapshotJson,world,scene.Assets,doc.Native,LegacyGraphIdentityDelta87.Stage.GraphConstructed);
            doc.IdentityCeiling=constructedGraph87.AcceptedCeiling;

            // Bind the real presentation preparer without resetting the live UI.
            // Bell137 requires the actual native world before FIRST attachment.
            host.BindInProcessPresentationCheckpoint83(CaptureCompiledPresentation83,
                PrepareCompiledPresentation83,ReadLiveCompiledPresentation83,PublishCompiledPresentation83);
            host.CompiledSessionRandomRange83=native.SoundScriptRange;
            host.CompiledSessionRandomInteger98=native.SoundScriptInteger;
            host.CompiledSessionEffectSink83=ApplyCompiledPresentation83;
            host.CompiledSessionConditionSink83=ReadCompiledPresentationCondition83;
            host.CompiledSessionCheckpointSink83=key=>_compiledWindowCompletions83.GetValueOrDefault(key);
            host.CompiledDriverSetupCamera83=ApplyDirectDriverSetupCamera83;
            host.InProcessWindowRequest83=ApplyInProcessWindow83;
            host.EnsureCompiledTriggers(_compiledTriggerHost83??=new CompiledTriggerWindowHost83(this));
            world.BindIndustryIdentityOwner83(native.ObjectIdentities);
            host.InitializeInProcessIndustries83();
            host.EnsureInProcessCheckpointOwners83();
            // Owner attachment may admit source aliases. Capture the real
            // complete detached native ledger only after that admission.
            doc.Native=native.CaptureContinuation(savedNative.VehicleInputsSha256);
            var identityAdmission87=LegacyGraphIdentityAdmission87.Validate(archive.OriginalSnapshotJson,world,scene.Assets,doc.Native,LegacyGraphIdentityDelta87.Stage.SourceOwnersAttached);
            doc.IdentityCeiling=identityAdmission87.AcceptedCeiling;
            DebugLog.Add(DebugSeverity.Info,"legacy-identity-admission","prepared source-owned identity delta; not Window publication: "+JsonSerializer.Serialize(identityAdmission87,CompiledCheckpointValues83.Json));
            sourceStore=host.ReadLegacyR6Source86(archive);
            var boundary=host.ProveLegacyNativeBoundary83(sourceStore.Source,sourceStore.Projection,world,scene.Assets,doc.Native);
            var epoch=authoritySha is{}sha
                ?LegacyAchievementUpgrade83.Begin(LegacyAchievementUpgrade83.Policy,LegacyVmV2HostProjection83.SupportedSnapshotSha256,
                    sourceStore.Projection.NativeSha256,authority,sha,doc.SimClock,boundary.NewPostedPrefix)
                :LegacyAchievementUpgrade83.BeginWithAuthoritativeAbsence(LegacyAchievementUpgrade83.Policy,LegacyVmV2HostProjection83.SupportedSnapshotSha256,
                    sourceStore.Projection.NativeSha256,authority,doc.SimClock,boundary.NewPostedPrefix);
            var recovered=host.PrepareLegacyR6Recovered86(sourceStore,epoch,doc,scene.Assets);
            var other=host.PrepareLegacyR6Other86(archive.OriginalSnapshotJson,doc,scene.Assets);
            ulong admittedFrame=native.FrameCount.Value;
            string nativePacket=JsonSerializer.Serialize(doc.Native,CompiledCheckpointValues83.Json);
            // The packet carries authoritative prospective application/Window
            // fields, not a success flag or a constructor snapshot.
            var packet=JsonSerializer.SerializeToElement(new
            {
                originalSnapshotSha256=LegacyVmV2HostProjection83.SupportedSnapshotSha256,
                nativeSha256=LegacyHash86(nativePacket),identityAdmission=identityAdmission87,doc.SimClock,doc.EnvironmentTimeHours,doc.EnvironmentRate,doc.EnvironmentSource,
                camera=state.Camera,ui=doc.Ui,drivers=state.RestoredDrivers,portals=state.Portals,
                canonicalSettingsPath=canonical.Path,canonicalSettingsSha256=canonical.FileSha256,canonicalSettingsWasAbsent=canonical.WasAbsent,
                settings=canonical.Owner,miscUi=prospectiveUi,
                members=world.NativeWorld.MovementWorldOrder.Select(c=>new{c.SourceKey,c.NativeIdentity}).ToArray(),
            },CompiledCheckpointValues83.Json);
            string packetText=packet.GetRawText();
            Action rollback=PrepareLegacyWindowRollback86(roster,previousCanonical);
            Action publish=()=>PublishLegacyWindow86(state,doc,host,native,roster,canonical.Owner);
            void Guard()
            {
                continuousAdmission93?.RequireUnchanged(doc.Ui.ContinuousMap93,doc.Ui.RoamingCamera,doc.Ui.CameraMode);
                LegacyVmV2SeedRecipe83.Validate(archive);LegacyAchievementUpgrade83.ValidateInitialAuthority(epoch.State);canonical.Validate();
                var currentIdentityAdmission87=LegacyGraphIdentityAdmission87.Validate(archive.OriginalSnapshotJson,world,scene.Assets,doc.Native,LegacyGraphIdentityDelta87.Stage.SourceOwnersAttached);
                if(JsonSerializer.Serialize(currentIdentityAdmission87,CompiledCheckpointValues83.Json)!=JsonSerializer.Serialize(identityAdmission87,CompiledCheckpointValues83.Json)||doc.IdentityCeiling!=identityAdmission87.AcceptedCeiling)
                    throw new InvalidDataException("Prepared source-owned identity allocation ledger changed before publication.");
                if(LegacyHash86(File.ReadAllText(ShellSavePath))!=LegacyVmV2HostProjection83.SupportedSnapshotSha256||
                    native.Suspended||native.FrameCount.Value!=admittedFrame||!ReferenceEquals(native.World,world)||
                    !ReferenceEquals(host.NativeServiceWorld,world)||JsonSerializer.Serialize(doc.Native,CompiledCheckpointValues83.Json)!=nativePacket||
                    JsonSerializer.Serialize(native.CaptureContinuation(savedNative.VehicleInputsSha256),CompiledCheckpointValues83.Json)!=nativePacket||
                    !ReferenceEquals(_shellSettings,previousCanonical)||_settingsBefore is not null||_driverSettingsBefore is not null||
                    _messageWindowVisible!=prospectiveUi.MessageWindowVisible||_junctionOverlayVisible!=prospectiveUi.JunctionOverlayVisible||
                    !ReferenceEquals(network.JunctionController,oldNetworkPoints)||network.RoutingRevision83!=oldNetworkRevision||
                    network.ExplicitSwitchDirections.Count!=oldNetworkRows.Count||oldNetworkRows.Any(p=>!network.ExplicitSwitchDirections.TryGetValue(p.Key,out int value)||value!=p.Value)||
                    _clock!=oldClock||!ReferenceEquals(_sim,oldWorld)||!ReferenceEquals(_gslHost,oldHost)||!ReferenceEquals(_nativeSession,oldNative))
                    throw new InvalidDataException("Legacy native/source/application acceptance boundary changed; reprepare, never overwrite it.");
            }
            var application=new LegacyVmV2Transaction83.Binding83("application-native",LegacyApplicationNativeSchema86,
                value=>
                {
                    if(value.GetRawText()!=packetText)throw new InvalidDataException("Application/native prospective packet differs.");
                    Guard();return publish;
                },()=>rollback,value=>((Action)(value??throw new InvalidDataException("Missing prepared application/native action.")))(),
                RetirePrevious:_=>
                {
                    // All host publishers have succeeded. Retire actual old
                    // owners now, never inside preparation or rollback.
                    var failures=new List<Exception>();
                    void Retire(Action action){try{action();}catch(Exception e){failures.Add(e);}}
                    Retire(StopOriginalCabSounds);Retire(()=>_scene?.UnbindVehicleAnimations());
                    Retire(()=>oldNative?.Dispose());Retire(()=>oldHost?.Dispose());
                    if(failures.Count!=0)throw new AggregateException("Retired legacy previous-owner failures retained.",failures);
                });
            // ACTUAL ordinary call to the r4 binder on the ACTUAL detached host.
            BindLegacyR4Candidate84(host,archive,sourceStore.Source,sourceStore.Projection,state,doc,scene.Assets,
                recovered,other,application,new Section(LegacyApplicationNativeSchema86,packet,"actual ordinary detached native/application/Window packet and reversible real publication"),
                converted=>doc.VmStatics=converted,Guard,prospectiveUi);
            // Dispatch keeps the original VM/clock identity. Converted context is
            // materialized by r4 during prepare, before existing typed preparers.
            if(!host.RestoreCheckpoint(originalVm,doc.SimClock,out string error,world.DriverCommandAssets,
                world.NativeDrivers,doc,scene.Assets,world))
                throw new InvalidDataException("Legacy detached whole-candidate restore refused: "+error);
            adopted=true;
            FinishLegacyWindowAdoption86(state,doc,host,native,continuousAdmission93);
        }
        finally
        {
            try{sourceStore?.Source.Dispose();}
            finally
            {
                if(!adopted)
                {
                    try{candidateNative?.Dispose();}finally
                    {try{candidateHost?.Dispose();}finally{network.RestoreDetachedSwitchState86(oldNetworkRows,oldNetworkRevision,oldNetworkPoints);}}
                }
            }
        }
    }

    private NativeAudioHost? BuildLegacyNativeAudio86(TrainSim world)
    {
        if(_audio is not{}audio)return null;
        return new NativeAudioHost
        {
            Engine=audio,
            ResolveHorn=car=>ResolvePhysicalHorn98(audio,car),
            CarPosition=car=>world.Network.PositionAt(car.Pose),
            CarBodyFrame=car=>ReferenceEquals(_sim,world)&&_scene is{}scene&&scene.TryVehicleBodyFrame(car.SourceConsistIndex,car.SourceVehicleIndex,out var frame)
                ?frame.Model:throw new InvalidOperationException("Actual restored native audio attachment has no scene body frame."),
            ClearHornPulse=train=>train.Physics.EngineControls.Graph.State.Pulse=0,
        };
    }
}
