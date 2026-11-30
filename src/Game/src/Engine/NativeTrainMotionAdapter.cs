using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Persistent per-car geometry binding using the real application
/// network. This owns a preview graph: it does not write rigid gameplay poses,
/// speed, saves or control ownership. Force/limit/failure owners must be proven
/// before this graph becomes authoritative.</summary>
public sealed class NativeTrainMotionAdapter
{
    public sealed class Vehicle
    {
        public required NativeMotionVehicle Motion { get; init; }
        public required NativeTrackCoordinate Coordinate { get; set; }
        public required float Length { get; init; }
        public required NativeCouplerOffsets CouplerOffsets { get; init; }
        public NativeEndpointCache Endpoints { get; } = new();
        public NativeMotionGeometryState Geometry { get; } = new();
        public bool TraversalCompleted { get; set; } = true;
    }

    private readonly TrackNetwork _network;
    private readonly NativeTrackNetworkRoute _route;
    private readonly Dictionary<NativeMotionVehicle, Vehicle> _byMotion = new();
    public IReadOnlyList<Vehicle> Vehicles { get; }

    public NativeTrainMotionAdapter(Train train, IReadOnlyDictionary<string, NativeCouplerOffsets>? endpointMetadata = null)
    {
        _network = train.Network;
        _route = new(_network);
        var vehicles = train.Vehicles.Select(v =>
        {
            TrackPose physicalPose = v.Pose;
            if (!v.Reversed) physicalPose.Dir = (sbyte)-physicalPose.Dir;
            var motion = new NativeMotionVehicle
            {
                Id = v.SourceKey, MassKg = v.Spec.MassKg, SlackMeters = v.Spec.MaxCouplerGap,
                MomentumKgMps = v.Spec.MassKg * train.Speed * train.Direction * (v.Reversed ? 1 : -1),
            };
            var offsets = endpointMetadata is not null && endpointMetadata.TryGetValue(v.SourceKey, out var supplied)
                ? supplied : v.OriginalCouplerOffsets ?? new NativeCouplerOffsets(v.Length * .5f, v.Length * .5f);
            if (!float.IsFinite(offsets.FrontMeters) || !float.IsFinite(offsets.RearMeters))
                throw new ArgumentException("Endpoint spans must be finite.", nameof(endpointMetadata));
            return new Vehicle { Motion = motion, Coordinate = _route.FromPose(physicalPose), Length = v.Length, CouplerOffsets = offsets };
        }).ToArray();
        for (int i = 0; i < vehicles.Length; i++)
        {
            var motion = vehicles[i].Motion;
            int front = train.Vehicles[i].Reversed ? i+1 : i-1;
            int rear = train.Vehicles[i].Reversed ? i-1 : i+1;
            motion.Front = front >= 0 && front < vehicles.Length ? vehicles[front].Motion : null;
            motion.Rear = rear >= 0 && rear < vehicles.Length ? vehicles[rear].Motion : null;
            motion.FrontConnected = motion.Front is not null;
            motion.RearConnected = motion.Rear is not null;
            _byMotion.Add(motion, vehicles[i]);
        }
        Vehicles = vehicles;
        foreach (var vehicle in vehicles)
        {
            var m = vehicle.Motion;
            if (m.Front is not null) m.FrontGapMeters = Measure(m, m.Front);
            if (m.Rear is not null) m.RearGapMeters = Measure(m, m.Rear);
        }
    }

    public Vector3 Position(Vehicle vehicle) => _network.PositionAt(_route.ToPose(vehicle.Coordinate));
    public TrackPose Pose(Vehicle vehicle) => _route.ToPose(vehicle.Coordinate);

    public void AddExternalDisplacement(string sourceKey, double signedPhysicalDisplacement)
    {
        var vehicle = Vehicles.Single(v => v.Motion.Id == sourceKey);
        NativeCouplerMotion.AddExternalDisplacement(vehicle.Motion, signedPhysicalDisplacement);
    }

    private Vector3 Endpoint(Vehicle vehicle, bool front)
    {
        return vehicle.Endpoints.Get(front, vehicle.Coordinate, vehicle.CouplerOffsets,
            vehicle.Geometry, _route, coordinate => _network.PositionAt(_route.ToPose(coordinate)));
    }

    private float Measure(NativeMotionVehicle owner, NativeMotionVehicle peer)
    {
        if (peer.Front != owner && peer.Rear != owner) return 0;
        var a = _byMotion[owner]; var b = _byMotion[peer];
        return NativeMotionGeometry.MeasureGap(Position(a), Endpoint(a, owner.Front == peer), Endpoint(b, peer.Front == owner));
    }

    public bool Step(float dt,Action<NativeMotionVehicle,double,float>? physicsCommit=null)
    {
        if (!float.IsFinite(dt) || dt <= 0) throw new ArgumentOutOfRangeException(nameof(dt));
        var motion = Vehicles.Select(v => v.Motion).ToArray();
        NativeCouplerMotion.Solve(motion, dt);
        foreach (var vehicle in Vehicles)
        {
            vehicle.TraversalCompleted = true;
            NativeCouplerMotion.Commit(vehicle.Motion, dt, (m, delta) =>
            {
                vehicle.TraversalCompleted = NativeMotionGeometry.Move(m, vehicle.Geometry, delta, move =>
                {
                    var result = NativeTrackTraversal.Advance(_route, vehicle.Coordinate, move);
                    vehicle.Coordinate = result.Coordinate;
                    return result.Completed;
                });
                // No traversal leftover is written into native +0x5d8.
                NativeMotionGeometry.RefreshGaps(vehicle.Motion, m => _byMotion[m].Geometry, Measure);
            },physicsCommit:physicsCommit);
        }
        return Vehicles.All(v => v.TraversalCompleted);
    }
}
