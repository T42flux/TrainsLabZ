using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Renderer adapter the readback bridge publishes native actors through. The
/// production implementation is the loaded <see cref="Scene"/>; a headless host may supply
/// none, in which case only the application fields are read back.</summary>
public interface INativeActorSink
{
    /// <summary>Publish one vehicle actor on the *rendered* rail path. The native body
    /// point/orientation and the native rail span frame are truth for along-track progress
    /// and attitude; the sink composes the drawn-rail body/bogie frames with the native
    /// attitude deviation. Returns the render position the renderer actually used.</summary>
    Vector3 PublishNativeActor(int consistIndex, int vehicleIndex, Vector3 bodyPosition,
        Quaternion bodyOrientation, Quaternion nativeRailOrientation,
        TrackPose supportPose, bool visible);
}

/// <summary>READBACK BRIDGE (I3-actor), not native continuation.
///
/// The installed native world advances independent per-car authored coordinates, bodies,
/// bogie frames and manager/member speeds. The normal application still renders, draws its
/// HUD and writes its save from the application train fields (speed, distance, vehicle poses)
/// and the scene's consist actors. This class is the one explicit seam that copies the
/// current native results INTO those application fields, and mirrors the player's applied
/// manual command the other way into the native manager's DCC demand/reverser stores so the
/// native world is actually driven.
///
/// Honesty boundary:
/// * It publishes *current* values read from the native owners every frame. It invents no
///   motion: a parked native car publishes speed 0 and its sampled native body. The
///   *rendered* actor position is the native along-track progress projected onto the
///   rendered track.bin rail path (plus the renderer's existing rail-head adapter);
///   the raw native body point is kept in <see cref="Car.NativePosition"/> as truth, and
///   the projection error is recorded per car. This is deliberate: the authored handle/arc
///   domain and the tessellated application rails are distinct and disagree by up to
///   ~1.43 m laterally on part of the Outback curve, and the visual must stay on the rails
///   the player sees rather than follow the off-rail authored delta.
/// * The rendered body attitude is the drawn rail frame carrying the native body's
///   attitude deviation from the native rail span frame
///   (<see cref="NativeVisualPlacement"/>), so native pitch/roll still apply while yaw and
///   grade follow the drawn rail. Native body/bogie frames stay recorded separately.
/// * The application poses are an app-network *projection* of the native current coordinate
///   (the same rail domain), needed because the authored handle/arc domain is not the
///   tessellated application edge domain. The projection error is recorded per car.
/// * The application distance is a derived mirror: the native manager/member speed
///   integrated over the frames in which the native per-car coordinate actually advanced.
///   The native world does not carry the application's distance field.
/// * Nothing here stores or restores the native graph; the normal save still writes the
///   readback fields and a restore continues on the application mover (named refusal in
///   <see cref="NativeNormalSession.Start"/>). Package C / I4 owns real native continuation.
/// * The fitted pose writers are refused while this bridge owns the pose
///   (<see cref="Train.NativeReadbackOwnsPose"/>), so <c>ApplyTrainPoses</c>, a scenery
///   refresh or the legacy mover cannot overwrite the independent native results.</summary>
public sealed partial class NativeNormalReadback
{
    /// <summary>The native sector grid used to unwrap a sampled point into world axes
    /// (the same 720 m cell the authored route position uses).</summary>
    public const float SectorSize = 720f;

    private readonly TrainSim _world;
    private readonly NativeProductionWorld _native;
    private readonly NativeAuthoredWorldBinding _binding;
    private readonly INativeActorSink? _sink;
    private readonly NativeRailPoseMap? _railPoses;

    internal NativeRailPoseMap? StartupRailPoses98(SceneAssets assets, TrackNetwork network, NativeAuthoredTrackRoute route)
        => _railPoses is { } poses && poses.IsFor97f11(assets, network, route) ? poses : null;
    private readonly Dictionary<TrainVehicle, Car> _cars = [];
    private readonly Dictionary<object, Manager> _managers =
        new(ReferenceEqualityComparer.Instance);
    private NativeProductionWorld.Manager[] _order = [];
    public NativeReadbackTimings83 LastPublicationTimings83 {get;private set;}
    private NativeReadbackTimings83 publicationTimings83;
    private bool measurePublication83;
    private long PublicationStamp83()=>measurePublication83?System.Diagnostics.Stopwatch.GetTimestamp():0;
    private double PublicationElapsed83(long stamp)=>measurePublication83?System.Diagnostics.Stopwatch.GetElapsedTime(stamp).TotalMilliseconds:0;

    /// <summary>Completed frames the readback published (one per advanced native frame).</summary>
    public long PublishedFrames { get; private set; }
    /// <summary>Per-car publications in total (frames x members).</summary>
    public long CarsPublished { get; private set; }
    /// <summary>Frames in which the applied manual command was mirrored into the native
    /// manager demand/reverser stores.</summary>
    public long ControlFrames { get; private set; }
    /// <summary>Managers whose demand store the control bridge wrote last frame.</summary>
    public int LastDrivenManagers { get; private set; }
    /// <summary>Renderer actor publications whose four inputs were bit-identical to that
    /// car's previous publication (the publication still ran). This is the measured
    /// opportunity for the separate P2 change that would gate the scene sink itself; it
    /// changes no published value, so the decision can be made on a count instead of an
    /// estimate.</summary>
    public long RedundantActorPublications83 { get; private set; }
    /// <summary>Actors published through the renderer sink in total.</summary>
    public long ActorsPublished { get; private set; }
    /// <summary>Per-car app-network projections that needed the whole-network search.</summary>
    public long GlobalProjections { get; private set; }
    /// <summary>Largest app-network projection error seen on the last frame, metres.</summary>
    public float LastMaxProjectionError { get; private set; }
    /// <summary>The car that produced last frame's largest app-network projection error.</summary>
    public Car? LastWorstProjectionCar { get; private set; }
    /// <summary>Largest app-network projection error ever seen, metres.</summary>
    public float MaxProjectionError { get; private set; }
    /// <summary>Last frame's member count.</summary>
    public int LastMemberCount { get; private set; }
    /// <summary>The last published manager order (live Trains and active split clones).</summary>
    public IReadOnlyList<NativeProductionWorld.Manager> LastOrder => _order;

    /// <summary>One vehicle's current native result and its application mirror.</summary>
    public sealed class Car
    {
        public required TrainVehicle Vehicle { get; init; }
        public required NativeSourceVehicleGeometry.Vehicle Geometry { get; init; }
        /// <summary>The native current coordinate the mirror was taken from.</summary>
        public NativeTrackCoordinate Coordinate { get; set; }
        public bool Published { get; set; }
        /// <summary>build97-fix7: the visual rail orientation/actor lag the geometry (far car); refresh when next due.</summary>
        internal bool VisualStale97f7;
        /// <summary>build97-fix7: stagger of the far-car visual refresh (0..7).</summary>
        internal int VisualSlot97f7;
        /// <summary>build97-fix8: this car's parallel pre-pass results (used only for identical inputs).</summary>
        internal Pre97f8? PrepassData97f8;
        /// <summary>The native current body (centre point + orientation + grade).</summary>
        public NativeVehicleBodyPoseResult Body { get; set; }
        /// <summary>Native body centre in render axes (east, up, -north), unadapted.</summary>
        public Vector3 NativePosition { get; set; }
        /// <summary>Previous frame's native body centre, render axes.</summary>
        public Vector3 PreviousNativePosition { get; set; }
        /// <summary>Native body attitude from the authored bogie contacts, native axes.</summary>
        public Quaternion NativeRailOrientation { get; set; } = Quaternion.Identity;
        /// <summary>Native body attitude deviation from its own rail frame, degrees. This is
        /// what the rendered attitude carries over the drawn rail frame.</summary>
        public float AttitudeDeviationDegrees { get; set; }
        /// <summary>Renderer position after the drawn-rail projection and rail-head adapter.</summary>
        public Vector3 PublishedPosition { get; set; }
        /// <summary>The drawn rail centre at the projected pose (graph point, before the
        /// rail-head adapter) the rendered body was placed on.</summary>
        public Vector3 RailPosition { get; set; }
        /// <summary>Per-bogie parent-local orientations, ordered like the bogey parts.</summary>
        public Quaternion[] BogieLocal { get; set; } = [];
        /// <summary>The application-network projection of the native position (readback).</summary>
        public TrackPose Pose { get; set; }
        public bool PoseValid { get; set; }
        public float ProjectionError { get; set; }
        public long Publications { get; set; }
        /// <summary>The native coordinate advanced (or was published first) this frame.</summary>
        public bool Changed { get; set; }
        /// <summary>build97-fix3: routing revision the cached <see cref="RailPosition"/> was sampled under.</summary>
        public long RailRevision97f3 { get; set; } = -1;
    }

    /// <summary>One native manager's current result and its application mirror.</summary>
    public sealed class Manager
    {
        public required object Key { get; init; }
        public required NativeProductionWorld.Manager Owner { get; init; }
        public required NativeManagerControlGraph Graph { get; init; }
        /// <summary>Native manager +0x1e8 shared speed, native sign.</summary>
        public float SignedSpeed { get; set; }
        /// <summary>Published application speed magnitude, m/s.</summary>
        public float Speed { get; set; }
        /// <summary>Derived application distance mirror, metres (data-order sign).</summary>
        public double Distance { get; set; }
        public bool DistanceSeeded { get; set; }
        public long Publications { get; set; }
        public IReadOnlyList<Car> Cars { get; set; } = [];
        public Train Train => Owner.Train;
        public string Name => Owner.Name;
    }

    public NativeNormalReadback(TrainSim world, NativeProductionWorld native,
        NativeAuthoredWorldBinding binding, INativeActorSink? sink = null, SceneAssets? assets = null,
        bool restoredControls=false)
        : this(world, native, binding, sink, assets, restoredControls, null) { }

    internal NativeNormalReadback(TrainSim world, NativeProductionWorld native,
        NativeAuthoredWorldBinding binding, INativeActorSink? sink, SceneAssets? assets,
        bool restoredControls, NativeRailPoseMap? startupRailPoses)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(native);
        ArgumentNullException.ThrowIfNull(binding);
        if (!ReferenceEquals(native, world.NativeWorld))
            throw new InvalidOperationException(
                "The readback bridge must observe the installed native world.");
        if (!ReferenceEquals(binding, world.AuthoredGeometry))
            throw new InvalidOperationException(
                "The readback bridge must observe the world's bound authored geometry.");
        _world = world;
        _native = native;
        _binding = binding;
        _sink = sink;
        if (assets is not null)
            _railPoses = startupRailPoses is { } shared && shared.IsFor97f11(assets, world.Network, binding.Route.Route)
                ? shared : new NativeRailPoseMap(assets, world.Network, binding.Route.Route);
        foreach (Train train in world.Trains)
        {
            train.NativeReadbackOwnsPose = true;
            train.NativeTurnaround=()=>world.TurnaroundNativeManager(train);
            train.NativeFrontPose=()=>EndpointPoseOf(train,true);
            train.NativeRearPose=()=>EndpointPoseOf(train,false);
        }
        foreach(var owner in native.Managers)
        {
            if(owner.Clone is not null)continue;
            var state=owner.ManagerGraph.State;
            if(state.DesktopInputs is not null)continue;
            if(!restoredControls)NativeDesktopControlInputs.Publish(state,owner.Train,initial:true);
            else state.DesktopInputs=NativeDesktopControlInputs.Sample(owner.Train);
        }
    }

    /// <summary>The readback record for one live manager key (Train or split clone).</summary>
    public Manager? ManagerOf(object? key)
        => key is not null && _managers.TryGetValue(key, out Manager? manager) ? manager : null;

    /// <summary>The readback record for one train manager.</summary>
    public Manager? ManagerOf(Train train) => ManagerOf((object?)train);

    /// <summary>The readback record for one vehicle, or null when it is not a member of the
    /// current native manager order.</summary>
    public Car? CarOf(TrainVehicle vehicle)
        => vehicle is not null && _cars.TryGetValue(vehicle, out Car? car) ? car : null;

    /// <summary>Mirror the player's applied manual command into the native manager stores.
    /// The native main phase reads manager+0xc4 (DCC demand) and the per-car control tick
    /// consumes it as the handle input; the manager reverser selects the force direction.
    /// Called once per frame before the native step. A nonzero demand also releases the
    /// legacy startup-parking flag, which is this port's initialization policy for exported
    /// parked stock and has no native manager analogue.</summary>
    public void PublishControlInputs()
    {
        var managers = _native.Managers;
        int driven = 0;
        foreach (NativeProductionWorld.Manager owner in managers)
        {
            // A clone has its own copied controls and no application Train of
            // its own. owner.Train is provenance, not its control owner. Writing
            // it here used to drive every detached clone from its source train.
            if (owner.Clone is not null) continue;
            Train train = owner.Train;
            // Newly attached detached/contact managers did not exist when the
            // session constructor claimed pose ownership. They use this SAME
            // native input/readback path and must not fall back to the legacy
            // pose/reversal writer merely because their Train was added later.
            train.NativeReadbackOwnsPose = true;
            train.NativeTurnaround=()=>_world.TurnaroundNativeManager(train);
            train.NativeFrontPose=()=>EndpointPoseOf(train,true);
            train.NativeRearPose=()=>EndpointPoseOf(train,false);
            NativeManagerState state = owner.ManagerGraph.State;
            if(NativeDesktopControlInputs.Publish(state,train))driven++;
        }
        LastDrivenManagers = driven;
        ControlFrames++;
    }

    /// <summary>The application's applied manual demand (0..1) for a train. Only real
    /// applied state is read: the cab notch, the accepted DCC command, the keyboard
    /// throttle bool, and the brake/handbrake interlocks. An autopilot target has no native
    /// producer yet and therefore publishes no demand (named in the session limits).</summary>
    public static float AppliedDemand(Train train)
    {
        ArgumentNullException.ThrowIfNull(train);
        if (train.Brake || train.Physics.Handbrake ||
            train.Physics.TrainBrake >= TrainBrakeLevel.Partial)
            return 0f;
        float demand;
        if (train.Physics.ThrottleNotch > 0)
            demand = train.Physics.ThrottleNotch / 8f;
        else if (train.VmDccThrottle is float dcc)
            // Registered native SetDCCThrottle0x563a7c uses the exact
            // binary32 inclusive [-.001,+.001] neutral band.
            demand = dcc >= -.001f&&dcc <= .001f ? 0f : MathF.Abs(dcc);
        else if (train.Throttle)
            demand = 1f;
        else
            demand = 0f;
        if (!float.IsFinite(demand)) return 0f;
        return Math.Clamp(demand, 0f, 1f);
    }

    /// <summary>Publish the current native results into the render/HUD/save consumers.
    /// Called after the native advance, so every value is the frame's committed state.</summary>
    public void Publish(float dt)=>Publish(dt,true);
    // fix3: false on all but the last fixed step of a frame. The actor sink (Scene's renderer adapter:
    // draw frames, GPU parts, visibility) then runs once per frame; car poses, rail positions, speeds
    // and distances still publish on every step for the gameplay readers between steps.
    private bool _publishActors83=true;
    public long DeferredActorPublications83 {get;private set;}
    public void Publish(float dt,bool publishActors)
    {
        if (!float.IsFinite(dt) || dt < 0)
            throw new ArgumentOutOfRangeException(nameof(dt));
        _publishActors83=publishActors;
        measurePublication83=_native.MeasureFrameTimings83;publicationTimings83=default;
        var managers = _native.Managers;
        if (managers is not NativeProductionWorld.Manager[] validated ||
            !_order.AsSpan().SequenceEqual(validated))
            _order = managers.ToArray();
        Prepass97f8(_order); // build97-fix8: pure per-car maths in parallel; the loop below takes it for identical inputs
        float lastError = 0f;
        Car? worst = null;
        int memberCount = 0;
        foreach (NativeProductionWorld.Manager owner in _order)
        {
            Manager state = ManagerFor(owner);
            NativeManagerControlGraph graph = owner.ManagerGraph;
            float signed = graph.State.SignedSpeed;
            if (!float.IsFinite(signed))
                throw new InvalidDataException(
                    "The native manager '" + owner.Name + "' published a non-finite speed.");
            state.SignedSpeed = signed;
            state.Speed = MathF.Abs(signed);
            var members = owner.Members;
            var previousCars = state.Cars;
            List<Car>? changedCars = previousCars.Count == members.Count ? null : new(members.Count);
            bool moved = false;
            for (int i = 0; i < members.Count; i++)
            {
                Car car = UpdateCar(members[i], out bool advanced);
                if (advanced) moved = true;
                if (changedCars is null && !ReferenceEquals(previousCars[i], car))
                {
                    changedCars = new(members.Count);
                    for (int previous = 0; previous < i; previous++)
                        changedCars.Add(previousCars[previous]);
                }
                changedCars?.Add(car);
                memberCount++;
                if (car.ProjectionError > lastError)
                {
                    lastError = car.ProjectionError;
                    worst = car;
                }
            }
            if (changedCars is not null) state.Cars = changedCars;
            if (owner.Clone is null && owner.Train is { } train)
            {
                if (!state.DistanceSeeded)
                {
                    state.Distance = train.Distance;
                    state.DistanceSeeded = true;
                }
                if (members.Count > 0)
                {
                    // SignedSpeed is the native manager axis (opposite the
                    // application's data-order distance). Conceptual forward may
                    // change while rolling and must not reverse this integral.
                    if (moved) state.Distance -= signed * dt;
                    train.PublishNativeReadback(state.Speed, state.Distance, FrontPoseOf(train));
                }
            }
            state.Publications++;
        }
        LastMemberCount = memberCount;
        LastMaxProjectionError = lastError;
        LastWorstProjectionCar = worst;
        MaxProjectionError = MathF.Max(MaxProjectionError, lastError);
        CarsPublished += memberCount;
        PublishedFrames++;
        _world.ObserveSignalMotionReadback50(this,_order,PublishedFrames);
        LastPublicationTimings83=publicationTimings83;
    }

    /// <summary>Give up pose ownership (native suspension/teardown): the application mover
    /// resumes from the last published readback values.</summary>
    public void Detach()
    {
        foreach (Train train in _world.Trains)
        {
            train.NativeReadbackOwnsPose = false;
            train.NativeTurnaround=null;
            train.NativeFrontPose=train.NativeRearPose=null;
        }
    }

    private Manager ManagerFor(NativeProductionWorld.Manager owner)
    {
        object key = owner.Key;
        if (_managers.TryGetValue(key, out Manager? manager))
        {
            if (!ReferenceEquals(manager.Owner, owner))
                throw new InvalidDataException(
                    "The native manager record for '" + owner.Name +
                    "' was replaced without its readback owner.");
            return manager;
        }
        manager = new Manager { Key = key, Owner = owner, Graph = owner.ManagerGraph };
        _managers.Add(key, manager);
        return manager;
    }

    private Car UpdateCar(TrainVehicle vehicle, out bool advanced)
    {
        if (!_cars.TryGetValue(vehicle, out Car? car))
        {
            NativeSourceVehicleGeometry.Vehicle geometry = vehicle.SourceGeometry
                ?? throw new InvalidDataException(
                    "No native source geometry owner for car '" + vehicle.SourceKey +
                    "'; the readback cannot publish a fabricated pose.");
            car = new Car { Vehicle = vehicle, Geometry = geometry, VisualSlot97f7 = _cars.Count & 7 };
            _cars.Add(vehicle, car);
        }
        if(_world.TryGetNativeOffTrack(vehicle,out var offTrack))
            return UpdateOffTrackCar(car,offTrack,out advanced);
        NativeTrackCoordinate coordinate = car.Geometry.Coordinate;
        advanced = car.Published && (coordinate.Edge != car.Coordinate.Edge ||
            coordinate.Flipped != car.Coordinate.Flipped ||
            MathF.Abs(coordinate.Distance - car.Coordinate.Distance) > 1e-5f);
        car.Changed = !car.Published || advanced;
        // P3 rail/bogie gating. SampleNativeRailOrientation and UpdateBogies are functions of
        // the authored coordinate plus the vehicle's immutable offsets/parts and the retained
        // body pose; NativeSourceVehicleGeometry.EnsureBody returns the body it cached and only
        // resamples inside PublishCoordinate (a coordinate change). An exactly equal coordinate
        // therefore reproduces bit-identical samples, so the previous values are the result.
        // `Changed` keeps the owner's 0.001 m publication threshold; this predicate is the
        // strict bitwise test and is a subset of `Changed`, so no frame that `Changed` would
        // rebuild is skipped here.
        bool geometryChanged = !car.Published || coordinate.Edge != car.Coordinate.Edge ||
            coordinate.Flipped != car.Coordinate.Flipped ||
            BitConverter.SingleToUInt32Bits(coordinate.Distance) !=
                BitConverter.SingleToUInt32Bits(car.Coordinate.Distance);
        car.Coordinate = coordinate;
        long stamp83=PublicationStamp83();
        NativeVehicleBodyPoseResult body = _binding.Geometry.EnsureBody(car.Geometry);
        // A stationary authored coordinate can still move with its owning bridge.
        geometryChanged|=car.Body!=body;
        car.Changed|=geometryChanged;
        car.Body = body;
        car.NativePosition = RenderPosition(body.Centre.Coordinates);
        NoteFarAnimation97f8(car); // build97-fix8
        publicationTimings83.Body+=PublicationElapsed83(stamp83);stamp83=PublicationStamp83();
        // build97-fix7: the rail orientation only tilts the drawn body; far beyond the draw distance it refreshes when due.
        bool visual97f7 = VisualDue97f7(car);
        if (geometryChanged) car.VisualStale97f7 = true;
        bool railRefreshed97f7 = false;
        if (visual97f7 && car.VisualStale97f7)
        {
            car.NativeRailOrientation = PreRail97f8(car, out var preRail97f8) ? preRail97f8 : SampleNativeRailOrientation(car); // build97-fix8
            car.VisualStale97f7 = false; railRefreshed97f7 = true;
        }
        if(geometryChanged)
        {
            publicationTimings83.Rail+=PublicationElapsed83(stamp83);stamp83=PublicationStamp83();
            // UpdateBogies also republishes the retained per-bogie local rotations through
            // TrainSim.PublishNativeBogieHistory. That store is a validated copy of exactly
            // these quaternions, so not re-storing them on an unchanged coordinate leaves the
            // retained state identical to a re-store.
            UpdateBogies(car);
            publicationTimings83.Bogies+=PublicationElapsed83(stamp83);stamp83=PublicationStamp83();
        }
        UpdatePose(car);
        // build97-fix3: an unchanged car keeps its drawn-rail position (same pose, same network routing).
        long railRevision97f3 = _world.Network.RoutingRevision83;
        if (geometryChanged || car.RailRevision97f3 != railRevision97f3)
        { car.RailPosition = PreRailPosition97f8(car, railRevision97f3, out var railPosition97f8) ? railPosition97f8 : _world.Network.PositionAt(car.Pose); car.RailRevision97f3 = railRevision97f3; } // build97-fix8
        publicationTimings83.Pose+=PublicationElapsed83(stamp83);stamp83=PublicationStamp83();
        if (_sink is not null&&!_publishActors83)
        {
            DeferredActorPublications83++; // fix3: the frame's last step publishes this car's actor
        }
        else if (_sink is not null && !visual97f7)
        {
            // build97-fix7: far car, not due: the scene keeps its last actor (refreshed every 8th frame).
        }
        else if (_sink is not null)
        {
            if(!geometryChanged)RedundantActorPublications83++;
            car.PublishedPosition = _sink.PublishNativeActor(vehicle.SourceConsistIndex,
                vehicle.SourceVehicleIndex, car.NativePosition, body.Orientation,
                car.NativeRailOrientation, car.Pose, true);
            ActorsPublished++;
        }
        else
        {
            car.PublishedPosition = car.RailPosition;
        }
        publicationTimings83.Actor+=PublicationElapsed83(stamp83);
        if (railRefreshed97f7) // build97-fix3/fix7: both orientations only change with the geometry
            car.AttitudeDeviationDegrees = NativeVisualPlacement.AttitudeDeviationDegrees(
                car.NativeRailOrientation, body.Orientation);
        car.Published = true;
        car.Publications++;
        return car;
    }

    /// <summary>The native body's own rail span frame (the unadjusted
    /// <see cref="NativeBodyOrientation.FromBogiePoints"/> result the sampled body was built
    /// from). The rendered attitude carries the deviation between this frame and the body,
    /// which is the native suspension/body-input attitude, not the authored yaw/grade.</summary>
    private Quaternion SampleNativeRailOrientation(Car car)
    {
        NativeAuthoredTrackRoute route = _binding.Route.Route;
        NativeVehicleTrackOffsets offsets = car.Geometry.Offsets;
        NativeTrackCoordinate front = NativeTrackTraversal.Advance(route,
            car.Geometry.Coordinate, offsets.Bogie0).Coordinate;
        NativeTrackCoordinate rear = NativeTrackTraversal.Advance(route,
            car.Geometry.Coordinate, offsets.Bogie1).Coordinate;
        NativeSectorPoint frontPoint = route.SamplePoint(front).Coordinates;
        NativeSectorPoint rearPoint = route.SamplePoint(rear).Coordinates;
        return NativeBodyOrientation.FromBogiePoints(
            new NativeVehicleTrackPoint(frontPoint, 0),
            new NativeVehicleTrackPoint(rearPoint, 0), car.Geometry.SpanHeightFlag);
    }

    /// <summary>The per-bogie parent-local orientation from the authored route samples, the
    /// same producer the decoded bogie query uses (item+0x38 -> 0x54ce48 -> 0x54e450).
    /// Sampling order matches <see cref="NativeSourceVehicleGeometry.BogieHeadings"/>.</summary>
    private void UpdateBogies(Car car)
    {
        if (PreBogies97f8(car)) { _world.PublishNativeBogieHistory(car.Vehicle, car.BogieLocal); return; } // build97-fix8
        var parts = car.Vehicle.SourceParts;
        int count = 0;
        foreach (ConsistPartData part in parts)
            if (part.IsBogey) count++;
        if (car.BogieLocal.Length != count)
            car.BogieLocal = new Quaternion[count];
        if (count != 0) FillBogieReadback98(car, parts, car.BogieLocal);
        _world.PublishNativeBogieHistory(car.Vehicle,car.BogieLocal);
    }

    private void FillBogieReadback98(Car car, IReadOnlyList<ConsistPartData> parts,
        Quaternion[] output, Pre97f8? pre = null)
    {
        NativeAuthoredTrackRoute route = _binding.Route.Route;
        int index = 0;
        bool cacheable = NativeBogieGroundTransition.PlainParts94f1(parts);
        bool havePrevious = false, previousReversed = false;
        uint previousOffset = 0;
        long previousSelection = 0;
        NativeTrackCoordinate previousCoordinate = default;
        Quaternion previousOrientation = default;
        for (int partIndex = 0; partIndex < parts.Count; partIndex++)
        {
            ConsistPartData part = parts[partIndex];
            if (!part.IsBogey) continue;
            float offset = part.Offset.Z;
            uint offsetBits = BitConverter.SingleToUInt32Bits(offset);
            bool reversed = part.YawDeg != 0;
            var coordinate = pre?.Coordinate ?? car.Geometry.Coordinate;
            long selection = route.Catalog97f5.SelectionVersion97f5;
            // Each material occurrence keeps its own output slot. Only reuse
            // an immediately preceding completed sample with identical inputs.
            if (havePrevious && previousOffset == offsetBits && previousReversed == reversed &&
                previousSelection == selection && SameCoordinate97f8(previousCoordinate, coordinate) &&
                SameQuaternion97f8(previousOrientation, pre?.BodyOrientation ?? car.Body.Orientation))
            {
                output[index] = output[index - 1];
                index++;
                continue;
            }

            NativeTrackCoordinate front = NativeTrackTraversal.Advance(route,
                coordinate, offset + CapturedBogieSpan).Coordinate;
            var rearOrigin = pre?.Coordinate ?? car.Geometry.Coordinate;
            NativeTrackCoordinate rear = NativeTrackTraversal.Advance(route,
                rearOrigin, offset - CapturedBogieSpan).Coordinate;
            NativeSectorPoint frontPoint = route.SamplePoint(front).Coordinates;
            NativeSectorPoint rearPoint = route.SamplePoint(rear).Coordinates;
            Vector3 span = NativePortDirection.Difference(frontPoint, rearPoint);
            Quaternion independent = NativeBogieOrientation.FromContacts(Vector3.Zero, span);
            var orientation = pre?.BodyOrientation ?? car.Body.Orientation;
            output[index++] = NativeBogieOrientation.Relative(orientation, independent, reversed);
            havePrevious = cacheable && selection == route.Catalog97f5.SelectionVersion97f5 &&
                SameCoordinate97f8(coordinate, rearOrigin);
            previousOffset = offsetBits;
            previousReversed = reversed;
            previousSelection = selection;
            previousCoordinate = coordinate;
            previousOrientation = orientation;
        }
    }

    /// <summary>The captured BogeySpec half-span from the source geometry owner.</summary>
    private const float CapturedBogieSpan = NativeSourceVehicleGeometry.CapturedBogieSpan;

    /// <summary>Map the current authored track coordinate into the drawn rail domain via
    /// the retained handle/path correspondence. Research hosts without scene assets retain
    /// the track-centre projection fallback. Never project an already chord-fitted body
    /// centre and then fit that body a second time. A parked car reuses its pose.
    ///
    /// The pose DIRECTION is the application's own stable per-car value (the bind pose, or the
    /// value an application coupling operation set) and is never re-derived from one frame's
    /// native motion delta. Deriving it from the delta was wrong twice: a car authored with a
    /// flipped coordinate axis reports a negative signed speed while the consist moves
    /// forward, and coupler slack/solver corrections can move a car backwards for a frame.
    /// Either case flipped that car's Dir, and the application mover (which moves every car by
    /// the same signed `allowed`) then drove the car the other way - the reported "coaches
    /// slide away" whenever the native world stopped being the pose owner.</summary>
    private void UpdatePose(Car car)
    {
        int preferred = car.PoseValid ? car.Pose.Edge : car.Vehicle.Pose.Edge;
        if (!car.PoseValid || car.Changed)
        {
            // The application Body() receiver samples its own bogie contacts from
            // this track coordinate. Project the native TRACK centre, not the body
            // chord centre: projecting the already fitted body and fitting again
            // applies the curve/asymmetric-contact displacement twice.
            TrackPose pose;
            float error;
            if(PrePose97f8(car,out pose,out error)){} // build97-fix8: computed in the parallel pre-pass
            else if(_railPoses is not null && _railPoses.TryResolve(car.Coordinate,out pose))
            {
                // This is only a projection-error diagnostic: the exact
                // authored handle/path already supplies the fitted pose.
                // Do not populate the car's lazy native centre cache merely
                // because a fresh renderer/readback publishes a restored car.
                var railCentre=RenderPosition(_binding.Route.Route.SamplePoint(car.Coordinate).Coordinates);
                error=(_world.Network.PositionAt(pose)-railCentre).Length;
            }
            else
            {
                Vector3 railCentre=RenderPosition(_binding.Geometry.Point(car.Geometry,
                    NativeVehiclePoint.Centre).Coordinates);
                (error,pose)=Project(railCentre,preferred);
            }
            pose.Dir = car.Vehicle.Pose.Dir;
            car.Pose = pose;
            car.ProjectionError = error;
            car.PoseValid = true;
            car.Vehicle.Pose = pose;
        }
        car.PreviousNativePosition = car.NativePosition;
    }

    /// <summary>The nearest rail edge projection of a native render position. The search is
    /// anchored to the vehicle's current application track identity (the projected pose,
    /// which starts at the bind pose): the preferred edge and its incident edges are searched
    /// first and kept while the native point is within <see cref="TrackIdentityGuard"/>. This
    /// matters beyond the ~1.4 m Outback domain delta: on the routes whose native domain
    /// differs further, a whole-network nearest search can snap the visual onto a parallel
    /// track. Only a point farther than the guard falls back to the whole rail network.</summary>
    private (float Error, TrackPose Pose) Project(Vector3 point, int preferredEdge)
    {
        TrackNetwork network = _world.Network;
        if (preferredEdge >= 0 && preferredEdge < network.EdgeCount)
        {
            float best = float.MaxValue;
            TrackPose bestPose = default;
            void Consider(int edge)
            {
                if (edge < 0 || edge >= network.EdgeCount) return;
                if (network.Edge(edge).Class != 0) return;
                (float distance, float s) = network.ProjectOnEdge(edge, point);
                if (distance >= best) return;
                best = distance;
                bestPose = new TrackPose { Edge = edge, S = s, Dir = 1 };
            }
            Consider(preferredEdge);
            foreach (int vertex in new[] { network.Edge(preferredEdge).A,
                network.Edge(preferredEdge).B })
                foreach (int edge in network.IncidentEdges(vertex))
                    Consider(edge);
            if (best <= TrackIdentityGuard) return (best, bestPose);
        }
        (float distance, TrackPose pose) = network.Project(point, railOnly: true);
        GlobalProjections++;
        return (distance, pose);
    }

    /// <summary>How far the native point may leave the vehicle's known track neighbourhood
    /// before the projection falls back to a whole-network nearest search (metres). Kept
    /// above the recorded authored/track.bin domain deltas so the visual follows the track
    /// the car belongs to instead of a closer parallel one.</summary>
    public const float TrackIdentityGuard = 15f;

    /// <summary>The application front-coupler pose from the readback vehicle pose, using the
    /// application mover's own convention (the native per-car pose is already projected).</summary>
    private TrackPose FrontPoseOf(Train train)
        =>EndpointPoseOf(train,true);

    private TrackPose EndpointPoseOf(Train train,bool head)
    {
        var car=train.Vehicles[head?0:^1];var source=car.SourceGeometry!;
        // TrackPose remains an application UI/support identity for a free
        // actor. Its current world transform is published separately above.
        // A cleared native rail coordinate must not reacquire lazy rail points.
        if(_world.TryGetNativeOffTrack(car,out _))return car.Pose;
        bool front=head==(_world.PhysicalMembership!.ControlOrientation(car)==0);
        float offset=front?source.Offsets.FrontCoupler:-source.Offsets.RearCoupler;
        var coordinate=NativeTrackTraversal.Advance(_binding.Route.Route,source.Coordinate,offset).Coordinate;
        if(_railPoses is not null&&_railPoses.TryResolveDirected(coordinate,front,out var mapped))return mapped;
        // Only a route lacking the authored/drawn correspondence uses the
        // existing projection adapter. Its heading is the physical endpoint's
        // outward axis, never the saved conceptual Direction multiplier.
        var point=_binding.Geometry.Point(source,front?NativeVehiclePoint.FrontCoupler:NativeVehiclePoint.RearCoupler);
        var (_,pose)=Project(RenderPosition(point.Coordinates),car.Pose.Edge);
        var a=RenderPosition(_binding.Geometry.Point(source,NativeVehiclePoint.FrontCoupler).Coordinates);
        var b=RenderPosition(_binding.Geometry.Point(source,NativeVehiclePoint.RearCoupler).Coordinates);
        var outward=front?a-b:b-a;
        pose.Dir=(sbyte)(Vector3.Dot(_world.Network.DirectionAt(pose),outward)>=0?1:-1);
        return pose;
    }

    /// <summary>The native point unwrapped into render axes (east, up, -north).</summary>
    public static Vector3 RenderPosition(NativeSectorPoint point)
    {
        float east = point.Position.X + (short)point.Sector * SectorSize;
        float north = point.Position.Y + (short)(point.Sector >> 16) * SectorSize;
        return new Vector3(east, point.Position.Z, -north);
    }
}
