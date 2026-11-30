using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Persistent geometry in the original authored handle/arc domain.
/// This deliberately does not convert from application fitted TrackPose values.
/// Registry identities, initial generations and event-driven route invalidation
/// remain the owning route's responsibility.</summary>
public sealed class NativeSourceVehicleGeometry
{
    public sealed class Vehicle
    {
        public required NativeMotionVehicle Motion { get; init; }
        public required NativeTrackCoordinate Coordinate { get; set; }
        public required NativeVehicleTrackOffsets Offsets { get; init; }
        public NativeMotionGeometryState State { get; } = new();
        public NativeVehiclePointCache Points { get; } = new();
        public float Height { get; set; }
        public byte SpanHeightFlag { get; set; }
        public float PitchRate { get; set; }
        public float Speed { get; set; }
        /// <summary>Original member+4f0 retained velocity displacement. The
        /// source SetVelocity51f2c0 writes global native frame elapsed*speed.</summary>
        public float SourceVelocityDisplacement {get;set;}
        public float RollRate { get; set; }
        public float Lateral { get; set; }
        public NativeVehicleBodyPoseResult? Body { get; private set; }
        internal float LiveTrackAngle20261104;
        public double CachedCurveDegrees { get; set; }
        /// <summary>Original54225c's retained member+4e8 horizontal angle.</summary>
        public float DerailAngleRadians {get;set;}
        public bool TraversalCompleted { get; private set; } = true;
        internal void SetTraversal(bool completed) => TraversalCompleted=completed;
        internal void SetBody(NativeVehicleBodyPoseResult? pose) => Body=pose;
    }

    private readonly INativeTrackRoute _route;
    private readonly Func<NativeTrackCoordinate,NativeVehicleTrackPoint> _project;
    private readonly Dictionary<NativeMotionVehicle,Vehicle> _byMotion;
    private readonly List<Vehicle> _vehicles;
    private readonly Func<NativeMotionVehicle, NativeMotionGeometryState> _gapStateFor98;
    private readonly Func<NativeMotionVehicle, NativeMotionVehicle, float> _measureGap98;
    public IReadOnlyList<Vehicle> Vehicles { get; }
    public INativeTrackRoute Route => _route;
    /// <summary>Recovered registration phase, before body/cache publication.</summary>
    public Action<Vehicle>? RegisterCoordinate { get; set; }
    /// <summary>0x540a18 invalidates the owning manager's length after an
    /// admitted, completed traversal and its peer-gap updates.</summary>
    public Action<Vehicle>? InvalidateTrainLength { get; set; }
    /// <summary>Normal scene contact geometry. Research/original-domain hosts leave
    /// this absent. A drawn-rail scene binds its actual body/coupler producer.</summary>
    public Func<Vehicle,NativeVehiclePoint,NativeSectorPoint>? PhysicalContactPoint { get; set; }
    public Action<IReadOnlyList<NativeMotionVehicle>>? ConstrainPredictedContacts { get; set; }
    public double LastPredictedContactError { get; set; }

    public NativeSourceVehicleGeometry(IReadOnlyList<Vehicle> vehicles,
        INativeTrackRoute route,Func<NativeTrackCoordinate,NativeVehicleTrackPoint> project)
    {
        _route=route;_project=project;_vehicles=vehicles.ToList();Vehicles=_vehicles.AsReadOnly();
        _byMotion=vehicles.ToDictionary(v=>v.Motion);
        _gapStateFor98 = motion => _byMotion[motion].State;
        _measureGap98 = Measure;
        if(vehicles.Select(v=>v.Motion.Id).Distinct(StringComparer.Ordinal).Count()!=vehicles.Count)
            throw new ArgumentException("Source vehicle identities must be unique.",nameof(vehicles));
        foreach(var v in vehicles)
            if(v.Motion.Front is { } front&&!_byMotion.ContainsKey(front)||v.Motion.Rear is { } rear&&!_byMotion.ContainsKey(rear))
                throw new ArgumentException("Source geometry is missing a peer owner.",nameof(vehicles));
    }

    internal NativeQuickDriveAdmissionStep PrepareQuickDriveAppend(IReadOnlyList<Vehicle> vehicles)
    {
        var added=vehicles.ToArray();
        var motions=added.Select(v=>v.Motion).ToHashSet();
        if(added.Length==0||motions.Count!=added.Length||added.Distinct().Count()!=added.Length||
            added.Any(v=>_byMotion.ContainsKey(v.Motion)||_vehicles.Any(old=>old.Motion.Id==v.Motion.Id)||
                v.Motion.Front is {} front&&!motions.Contains(front)||v.Motion.Rear is {} rear&&!motions.Contains(rear))||
            added.Select(v=>v.Motion.Id).Distinct(StringComparer.Ordinal).Count()!=added.Length)
            throw new InvalidDataException("New geometry has duplicate, existing or foreign physical owners.");
        return new(()=>
        {
            foreach(var v in added){_byMotion.Add(v.Motion,v);_vehicles.Add(v);}
        },()=>
        {
            foreach(var v in added){_byMotion.Remove(v.Motion);_vehicles.Remove(v);}
        });
    }

    public NativeVehicleTrackPoint Point(Vehicle v,NativeVehiclePoint point)
    {
        RefreshMovingTrack20261104(v);
        return v.Points.Get(point,v.Coordinate,v.Offsets,v.State,_route,_project);
    }

    public Action<Vehicle,NativeVehicleBodyPoseResult>? BodyPublished {get;set;}

    public NativeTrackCoordinate Coordinate(Vehicle v,NativeVehiclePoint point)
        => v.Points.GetCoordinate(point,v.Coordinate,v.Offsets,v.State,_route);

    public bool Move(NativeMotionVehicle motion,double delta)
    {
        var v=_byMotion[motion];
        if (!NativeMotionGeometry.RequiresTraversal(v.State, delta))
        {
            v.SetTraversal(true);
            return true;
        }
        return TraverseMovement98(motion, delta, v);
    }

    private bool TraverseMovement98(NativeMotionVehicle motion, double delta, Vehicle v)
    {
        bool traversed=false;
        bool completed=NativeMotionGeometry.Move(motion,v.State,delta,step=>{
            traversed=true;
            var result=NativeTrackTraversal.Advance(_route,v.Coordinate,step);
            PublishCoordinate(v,result.Coordinate);return result.Completed;
        });
        if(traversed&&completed&&motion.HasControls&&motion.HasManager)InvalidateTrainLength?.Invoke(v);
        v.SetTraversal(completed);return completed;
    }

    /// <summary>0x4b9788 retains the current coordinate for a same-handle,
    /// same-facing change below its binary32 0.001 threshold. A published
    /// coordinate invokes registration and body publication. This graph owns
    /// body/point caches; registry/resource/actor services remain external.</summary>
    /// <summary>Original541af8 ->4b9788 typed relocation boundary. No reflection,
    /// momentum edit or synthetic movement. Region/body/cache subscribers retain
    /// their existing owners; native541af8 clears5b0 around publication.</summary>
    internal void RepositionOriginal132(Vehicle v,NativeTrackCoordinate coordinate)
    {
        if(!_byMotion.TryGetValue(v.Motion,out var actual)||!ReferenceEquals(v,actual))
            throw new InvalidDataException("Reposition has foreign source geometry.");
        v.State.RefreshFlags=0;PublishCoordinate(v,coordinate);v.State.RefreshFlags=0;
    }

    private void PublishCoordinate(Vehicle v,NativeTrackCoordinate coordinate)
    {
        if(v.Coordinate.Edge==coordinate.Edge&&v.Coordinate.Flipped==coordinate.Flipped&&
            MathF.Abs(v.Coordinate.Distance-coordinate.Distance)<BitConverter.UInt32BitsToSingle(0x3a83126f))return;
        v.Coordinate=coordinate;
        RegisterCoordinate?.Invoke(v);
        v.State.RefreshFlags|=0x800;
        var body=NativeVehicleBodyPose.Sample(v.Coordinate,v.Offsets,v.State,v.Points,_route,_project,
            v.Height,v.SpanHeightFlag,v.PitchRate,v.Speed,v.RollRate,v.Lateral,
            angles=>NativeBodyEuler.FromAngles(angles,NativeBodyTrig.Sin,NativeBodyTrig.Cos));
        v.SetBody(body);
        BodyPublished?.Invoke(v,body);
        // Original540e30 may synchronously admit53a714 in its publication
        // tail. Do not reacquire a rail point after that transaction detached.
        if(v.Coordinate.Edge>=0)Point(v,NativeVehiclePoint.Centre);
    }

    /// <summary>Authored per-bogie local headings for FirstPost's body core.
    ///
    /// Native item+0x38 (writer 0x54d8c4 -> 0xfb318) is the parent-local independent bogie
    /// look: sample the authored route at the bogie offset +/- the 1.8 m captured BogeySpec
    /// span, form the independent look 0x54ce48, convert it into the parent body frame
    /// (0x54e450) and flip local X for a reversed mesh. The callback's heading query 0x520ff8
    /// then projects it onto the captured (0,1,0) axis. Order: first authored bogie then last.
    /// </summary>
    public (float First,float Last,int Count) BogieHeadings(Vehicle vehicle,
        IReadOnlyList<(float OffsetZ,bool Reversed)> bogies)
    {
        ArgumentNullException.ThrowIfNull(vehicle);
        ArgumentNullException.ThrowIfNull(bogies);
        if(bogies.Count<2)return (0f,0f,bogies.Count);
        var parent=EnsureBody(vehicle).Orientation;
        float Heading((float OffsetZ,bool Reversed) bogie)
        {
            var front=NativeTrackTraversal.Advance(_route,vehicle.Coordinate,
                bogie.OffsetZ+CapturedBogieSpan).Coordinate;
            var rear=NativeTrackTraversal.Advance(_route,vehicle.Coordinate,
                bogie.OffsetZ-CapturedBogieSpan).Coordinate;
            var span=NativePortDirection.Difference(_project(front).Coordinates,
                _project(rear).Coordinates);
            var independent=NativeBogieOrientation.FromContacts(Vector3.Zero,span);
            var local=NativeBogieOrientation.Relative(parent,independent,bogie.Reversed);
            return NativeVehicleBodyDynamics.BogieHeading(local,bogie.Reversed);
        }
        return (Heading(bogies[0]),Heading(bogies[^1]),bogies.Count);
    }

    /// <summary>The captured BogeySpec half-span: 1.8 m on every captured and shipped car.</summary>
    public const float CapturedBogieSpan = 1.8f;

    /// <summary>Sample and retain the body pose for a vehicle whose coordinate has not
    /// moved yet. The original publishes the body from the coordinate registration path
    /// (0x4b9788), so a parked car still owns its attitude; the port's Move path only
    /// samples on a coordinate change, which would leave parked cars without one.</summary>
    private void RefreshMovingTrack20261104(Vehicle v)
    {
        float angle=(_route as NativeAuthoredTrackRoute)?.Turntables?.AngleFor(v.Coordinate.Edge)??0f;
        if(angle==v.LiveTrackAngle20261104)return;
        v.LiveTrackAngle20261104=angle;
        v.State.RefreshFlags&=~0x81fu;
        v.SetBody(null);
    }

    public NativeVehicleBodyPoseResult EnsureBody(Vehicle v)
    {
        RefreshMovingTrack20261104(v);
        if(v.Body is { } existing)return existing;
        var body=NativeVehicleBodyPose.Sample(v.Coordinate,v.Offsets,v.State,v.Points,_route,_project,
            v.Height,v.SpanHeightFlag,v.PitchRate,v.Speed,v.RollRate,v.Lateral,
            angles=>NativeBodyEuler.FromAngles(angles,NativeBodyTrig.Sin,NativeBodyTrig.Cos));
        v.SetBody(body);
        BodyPublished?.Invoke(v,body);
        return body;
    }

    public void RefreshGaps(NativeMotionVehicle motion)
        => NativeMotionGeometry.RefreshGaps(motion, _gapStateFor98, _measureGap98);

    /// <summary>0x542ee8's owning cache policy. Its source-frame curve producer
    /// remains explicit; this method does not claim that callback arithmetic is
    /// ported. Pose movement invalidates the same shared flag word.</summary>
    public double CurveDegrees(NativeMotionVehicle motion,Func<NativeTrackCoordinate,double> producer)
    {
        var v=_byMotion[motion];if((v.State.RefreshFlags&0x1000)!=0)return v.CachedCurveDegrees;
        v.CachedCurveDegrees=producer(v.Coordinate);v.State.RefreshFlags|=0x1000;return v.CachedCurveDegrees;
    }

    public double CurveDegrees(NativeMotionVehicle motion,uint ownerSector)
        => SourceCurveDegrees(motion,()=>ownerSector);

    public double SourceCurveDegrees(NativeMotionVehicle motion,Func<uint> ownerSector)
    {
        var vehicle = _byMotion[motion];
        if ((vehicle.State.RefreshFlags & 0x1000) != 0) return vehicle.CachedCurveDegrees;
        if (_route is not NativeAuthoredTrackRoute source)
            throw new InvalidOperationException("Source curvature requires an authored source route.");
        vehicle.CachedCurveDegrees = source.CurveDegrees(vehicle.Coordinate, ownerSector());
        vehicle.State.RefreshFlags |= 0x1000;
        return vehicle.CachedCurveDegrees;
    }

    public float MeasureContactGap(NativeMotionVehicle owner,NativeMotionVehicle peer) => Measure(owner,peer);

    private float Measure(NativeMotionVehicle owner,NativeMotionVehicle peer)
    {
        if(peer.Front!=owner&&peer.Rear!=owner)return 0;
        var a=_byMotion[owner];var b=_byMotion[peer];
        // 0x53c7e0 still reads the cached rail endpoints after 0x53a714
        // clears a car's registration. The free-body pose has its own owner.
        if(a.Coordinate.Edge>=0&&b.Coordinate.Edge>=0&&PhysicalContactPoint is {} contact)
        {
            var ownPoint=contact(a,owner.Front==peer?NativeVehiclePoint.FrontCoupler:NativeVehiclePoint.RearCoupler);
            var peerPoint=contact(b,peer.Front==owner?NativeVehiclePoint.FrontCoupler:NativeVehiclePoint.RearCoupler);
            var centrePoint=contact(a,NativeVehiclePoint.Centre);
            static Vector3 World(NativeSectorPoint p)
                =>new(p.Position.X+(short)p.Sector*720f,0,-p.Position.Y-(short)(p.Sector>>16)*720f);
            return NativeMotionGeometry.MeasureGap(World(centrePoint),World(ownPoint),World(peerPoint));
        }
        // Preserve native getter order: owner endpoint, peer endpoint, centre.
        var own=Point(a,owner.Front==peer?NativeVehiclePoint.FrontCoupler:NativeVehiclePoint.RearCoupler);
        var other=Point(b,peer.Front==owner?NativeVehiclePoint.FrontCoupler:NativeVehiclePoint.RearCoupler);
        var centre=Point(a,NativeVehiclePoint.Centre);
        static NativeSectorPoint Flat(NativeVehicleTrackPoint p)
            => new(p.Coordinates.Sector,new Vector3(p.Coordinates.Position.X,p.Coordinates.Position.Y,0));
        static float Radius(NativeSectorPoint point,NativeSectorPoint origin)
        {
            var d=NativePortDirection.Difference(point,origin);
            float square=d.Y*d.Y;square+=d.X*d.X;square+=d.Z*d.Z;
            return square==0?0:square*(1f/MathF.Sqrt(square));
        }
        var flat=Flat(centre);
        return Radius(Flat(other),flat)-Radius(Flat(own),flat);
    }
}
