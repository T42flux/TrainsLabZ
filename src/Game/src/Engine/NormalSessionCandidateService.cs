using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>One shared implementation of the normal session candidate: source-reference
/// resolution, the detached <see cref="TrainSim"/> construction/rebuild, saved identity and
/// per-vehicle pose/physics restoration, driver validation, turntable/junction/crossing/portal/
/// camera validation and the live-scene commit plan. The menu loader
/// (<see cref="TrainzLabWindow.LoadShellSession"/>) and a headless acceptance can call this, so
/// the two cannot keep different candidate reconstruction.
///
/// The service is deliberately detached. It never touches the live window simulation, camera,
/// driver pool, environment, VM host or scene: turntable/junction/crossing values travel back as
/// commit actions, and the caller runs them only after its own remaining checks (VM checkpoint,
/// unsupported pending events). Refusal throws <see cref="InvalidDataException"/> with the
/// normal-path messages and mutates nothing.</summary>
public static class NormalSessionCandidateService
{
    /// <summary>Validated driver-camera/UI values the window publishes after commit.</summary>
    public sealed record CameraState(
        Vector3 Position,
        Vector3 Offset,
        float Yaw,
        float Pitch,
        float FovDegrees,
        float Near,
        string Mode,
        int LastDccSign,
        int ConsistIndex);

    /// <summary>A fully validated detached candidate. <see cref="Commits"/> are live scene/network
    /// mutations (turntable motion, explicit switch directions and crossing phases) in the normal
    /// save's commit order; they must run only after the caller's remaining checks succeed.
    /// <see cref="Portals"/> is the validated passage list the window republishes.
    /// <see cref="Continuations"/> is the M2.1 typed continuation validation result (legacy
    /// documents report <c>Legacy=true</c> and keep the opaque VmStatics path).</summary>
    public sealed record Result(
        TrainSim Candidate,
        Dictionary<string, DriverAssignment> RestoredDrivers,
        IReadOnlyList<Action> Commits,
        CameraState Camera,
        IReadOnlyList<SnapshotPortal> Portals)
    {
        public SnapshotContinuationValidation83? Continuations { get; init; }
    }

    public static Result Build(Scene scene, TrackNetwork network,
        SessionSnapshotDoc doc)
        =>Build(scene,network,doc,null);
    public static Result Build(Scene scene, TrackNetwork network,
        SessionSnapshotDoc doc,UserScenerySoundPosePlan93? soundPose93)
        => Build(scene,network,doc,soundPose93,null);

    internal static Result Build(Scene scene, TrackNetwork network,
        SessionSnapshotDoc doc,UserScenerySoundPosePlan93? soundPose93,OpenedUserSession93? verifiedUserSession93,
        ClassicStaticScenerySaveCompatibility98.Proof? sceneryAppend = null)
        => BuildCore98(scene.Assets, network, scene.Turntables.Tables, scene.CrossingVisuals, doc,
            crossing => scene.SetCrossingVisual(crossing.Kuid, crossing.Position, crossing.Closed, 0, crossing.NativeOwner98),
            soundPose93, verifiedUserSession93, sceneryAppend);

    /// <summary>Headless-capable overload: the same candidate construction from the loaded
    /// assets, the live network and the renderer-owned turntable/crossing lists. The window
    /// supplies the scene's lists and its crossing visual publisher; a headless acceptance
    /// supplies the same map-derived lists without a GL scene. Nothing here is a second
    /// implementation: the scene overload forwards to this one.</summary>
    public static Result Build(SceneAssets assets, TrackNetwork network,
        IReadOnlyList<TurntableNetwork.Table> tables,
        IReadOnlyList<CrossingVisual> crossings, SessionSnapshotDoc doc,
        Action<string, Vector3, bool, float>? publishCrossing = null)
        =>Build(assets,network,tables,crossings,doc,publishCrossing,null);
    public static Result Build(SceneAssets assets, TrackNetwork network,
        IReadOnlyList<TurntableNetwork.Table> tables,
        IReadOnlyList<CrossingVisual> crossings, SessionSnapshotDoc doc,
        Action<string, Vector3, bool, float>? publishCrossing,UserScenerySoundPosePlan93? soundPose93)
        => BuildCore98(assets, network, tables, crossings, doc, publishCrossing is null ? null : crossing =>
            publishCrossing(crossing.Kuid, crossing.Position, crossing.Closed, 0), soundPose93);

    private static Result BuildCore98(SceneAssets assets, TrackNetwork network,
        IReadOnlyList<TurntableNetwork.Table> tables, IReadOnlyList<CrossingVisual> crossings,
        SessionSnapshotDoc doc, Action<CrossingVisual>? publishCrossing, UserScenerySoundPosePlan93? soundPose93,
        OpenedUserSession93? verifiedUserSession93 = null, ClassicStaticScenerySaveCompatibility98.Proof? sceneryAppend = null)
    {
        ArgumentNullException.ThrowIfNull(assets);
        ArgumentNullException.ThrowIfNull(network);
        ArgumentNullException.ThrowIfNull(tables);
        ArgumentNullException.ThrowIfNull(crossings);
        ArgumentNullException.ThrowIfNull(doc);
        if (doc.Native is not null && assets.NativeSplineIdentities && sceneryAppend is null &&
            !SnapshotStore.ValidateIdentity(doc, assets, out string identityError, out sceneryAppend))
            throw new InvalidDataException(identityError);
        ScenerySoundSystem.ValidateContinuation(assets,doc.SceneryAudio,doc.SimClock,soundPose93,sceneryAppend);
        // M2.1: the typed continuation block is part of the coordinated save state, so it
        // validates inside this detached candidate (before the caller publishes anything).
        // A malformed typed block or a PendingEvents mirror that lost/invented an event
        // refuses the whole load; a legacy document without the block keeps the opaque
        // VmStatics path and is reported as legacy, not refused.
        SnapshotContinuationValidation83 continuationValidation =
            SnapshotContinuation83Codec.ValidateDocument(doc);
        if(!continuationValidation.Ok)
            throw new InvalidDataException(continuationValidation.Message);
        // M6 stage-2: the additive compiled-save v2 block validates inside this detached
        // candidate before the caller publishes anything (G7). Statics digest laws need the
        // loaded checkpoint and are enforced by the gated Save.cs/load and GslHost seam; this
        // hook refuses a malformed v2 document even when the gate is OFF on a v2-bearing file.
        if(doc.ContinuationsV2 is{} compiledSaveV2)
        {
            var compiledSaveValidation=CompiledSaveStage2Validator83.Validate(compiledSaveV2,
                token:null,context:null,requireStatics:false,
                expectedIdentity: CompiledSaveV2Identity83.FromSnapshot(doc.Identity));
            if(!compiledSaveValidation.Ok)
                throw new InvalidDataException("Compiled-save v2 refused ["+
                    compiledSaveValidation.RefusalCode+"]: "+compiledSaveValidation.Message);
        }
        var refs=new SourceRefIndex(assets,network,railOnly922:doc.Native is not null&&assets.NativeSplineIdentities);
        var candidate=TrainSim.Build(network,ConsistLayout.Resolve(assets.Consists,assets.Meshes));
        if(doc.Weather is {} weather)candidate.WorldSettings.RestoreWeather(weather);
        if(doc.HelperIconScale98 is float scale)candidate.WorldSettings.SetHelperIconScale98(scale);
        if(doc.DerailLevel is int level)candidate.WorldSettings.DerailLevel=level;
        if(doc.Native is {QuickDriveOrigins.Count:>0} addedVehicles)
            candidate.ReconstructQuickDriveTemplates(assets,addedVehicles.QuickDriveOrigins);
        candidate.DriverCommandAssets.InitializeScene115(assets);
        if(doc.DriverCommandAssetKuids is { } commandAssets)
            candidate.DriverCommandAssets.Restore(commandAssets);
        // Native continuation coordinates are the durable authority. Fitted
        // lengths/offsets/world positions are application readbacks and change
        // when a source curve or renderer sampling defect is corrected. Only
        // the fully fingerprinted native path may migrate those readbacks;
        // application-only legacy saves keep their original strict checks.
        Dictionary<string,SnapshotNativeVehicle>? nativeRows=null;
        NativeRailPoseMap? nativePoses=null;
        bool verifiedEditedUserSource = false;
        if(doc.Native is { } migration && assets.NativeSplineIdentities)
        {
            if(assets.RouteQuickDrive115 is {} routeOnly && !assets.HasVerifiedRouteOnlyPopulation98)
            {
                // This domain has no authored profile/vehicle export. Validate its
                // real route and every reconstructed template/recipe origin instead;
                // both an empty world and a later dynamic fleet share this identity.
                routeOnly.Validate(assets);
                _=NativeProductionVehicleInputs.RouteOnlyBase115(candidate,assets);
                if(migration.RouteSha256!=routeOnly.RouteSha256 || migration.VehicleInputsSha256!=string.Empty)
                    throw new InvalidDataException("Native save migration source fingerprints differ");
            }
            else if (assets.HighlandProfile498 is not null)
            {
                if (migration.RouteSha256 != assets.AuthoredRoute?.Sha256 ||
                    migration.VehicleInputsSha256 != HighlandProfile4Session98.InputFingerprint)
                    throw new InvalidDataException("Saved Steaming Chips source fingerprints differ.");
            }
            else if(assets.NativeRemainingPlan93 is{}edited93)
            {
                (migration.EditedDomains93??throw new InvalidDataException("Saved current native source proof is missing.")).RequireReconstructed(edited93);
                if(migration.RouteSha256!=assets.AuthoredRoute?.Sha256||migration.VehicleInputsSha256!=edited93.Vehicles.SourceSha256)throw new InvalidDataException("Saved edited native vehicle/route source fingerprints differ.");
                verifiedEditedUserSource = doc.UserSession93 is { Version: 1, Base: not null };
                if (doc.RoutePlaytest98 is { } playtest && assets.RoutePlaytest98 == playtest &&
                    assets.HasVerifiedRouteOnlyPopulation98 && assets.RouteQuickDrive115 is { } verifiedRoute)
                {
                    verifiedRoute.Validate(assets);
                    verifiedEditedUserSource = true;
                }
            }
            else
            {
                var sidecar=assets.NativeVehicleInitialInputs??throw new InvalidDataException("Native save migration requires source vehicle evidence");
                sidecar.ValidateScene(assets);
                if(migration.RouteSha256!=assets.AuthoredRoute?.Sha256 || migration.VehicleInputsSha256!=sidecar.Sha256)
                    throw new InvalidDataException("Native save migration source fingerprints differ");
                if (migration.EditedDomains93 is null && verifiedUserSession93?.SaveIdentity == doc.UserSession93 &&
                    verifiedUserSession93?.SaveIdentity.Base is { } verifiedBase && assets.AuthoredSession is { } profile)
                {
                    verifiedEditedUserSource = verifiedBase.RuntimeRouteId == assets.MapId &&
                        verifiedBase.NativeRouteKuid == doc.Identity.RouteKuid &&
                        verifiedBase.RuntimeSessionId == profile.Id && verifiedBase.NativeProfileKuid == profile.Kuid &&
                        verifiedBase.SourceSha256 == profile.SourceSha256;
                }
            }
            nativeRows=new(StringComparer.Ordinal);
            foreach(var row in migration.Vehicles)
                if(!nativeRows.TryAdd(row.Id,row))throw new InvalidDataException("Native save migration repeats a vehicle");
            var cars=candidate.Trains.SelectMany(t=>t.Vehicles).ToArray();
            if(nativeRows.Count!=cars.Length)throw new InvalidDataException("Native save migration population differs");
            foreach(var car in cars)
            {
                if(!nativeRows.TryGetValue(car.SourceKey,out var row))
                    throw new InvalidDataException("Native save migration has a foreign source vehicle");
                var spans=NativeProductionVehicleInputs.Spans(car);
                float[] expected={spans.FrontCoupler,spans.RearCoupler,spans.Bogie0,spans.Bogie1};
                if(row.Offsets is null || !expected.Select(BitConverter.SingleToUInt32Bits).SequenceEqual(row.Offsets.Select(BitConverter.SingleToUInt32Bits)))
                    throw new InvalidDataException("Saved native continuation spans differ from the created source asset spans");
            }
            var source=assets.AuthoredRoute!;
            var resources=new NativeRouteResourceOwner(source);
            if(!NativeRouteResourceAcquisition.Initialize(resources,assets).Complete)
                throw new InvalidDataException("Native save migration has incomplete source ownership");
            var sectors=new NativeRouteSectorOwner(source,assets.AuthoredTerrain!);
            NativeRouteSectorAdmission.AdmitAll(sectors,assets.AuthoredTerrain!);
            var route=NativeAuthoredRouteBinding.FromLiveScene(assets,
                UserTrackSourceInput93.ReadRouteBytes(assets),
                resources,sectors,new HashSet<uint>(),(_,_)=>throw new InvalidOperationException("Detached native migration cannot publish points"));
            NativeJunctionController.ValidateSavedState(migration.Junctions,assets);
            if(migration.Junctions is { } points)
                foreach(var point in points.Branches)route.Catalog.PublishBranch(point.Knot,point.Branch);
            nativePoses=new(assets,network,route.Route);
            foreach(var row in nativeRows.Values)
            {
                if(row.Derailed!=0 && (row.RigidHistory?.Body??row.OffTrack) is { } freeBody)
                {
                    _=freeBody.Restore();
                    if(row.Derailed!=1)throw new InvalidDataException("Free actor has no shared derail owner");
                    continue;
                }
                if(row.Coordinate is null || !float.IsFinite(row.Coordinate.Distance) || row.Coordinate.Distance<0 ||
                    !route.Route.TryLength(row.Coordinate.Edge,out float length) || row.Coordinate.Distance>length+.01f)
                    throw new InvalidDataException("Invalid saved native vehicle coordinate");
            }
        }
        bool NativeVehicle(SnapshotVehicle saved,TrainVehicle car,out SnapshotNativeVehicle? row)
        {
            row=null;
            if(nativeRows is null)return false;
            if(!nativeRows.TryGetValue(car.SourceKey,out row) || saved.NativeIdentity!=row.NativeIdentity)
                throw new InvalidDataException("Saved native vehicle identity differs from the application roster");
            if(!float.IsFinite(saved.Length)||saved.Length<=0)
                throw new InvalidDataException("Invalid saved vehicle length");
            return true;
        }
        var savedIds=NormalSavedIdentities.Validate(doc, verifiedEditedUserSource);
        if(savedIds.Ceiling is { } savedCeiling)
            candidate.BindIdentityPool(new NativeObjectIdentityAllocator(savedCeiling));
        candidate.BodyGeometry=new(network,new VehicleRailSupport(assets,network));
        static Vector3 V(float[] values)
        { if(values.Length!=3||values.Any(v=>!float.IsFinite(v)))throw new InvalidDataException("Invalid saved position");return new(values[0],values[1],values[2]); }
        TrackPose Resolve(SnapshotPoseRef? r,sbyte dir)
        {
            if(r is null||!float.IsFinite(r.OffsetM)||r.OffsetM<0||!refs.TryResolve(r,out var pose,out _))throw new InvalidDataException("Invalid source track reference");
            if(r.OffsetM>network.Edge(pose.Edge).Length+.01f||(r.World.Length>0&&(network.PositionAt(pose)-V(r.World)).Length>.1f))throw new InvalidDataException("Saved pose does not match source track");
            if(dir!=1&&dir!=-1)throw new InvalidDataException("Invalid saved track direction");pose.Dir=dir;return pose;
        }
        if(doc.DynamicMembership)
        {
            var vehicles=candidate.Trains.SelectMany(t=>t.Vehicles).ToDictionary(v=>v.SourceKey);
            var used=new HashSet<string>();
            int originalCount=candidate.Trains.Count;
            if(doc.Trains.Count<originalCount||doc.Trains.Count>vehicles.Count+originalCount||
               !doc.Trains.Select(t=>t.ConsistIndex).Order().SequenceEqual(Enumerable.Range(0,doc.Trains.Count)))
                throw new InvalidDataException("Invalid dynamic train slots");
            candidate.Trains.Clear();
            foreach(var saved in doc.Trains.OrderBy(t=>t.ConsistIndex))
            {
                var membership=new List<TrainVehicle>();
                foreach(var v in saved.Vehicles)
                {
                    string key=$"{v.SourceConsistIndex}:{v.SourceVehicleIndex}";
                    if(v.SourceConsistIndex is null||v.SourceVehicleIndex is null||!vehicles.TryGetValue(key,out var vehicle)||!used.Add(key))
                        throw new InvalidDataException("Missing or duplicate source vehicle identity");
                    bool nativeVehicle=NativeVehicle(v,vehicle,out _);
                    if(vehicle.Name!=v.Name||!float.IsFinite(v.Length)||!nativeVehicle&&MathF.Abs(vehicle.Length-v.Length)>.001f)
                        throw new InvalidDataException("Saved vehicle does not match source");
                    if(nativeVehicle)vehicle.RestoreSavedLength(v.Length);
                    vehicle.Reversed=v.Reversed;membership.Add(vehicle);
                }
                if(membership.Count==0&&!saved.Consumed)throw new InvalidDataException("Empty live train");
                saved.Driver?.Validate();
                if(saved.Driver?.VehicleKey is string driverVehicle && !membership.Any(v=>v.SourceKey==driverVehicle))
                    throw new InvalidDataException("Driver is assigned to a vehicle outside its saved train");
                var rebuilt=new Train(network) {Name=saved.Name,ConsistIndex=saved.ConsistIndex,
                    Vehicles=membership,Driver=saved.Driver,BindProjectionError=0,BindReconstructionError=0};
                TrainSim.BindCouplerScaffold(rebuilt);
                candidate.Trains.Add(rebuilt);                }
            if(used.Count!=vehicles.Count)throw new InvalidDataException("Source vehicles missing from saved membership");
            var assigned=candidate.Trains.Where(t=>t.Driver is not null).Select(t=>t.Driver!.IdentityKey);
            if(assigned.Distinct().Count()!=assigned.Count())throw new InvalidDataException("Driver assigned twice");
        }
        else if(doc.Trains.Count!=candidate.Trains.Count||doc.Trains.Select(t=>t.ConsistIndex).Distinct().Count()!=doc.Trains.Count)throw new InvalidDataException("Saved train population differs");
        // I4/R10-SAVE-1: a save written while a train is split carries the application side of
        // the pre-split manager roster (the source Train's cars plus the clone's moved members)
        // so the continuation composes the same all-car solver/control order, and each moved
        // member has a live Train container before the composition builds its per-car owners.
        // The recorded pre-split order is authoritative for that roster; a save whose
        // application row omits a saved split member is refused rather than composed short.
        var splitPlan = doc.Native is { Clones.Count: > 0 }
            ? NativeSplitRestorePlan.From(doc.Native)
            : NativeSplitRestorePlan.Empty;
        if (splitPlan.HasClones)
        {
            var allCars = candidate.Trains.SelectMany(t => t.Vehicles)
                .ToDictionary(v => v.SourceKey, StringComparer.Ordinal);
            if (allCars.Count != candidate.Trains.Sum(t => t.Vehicles.Count))
                throw new InvalidDataException("Duplicate source vehicle identity in the restored candidate");
            foreach (Train train in candidate.Trains)
            {
                if (splitPlan.PreSplitRoster(train.ConsistIndex) is not { } roster) continue;
                var have = train.Vehicles.Select(v => v.SourceKey).ToHashSet(StringComparer.Ordinal);
                var want = roster.ToHashSet(StringComparer.Ordinal);
                if (!have.SetEquals(want))
                    throw new InvalidDataException(
                        "The saved application roster of '" + train.Name + "' does not cover " +
                        "the saved split-clone members; an ordinary save taken while the train " +
                        "was split must capture the pre-split manager roster.");
                var ordered = roster.Select(key => allCars[key]).ToList();
                train.Vehicles.Clear();
                train.Vehicles.AddRange(ordered);
            }
        }
        var assignedIdentities=new HashSet<uint>();
        foreach(var t in doc.Trains)
        {
            var train=candidate.Trains.Single(x=>x.ConsistIndex==t.ConsistIndex);
            if(train.Name!=t.Name||train.Vehicles.Count!=t.Vehicles.Count||!float.IsFinite(t.Speed)||t.Speed<0||!double.IsFinite(t.Distance)||(t.Direction!=1&&t.Direction!=-1))throw new InvalidDataException("Invalid saved train state");
            for(int i=0;i<t.Vehicles.Count;i++)
            {
                var v=t.Vehicles[i];var target=train.Vehicles[i];
                AuthoredVehicleSeed.ValidateSaved(v.AuthoredSeed,target.AuthoredSeed);
                target.BodyInputs.Restore(v.BodyInputs);
                target.BodyDynamics.Restore(v.BodyDynamics);
                target.Highbeam=v.Highbeam??t.Highbeam??true;
                target.DitchFlashing=v.DitchFlashing??t.DitchFlashing??false;
                target.HeadlightPower=v.HeadlightPower??t.Headlight;
                if(v.Class47HighIntensityLight && !Class47HighIntensityLights98.Supports(target.Spec.Traincar))
                    throw new InvalidDataException("Saved high-intensity light has no Class 47 owner.");
                target.Class47HighIntensityLight98=v.Class47HighIntensityLight;
                if(v.NativeIdentity!=0)
                {
                    if(!assignedIdentities.Add(v.NativeIdentity))
                        throw new InvalidDataException("Saved native identity reused across cars");
                    if(uint.MaxValue==v.NativeIdentity)
                        throw new InvalidDataException("Invalid saved native identity");
                    target.NativeIdentity=v.NativeIdentity;
                }

                bool nativeVehicle=NativeVehicle(v,target,out var nativeRow);
                if(v.Name!=target.Name||!nativeVehicle&&MathF.Abs(v.Length-target.Length)>.001f||!float.IsFinite(v.Length)||v.Reversed!=target.Reversed)throw new InvalidDataException("Saved vehicle membership differs");
                if(nativeVehicle)target.RestoreSavedLength(v.Length);
                if(v.TurntableOffset is int offset)
                {
                    var table=tables.Single(x=>x.Record.RecordOffset==offset);
                    if(v.DeckEdgeIndex<0||v.DeckEdgeIndex>=table.DeckEdges.Length||!float.IsFinite(v.DeckEdgeS)||v.DeckEdgeS<0||v.DeckEdgeS>network.Edge(table.DeckEdges[v.DeckEdgeIndex]).Length||(v.Dir!=1&&v.Dir!=-1))throw new InvalidDataException("Invalid saved deck position");
                    target.Pose=new TrackPose {Edge=table.DeckEdges[v.DeckEdgeIndex],S=v.DeckEdgeS,Dir=v.Dir};
                }
                else if(nativeVehicle && nativeRow!.Derailed!=0 && (nativeRow.RigidHistory is not null || nativeRow.OffTrack is not null))
                {
                    // Retain the last rail support reference for application/UI
                    // identity. The saved rigid owner publishes the actual actor.
                    target.Pose=Resolve(v.Source,v.Dir);
                }
                else if(nativeVehicle)
                {
                    if(v.Dir is not (1 or -1) || v.Source is null || !float.IsFinite(v.Source.OffsetM) || v.Source.OffsetM<0 ||
                        v.Source.World.Length is not (0 or 3) || v.Source.World.Any(value=>!float.IsFinite(value)) ||
                        v.Source.Handle!=(uint)nativeRow!.Coordinate.Edge || !refs.TryResolve(v.Source,out _,out _) ||
                        !nativePoses!.TryResolve(new(nativeRow.Coordinate.Edge,nativeRow.Coordinate.Distance,nativeRow.Coordinate.Flipped),out var pose))
                        throw new InvalidDataException("Invalid native source track reference");
                    pose.Dir=v.Dir;target.Pose=pose;
                }
                else target.Pose=Resolve(v.Source,v.Dir);
            }
            if(t.VmDccThrottle is float throttle&&!float.IsFinite(throttle))throw new InvalidDataException("Invalid saved throttle");
            if(t.ControlOwner is not null&&t.ControlOwner is not ("Manual" or "Script" or "Autopilot"))throw new InvalidDataException("Invalid saved control owner");
            if(t.LastCommandedDcc is float lastCommanded&&!float.IsFinite(lastCommanded))throw new InvalidDataException("Invalid saved commanded throttle");
            if(t.ThrottleNotch<0||t.ThrottleNotch>8)throw new InvalidDataException("Invalid saved throttle notch");
            if(t.Reverser is not (-1 or 0 or 1))throw new InvalidDataException("Invalid saved reverser");
            if(t.TrainBrake is < TrainBrakeLevel.Release or > TrainBrakeLevel.Emergency)throw new InvalidDataException("Invalid saved train brake");
            if(!float.IsFinite(t.IndependentBrake)||t.IndependentBrake is < 0f or > 1f)throw new InvalidDataException("Invalid saved independent brake");
            if(t.DynamicBrakeMode is < 0 or > 2)throw new InvalidDataException("Invalid saved dynamic brake mode");
            if(!float.IsFinite(t.DynamicBrakeLevel)||t.DynamicBrakeLevel is < 0f or > 1f)throw new InvalidDataException("Invalid saved dynamic brake level");
            if(!float.IsFinite(t.BrakePipe)||t.BrakePipe is < 0f or > 1f)throw new InvalidDataException("Invalid saved brake pipe");
            if(t.BrakeCylinders is { } cylinders&&(cylinders.Length!=t.Vehicles.Count||cylinders.Any(c=>!float.IsFinite(c)||c is < 0f or > 1f)))throw new InvalidDataException("Invalid saved brake cylinders");
            if(SnapshotPhysics.Validate(t) is { } physicsError)throw new InvalidDataException(physicsError);
            if(SnapshotPhysics.IsLegacy(t))DebugLog.Add(DebugSeverity.Info,"session-load",$"legacy save {t.Name}: no versioned physics state; released/charged defaults applied");
            train.RestoreSnapshot(t.Direction,t.Speed,t.Distance,t.Throttle,t.Brake,t.Consumed);
            train.RestorePhysicsState(t.ThrottleNotch,t.Reverser,t.TrainBrake,t.IndependentBrake,
                t.DynamicBrakeMode,t.DynamicBrakeLevel,t.Handbrake,t.BrakePipe,t.BrakeCylinders,
                t.IndependentCylinders,t.BrakeVehiclePipes);
            SnapshotPhysics.RestoreDynamics(train,t.VehicleDynamics);
            train.Physics.EngineControls.Restore(t.EngineControls);
            train.Physics.StartupParkingBrake=t.StartupParkingBrake;
            if(t.CouplerGraph is not null)train.Coupler.RestoreFromSnapshot(t.CouplerGraph);
            train.Physics.Sanding=t.Sanding;train.Physics.DccLoad=t.DccLoad;
            train.RestoreLightingState(t.Highbeam??true,t.DitchFlashing??false,headlight:t.Headlight);
            train.VmDccThrottle=t.VmDccThrottle;
            train.RestoreControlOwner(t.ControlOwner,t.LastCommandedDcc);
            train.RestoreNativeControl(t.NativeAutopilotMode,t.DccAutomaticBrake);
            if(t.NativeManager is { } managerSnapshot)
            {
                if(managerSnapshot.ManagerId!=0)train.NativeIdentity=managerSnapshot.ManagerId;
                NativeSnapshotRestore.Apply(train,managerSnapshot);
            }
            else train.NativeIdentity=0;
            if(t.VmAutopilotTarget is { } a) {var p=Resolve(a,1);train.VmAutopilotTarget=(p.Edge,p.S);}
            if(t.VmAutopilotTargetRequested is { } b) {var p=Resolve(b,1);train.VmAutopilotTargetRequested=(p.Edge,p.S);}
            train.VmAutopilotLabel=t.VmAutopilotLabel;train.VmAutopilotError=t.VmAutopilotError;train.VmAutopilotReached=t.VmAutopilotReached;train.VmAutopilotStop=t.VmAutopilotStop;
            train.VmAutopilotTargetKind=t.VmAutopilotTargetKind;train.VmAutopilotTargetObjectId=t.VmAutopilotTargetObjectId;
            train.VmAutopilotTargetMinimumSpeed=t.VmAutopilotTargetMinimumSpeed;train.VmAutopilotTargetMinimumDistance=t.VmAutopilotTargetMinimumDistance;
        }
        var restoredDrivers=candidate.Trains.Where(t=>t.Driver is not null).Select(t=>t.Driver!).ToDictionary(d=>d.IdentityKey);
        var driverCars=candidate.Trains.SelectMany(t=>t.Vehicles).ToDictionary(c=>c.SourceKey,StringComparer.Ordinal);
        var assignedDriverCars=restoredDrivers.Values.Where(d=>d.VehicleKey is not null).Select(d=>d.VehicleKey!)
            .ToHashSet(StringComparer.Ordinal);
        foreach(var driver in doc.UnassignedDrivers)
        {
            driver.Validate();
            // This existing pool also retains actual source actors assigned to
            // native clones or later migrated application managers: they can have no
            // application Train.Driver slot. Admit
            // only the complete saved native-manager/vehicle/source-owner join; the VM
            // registry/location validation below remains unchanged.
            bool nativeBound=driver.VehicleKey is{} key&&(SavedCloneDriver(doc,driver,driverCars)||SavedApplicationDriver108(doc,driver,driverCars))&&assignedDriverCars.Add(key);
            if((driver.VehicleKey is not null||driver.Running)&&!nativeBound || !restoredDrivers.TryAdd(driver.IdentityKey,driver))
                throw new InvalidDataException("Invalid unassigned driver state");
        }
        // Per-train snapshot order is not the source World's driver-actor order.
        // The existing verified reciprocal player ledger captures that exact pool
        // order, including unassigned actors, without adding/changing save fields.
        if(!string.IsNullOrEmpty(doc.VmStatics))
        {
            using var savedDriverOrder=JsonDocument.Parse(doc.VmStatics);
            if(savedDriverOrder.RootElement.TryGetProperty("schema",out var poolSchema)&&
                poolSchema.GetString()==InProcessCheckpoint83.Schema)
            {
                var checkpoint=InProcessCheckpoint83.ReadVerifiedDocument(doc.VmStatics);
                if(checkpoint.Sections.TryGetValue("driver-players",out var pool)&&pool.Schema=="trainzlab-driver-players/1")
                {
                    var savedPool=JsonSerializer.Deserialize<InProcessDriverPlayerState83[]>(pool.State.GetRawText(),
                        new JsonSerializerOptions{PropertyNameCaseInsensitive=true})??throw new InvalidDataException("Compiled driver pool order is null.");
                    NativeDriverPlayerOwner78.ValidateCompiledCheckpoint(restoredDrivers,savedPool);
                    var orderedPool=new Dictionary<string,DriverAssignment>(StringComparer.Ordinal);
                    foreach(var row in savedPool)
                        if(restoredDrivers.TryGetValue(row.Key,out var canonical))orderedPool.Add(row.Key,canonical);
                    // Preserve the established absence law for historical rows
                    // lacking a reciprocal player entry; never invent actors.
                    foreach(var row in restoredDrivers)
                        if(!orderedPool.ContainsKey(row.Key))orderedPool.Add(row.Key,row.Value);
                    restoredDrivers=orderedPool;
                }
            }
        }
        candidate.NativeDrivers.BindPool(restoredDrivers);
        if(doc.Native?.World.DriverOwnership is {} driverOwnership)
            NativeDriverOwnershipValidation.ValidateCheckpoint(driverOwnership,restoredDrivers,doc.VmStatics);
        if(doc.Native?.World.TrackGraph is {} trackGraph)
            NativeTrackGraphValidation.ValidateCheckpoint(trackGraph,doc.VmStatics);
        NativeSignalQueryTransportValidation83.Validate(doc,assets);
        candidate.PrepareSignalQueryPublicationsRestore83(doc.SignalQueryTransport83);
        candidate.PrepareSignalQueryRegistryRestore83(doc.SignalQueryRegistry83);
        var commits=new List<Action>();
        if(doc.Turntables.Count!=tables.Count||doc.Turntables.Select(t=>(t.CompoundOwner98,t.RecordOffset)).Distinct().Count()!=doc.Turntables.Count)throw new InvalidDataException("Saved turntable population differs");
        foreach(var t in doc.Turntables)
        {
            var table=tables.Single(x=>x.Record.RecordOffset==t.RecordOffset&&x.Record.Kuid==t.Kuid&&x.Record.CompoundOwner98==t.CompoundOwner98);
            if(!float.IsFinite(t.DeltaDeg)||!float.IsFinite(t.TargetDeltaDeg)||!float.IsFinite(t.SignedVelocityDegPerSec)||MathF.Abs(t.SignedVelocityDegPerSec)>TurntableNetwork.MaxRotationDegPerSec+.001f||t.TargetStop < -1||t.TargetStop>=table.Record.StopYawsDeg.Count||t.Moving&&t.Locked)throw new InvalidDataException("Invalid saved turntable motion");
            if (table.Record.Linear98 is { } linear
                ? t.LinearFrame98 is not float frame || t.LinearTargetStop98 is not int stop ||
                    !linear.ValidState(frame, stop, t.Moving) || t.TargetStop != -1 ||
                    t.DeltaDeg != 0 || t.TargetDeltaDeg != 0 || t.SignedVelocityDegPerSec != 0
                : t.LinearFrame98.HasValue || t.LinearTargetStop98.HasValue)
                throw new InvalidDataException("Invalid saved traverser motion");
            commits.Add(() =>
            {
                table.DeltaDeg = t.DeltaDeg;
                table.TargetDeltaDeg = t.TargetDeltaDeg;
                table.SignedVelocityDegPerSec = t.SignedVelocityDegPerSec;
                table.Moving = t.Moving;
                table.Locked = t.Locked;
                table.TargetStop = t.TargetStop;
                table.LinearFrame98 = t.LinearFrame98 ?? 0;
                table.LinearTargetStop98 = t.LinearTargetStop98 ?? 0;
            });
        }
        var junctionKeys=new HashSet<(int,int)>();
        var savedPointRows=new Dictionary<(int Vertex,int Incoming),int>();
        foreach(var j in doc.Junctions)
        {
            Vector3 location=V(j.Vertex);var pose=Resolve(j.Incoming,1);var edge=network.Edge(pose.Edge);
            int vertex=(network.Vertex(edge.A)-location).Length<.01f?edge.A:(network.Vertex(edge.B)-location).Length<.01f?edge.B:-1;
            if(vertex<0||!network.ValidSwitchDirection(vertex,j.Direction)||!junctionKeys.Add((vertex,pose.Edge)))throw new InvalidDataException("Invalid saved junction");
            savedPointRows.Add((vertex,pose.Edge),j.Direction);
            commits.Add(()=>network.SetSwitchDirection(vertex,pose.Edge,j.Direction));
        }
        if(doc.Crossings.Count!=crossings.Count)throw new InvalidDataException("Saved crossings differ");
        var crossingSet=new HashSet<CrossingVisual>();
        foreach(var c in doc.Crossings)
        {
            var crossing=crossings.Single(x=>x.Kuid==c.Kuid&&x.NativeOwner98==c.NativeOwner98&&(x.Position-V(c.Position)).Length<.001f);
            if(!crossingSet.Add(crossing)||!float.IsFinite(c.Phase)||c.Phase<0||c.Phase>crossing.OpenPhase98)throw new InvalidDataException("Invalid saved barrier phase");
            commits.Add(()=>{crossing.Phase=c.Phase;crossing.Closed=c.Closed;crossing.Updates=c.Updates;publishCrossing?.Invoke(crossing);crossing.Updates=c.Updates;});
        }
        if(doc.Ui.RoamingCamera is not null &&
            !NativeRoamingCamera.Validate(doc.Ui.RoamingCamera,out string roamingReason))
            throw new InvalidDataException("Invalid saved roaming camera: "+roamingReason);
        CameraSaveAdmission137.ValidateMapOwner(doc.Ui);
        DriverMapViewport10.ValidateState(doc.Ui, doc.Native);
        if(doc.Ui.InteriorLook is {} look&&(look.Version!=1||!float.IsFinite(look.Yaw)||!float.IsFinite(look.Pitch)||
            !CameraSaveAdmission137.IsInteriorMode(CameraSaveAdmission137.UnderlyingMode(doc.Ui))||
            !candidate.Trains.SelectMany(t=>t.Vehicles).Any(v=>v.SourceKey==look.Vehicle)))
            throw new InvalidDataException("Invalid saved original interior look owner.");
        var camera=V(doc.Ui.CameraPosition);
        var cameraOffset=V(doc.Ui.CameraOffset);
        if(doc.Ui.LastDccSign is not (1 or -1) || doc.Ui.CameraMode is not ("Free roaming view" or "Chase view" or "Lineside view" or "Map view" or "Internal View" or "Cab interior view"))
            throw new InvalidDataException("Invalid driver camera/control state");
        bool emptyRouteCamera115 = assets.RouteQuickDrive115 is not null &&
            doc.Ui.CameraMode is "Free roaming view" or "Map view";
        // An edited world can save the active camera mode with no selected
        // consist. A saved interior look still needs its actual vehicle.
        bool emptyEditedUserCamera98 = verifiedEditedUserSource && doc.Ui.InteriorLook is null;
        bool emptyNativeCamera98 = candidate.Trains.Count == 0 && doc.Ui.ConsistIndex == 0 &&
            (emptyRouteCamera115 || emptyEditedUserCamera98);
        bool exactCabOwner137=CameraSaveAdmission137.InteriorOwnerMatches(doc.Ui,candidate.Trains,
            doc.Native?.Clones,candidate.NativeDrivers.Drivers,doc.Native?.Trains);
        if (!exactCabOwner137 && doc.Native is not null && doc.Ui.InteriorLook is { } selectedLook)
        {
            var selection = RestoredCameraSelection149.Prepare(candidate, candidate.Trains, doc);
            if (selection.SavedMiscOwner && !selection.NativeClone && selection.Vehicle == selectedLook.Vehicle &&
                selection.ConsistIndex == doc.Ui.ConsistIndex)
            {
                var selected = candidate.Trains.SelectMany(train => train.Vehicles).Single(car => car.SourceKey == selection.Vehicle);
                exactCabOwner137 = CameraSaveAdmission137.HasAdmittedInterior98(selected, assets.Cabs);
            }
        }
        if(doc.Ui.CameraMode=="Map view"&&CameraSaveAdmission137.IsInteriorMode(CameraSaveAdmission137.UnderlyingMode(doc.Ui))&&doc.Ui.InteriorLook is not null&&!exactCabOwner137)
            throw new InvalidDataException("Invalid saved Map interior camera source owner.");
        float minimumFov137=CameraSaveAdmission137.MinimumFov(doc.Ui,exactCabOwner137);
        if(!float.IsFinite(doc.Ui.CameraYaw)||!float.IsFinite(doc.Ui.CameraPitch)||doc.Ui.CameraFovDegrees<minimumFov137||doc.Ui.CameraFovDegrees>100||!float.IsFinite(doc.Ui.CameraFovDegrees)||doc.Ui.CameraNear<=0||!float.IsFinite(doc.Ui.CameraNear)||!emptyNativeCamera98&&(doc.Ui.ConsistIndex<0||doc.Ui.ConsistIndex>=candidate.Trains.Count))throw new InvalidDataException("Invalid saved camera");
        var portalKeys=new HashSet<(int,int)>();
        foreach(var p in doc.Portals)
            if(p.Train<0||p.Train>=candidate.Trains.Count||p.Portal<0||p.Portal>=assets.Portals.Count||!float.IsFinite(p.Depth)||!portalKeys.Add((p.Train,p.Portal)))
                throw new InvalidDataException("Invalid saved portal passage");
        // I4: the saved native continuation block is part of the coordinated state, so it is
        // validated against the detached candidate here, before the caller publishes anything.
        // A malformed/newer block therefore refuses the whole load instead of committing the
        // application candidate and only then failing the native install. This IS the ordinary
        // restore path, so it authorizes the active-split/deferred restore lifecycle the
        // session will run after composition; a caller that only validates must not opt in.
        if(doc.Native is { } native)
        {
            // Migration operates on the detached document. Contradictory legacy point rows
            // refuse here, before any turntable/network/candidate commit is published.
            if(native.Junctions is null)
                native.Junctions=NativeJunctionController.RecoverLegacySave(assets,network,savedPointRows);
            NativeContinuation.ValidateForRestoreWithSceneryProof98(native,candidate,assets,
                allowActiveClones:true,sceneryAppend);
        }
        VehicleSoundScriptSystem.ValidateContinuation(assets,doc.VehicleAudio,doc.SimClock,candidate);
        return new Result(candidate,restoredDrivers,commits,
            new CameraState(camera,cameraOffset,doc.Ui.CameraYaw,doc.Ui.CameraPitch,
                doc.Ui.CameraFovDegrees,doc.Ui.CameraNear,doc.Ui.CameraMode,
                doc.Ui.LastDccSign,doc.Ui.ConsistIndex),
            doc.Portals.ToArray())
        {
            Continuations = continuationValidation,
        };
    }

    private static bool SavedCloneDriver(SessionSnapshotDoc doc,DriverAssignment driver,
        IReadOnlyDictionary<string,TrainVehicle> cars)
    {
        if(!driver.SourceVmOwned||driver.VehicleKey is not{} key||doc.Native is not{} native||
            native.World.DriverOwnership is not{} ownership||!cars.TryGetValue(key,out var car))return false;
        var clones=native.Clones.Where(c=>c.Members.Contains(key)).ToArray();
        var physical=native.Vehicles.Where(v=>v.Id==key).ToArray();
        var actors=ownership.Drivers.Where(d=>d.Key==driver.IdentityKey).ToArray();
        if(clones.Length!=1||physical.Length!=1||actors.Length!=1||
            native.Trains.Any(t=>t.Members.Contains(key)))return false;
        var clone=clones[0];var location=physical[0];var actor=actors[0];
        if(location.ManagerLinkWord!=clone.ManagerIdentity||clone.ManagerIdentity==0||
            (clone.Retired?location.MotionBlockerWord<1:location.MotionBlockerWord!=0)||
            actor.NativeScriptIdentity!=driver.NativeScriptIdentity)return false;
        uint manager=0;bool primary=false;
        if(!clone.Retired&&car.Spec.Powered)
        {
            if(car.Spec.OriginalDccDisabledByte is not byte disabled)return false;
            manager=clone.ManagerIdentity;primary=(disabled^1)!=0;
        }
        return actor.Manager==manager&&actor.Primary==primary;
    }
    private static bool SavedApplicationDriver108(SessionSnapshotDoc doc,DriverAssignment driver,
        IReadOnlyDictionary<string,TrainVehicle> cars)
    {
        if(!driver.SourceVmOwned||driver.VehicleKey is not{} key||doc.Native is not{} native||
            native.World.DriverOwnership is not{} ownership||!cars.TryGetValue(key,out var car)||
            driver.NativeScriptIdentity is null)return false;
        var trains=native.Trains.Where(t=>!t.Consumed&&t.Members.Contains(key)).ToArray();
        var physical=native.Vehicles.Where(v=>v.Id==key).ToArray();
        var actors=ownership.Drivers.Where(d=>d.Key==driver.IdentityKey).ToArray();
        if(trains.Length!=1||physical.Length!=1||actors.Length!=1||
            native.Clones.Any(c=>c.Members.Contains(key)))return false;
        var location=physical[0];var actor=actors[0];uint identity=trains[0].NativeIdentity;
        // Clone assignment has no application Train.Driver slot. Real coupling
        // can move that same source actor/car to an application manager. Keep
        // the pool entry only through its complete saved native ownership join.
        if(identity is 0 or uint.MaxValue||location.NativeIdentity!=car.NativeIdentity||
            location.ManagerLinkWord!=identity||location.MotionBlockerWord!=0||
            actor.NativeScriptIdentity!=driver.NativeScriptIdentity)return false;
        uint manager=0;bool primary=false;
        if(car.Spec.Powered)
        {
            if(car.Spec.OriginalDccDisabledByte is not byte disabled)return false;
            manager=identity;primary=(disabled^1)!=0;
        }
        return actor.Manager==manager&&actor.Primary==primary;
    }
}
