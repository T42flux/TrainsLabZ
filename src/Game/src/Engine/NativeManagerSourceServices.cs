namespace TrainzLab.Engine;

/// <summary>Durable source-domain query/contact services. All consumers use the
/// same route, registry iterator and per-car point/cache owners as movement.</summary>
public sealed class NativeManagerSourceServices<T> where T : notnull
{
    public sealed class Vehicle
    {
        public required T Member { get; init; }
        public required uint Identity { get; init; }
        public required NativeSourceVehicleGeometry.Vehicle Geometry { get; init; }
        public required NativeTraversalFailure.State Failure { get; init; }
        public required NativeMovementLimits Limits { get; init; }
        public required Func<byte> Reversed { get; init; }
        public required Func<double> Mass { get; init; }
        public required Func<NativeDccMomentum?> Physics { get; init; }
        public required Func<float> Grade { get; init; }
        public required Func<bool> HasRegistry { get; init; }
    }

    public sealed class ObjectServices
    {
        public required Func<string,uint> Identity { get; init; }
        public required Func<string,ulong> Flags { get; init; }
        public required Func<string,float> Speed { get; init; }
        internal Func<string,float?>? BufferSpeed98 { get; set; }
        public required Func<NativeTrackObjectIterator.State,string,bool> Facing { get; init; }
        public required Func<string,uint> SignalPolicy { get; init; }
        public required Action<string,NativeManagerSignals.Notification> SignalNotification { get; init; }
        public required Func<string,NativeManagerSpeedDemand.Obstacle> Obstacle { get; init; }
        // These raw scanner gates come from 0x56d468's owning setup, not a
        // fabricated interpretation of a UI direction or object appearance.
        public required Func<NativeManagerContactProduction.Coordinate,NativeManagerContactProduction.Node?> ContactNode { get; init; }
        public required Action<NativeManagerContactProduction.Node> EnsureLength { get; init; }
        public required Action<NativeManagerTrackContacts.Track,string> ContactMessage { get; init; }
        /// <summary>Source567fcc passes the scanning manager as destination;
        /// only legacy contexts use the historical two-argument logging sink.</summary>
        public Action<uint,NativeManagerTrackContacts.Track,string>? ContactMessageForManager {get;set;}
        public Func<uint,NativeManagerTrackContacts>? ContactOwner {get;set;}
        public required Action<string,NativeManagerTrackContacts.Track> BeforeContactErase { get; init; }
        /// <summary>Native identity -> world position for the identity-target distance branch
        /// (native target objects at +0x68). Optional: the null branch names its producer.</summary>
        public Func<uint,NativeSpatialPosition>? ObjectPositionByIdentity { get; init; }
        /// <summary>The manager-aware obstacle producer (native 0x57f010): the caller is the
        /// manager whose demand scan is running, so the decoded 0x40000 same-manager test is
        /// evaluated against that manager. Production sets this; the legacy state-free
        /// <see cref="Obstacle"/> remains for fixtures that scan one object in isolation.</summary>
        public Func<uint,NativeTrackObjectIterator.State,string,NativeManagerSpeedDemand.Obstacle>? ObstacleForManager { get; init; }
        /// <summary>The applied signal policy, or null when the GSL host has not decided that
        /// object. The scanner uses this to skip an undecided signal instead of inventing a
        /// stop/clear policy; the legacy <see cref="SignalPolicy"/> keeps its naming refusal.</summary>
        public Func<string,uint?>? TrySignalPolicy { get; init; }
        /// <summary>The manager endpoint destination for the decoded signal notification pair
        /// (the manager's own identity), per scanning manager. Production sets this.</summary>
        public Func<uint,Action<string,NativeManagerSignals.Notification>>? SignalNotificationForManager { get; init; }
        /// <summary>Original56d468 ->4b9aa8 trackside trigger observation.
        /// Bound once by the normal world's actual event-window owner.</summary>
        public Action<uint,string,float,byte>? TriggerObservation {get;set;}
        /// <summary>Original56d468 flags20000→4e36a0 admission passes the
        /// scanning manager's actual actor, not a nearby car or target callback.</summary>
        public Action<uint,string>? JunctionObservation {get;set;}
        public Func<uint,float>? JunctionStoppingDistance {get;set;}
        /// <summary>Optional observer for an undecided-signal skip (manager identity, route
        /// object id, distance). Diagnostic only: it cannot change the decision.</summary>
        public Action<uint,string,float>? UndecidedSignalObserved {get;set;}
    }

    public sealed class Cursor
    {
        private readonly NativeTrackObjectIterator iterator;
        public NativeTrackObjectIterator.State State { get; }
        private readonly float origin;
        internal Cursor(NativeTrackObjectIterator iterator,NativeTrackObjectIterator.State state,float origin)
        { this.iterator=iterator;State=state;this.origin=origin; }
        public string? Next() => iterator.Next(State);
        public float Distance => State.Distance-origin;
    }

    private readonly NativeSourceVehicleGeometry geometry;
    private readonly Func<NativeTrackObjectIterator> iterator;
    private readonly Func<IReadOnlyList<T>> members;
    private readonly Func<T,Vehicle> vehicle;
    private readonly ObjectServices objects;
    public NativeTrainLengthCache Length { get; }
    /// <summary>The authored source route the query iterator walks.</summary>
    public INativeTrackRoute Route => geometry.Route;
    public NativeManagerTrackContacts Contacts { get; }
    public Vehicle Owner(T member)=>vehicle(member);
    public NativeSpatialPosition Position(T member)
    {
        var point=geometry.Point(vehicle(member).Geometry,NativeVehiclePoint.Centre).Coordinates;
        return new((short)point.Sector,(short)(point.Sector>>16),point.Position.X,point.Position.Y,point.Position.Z);
    }

    public NativeManagerSourceServices(uint identity,NativeSourceVehicleGeometry geometry,
        Func<NativeTrackObjectIterator> iterator,Func<IReadOnlyList<T>> members,
        Func<T,Vehicle> vehicle,ObjectServices objects,NativeTrainLengthCache? length=null)
    {
        this.geometry=geometry;this.iterator=iterator;this.members=members;
        this.vehicle=vehicle;this.objects=objects;Contacts=objects.ContactOwner?.Invoke(identity)??new(){Identity=identity};
        Length=length??new();
    }

    public Cursor Open(NativeMovementQuerySetup.Request request,bool hasRegistry=true)
        => new(iterator(),new(){Coordinate=request.Coordinate,Direction=request.Direction,
            Maximum=request.MaximumDistance,HasRegistry=hasRegistry},request.DistanceOrigin);

    private readonly List<Vehicle> _lengthOwners=[];
    private readonly Dictionary<string,Vehicle> _lengthById=new(StringComparer.Ordinal);
    private readonly List<NativeTrainLengthMember> _lengthMembers=[];

    public float TrainLength()
    {
        // Get() returns the retained value without walking anything when it is valid, so a
        // cache hit must not rebuild the three member collections first (P6). The buffers are
        // reused so the rebuild itself no longer allocates per scan pass either; the ordered
        // member walk, the duplicate-id refusal and the pair-distance arithmetic are unchanged.
        if(Length.IsValid)return Length.Value;
        _lengthOwners.Clear();_lengthById.Clear();_lengthMembers.Clear();
        foreach(var member in members())
        {
            var owner=vehicle(member);
            _lengthOwners.Add(owner);
            _lengthById.Add(owner.Geometry.Motion.Id,owner);
        }
        foreach(var owner in _lengthOwners)
            _lengthMembers.Add(new NativeTrainLengthMember(owner.Geometry.Motion.Id,
                owner.Geometry.Offsets.FrontCoupler,owner.Geometry.Offsets.RearCoupler));
        return Length.Get(_lengthMembers,
            (id,previous)=>NativeTrainLengthCache.PairDistance(_lengthById[id].Geometry.Motion,
                previous is null?null:_lengthById[previous].Geometry.Motion));
    }

    public void ScanLimits(NativeManagerState state,bool tip)
    {
        var ordered=members();if(ordered.Count==0)return;
        var first=vehicle(ordered[0]);var selected=vehicle(tip?ordered[0]:ordered[^1]);
        var offsets=first.Geometry.Offsets;
        var request=NativeMovementQuerySetup.Prepare(geometry.Route,first.Geometry.Coordinate,
            first.Reversed()!=0,offsets.FrontCoupler,offsets.RearCoupler,tip,TrainLength());
        var cursor=Open(request,first.HasRegistry());
        float junctionRange=0;
        if((tip?1f:-1f)*state.SignedSpeed>0)
            junctionRange=objects.JunctionStoppingDistance?.Invoke(Contacts.Identity)??0;
        while(cursor.Next() is { } id)
        {
            TotalScannedObjects++;
            float distance=cursor.Distance;
            if((objects.Flags(id)&0x4000)!=0)
            {
                TotalTriggerObservations++;
                objects.TriggerObservation?.Invoke(Contacts.Identity,id,distance,state.Stop);
            }
            if((objects.Flags(id)&0x20000)!=0&&distance<=junctionRange)
                objects.JunctionObservation?.Invoke(Contacts.Identity,id);
            // The decoded consumer computes the candidate's facing for every walked object.
            // Evaluate it eagerly so the facing owner is exercised (and counted) even when an
            // undecided signal is skipped below.
            TotalFacingEvaluations++;
            bool faces=objects.Facing(cursor.State,id);
            // ANG1 0x56d468 publishes the buffer's own threshold in the directional
            // cache. The 0x53aa78 movement filter compares signed speed against that float.
            NativeMovementLimitProducer.Consider(selected.Limits,distance,objects.Flags(id),
                objects.BufferSpeed98?.Invoke(id) ?? objects.Speed(id),tip,selected.Reversed()!=0);
            // A signal object whose host has not decided an aspect has no policy store in this
            // port. The decoded consumer reads a policy unconditionally, so skipping it is a
            // named boundary (counted) rather than a fabricated stop/clear.
            if ((objects.Flags(id)&NativeAuthoredClassification.SignalBit)!=0 &&
                objects.TrySignalPolicy is { } tryPolicy && tryPolicy(id) is null)
            {
                // D2 counted ack. The decoded consumer reads a policy unconditionally and the
                // port has no policy store for an object the host has not decided, so this skip
                // is a named boundary, not a stop/clear. It is now counted, named and observable,
                // and RequireDecidedSignalPolicy turns it into a refusal for a gate run.
                UndecidedSignalScans++;
                TotalUndecidedSignalScans++;
                LastUndecidedSignal=id;
                objects.UndecidedSignalObserved?.Invoke(Contacts.Identity,id,distance);
                if (RequireDecidedSignalPolicy)
                    throw new NotSupportedException(
                        "Signal '"+id+"' has no decided aspect in this port (manager "+
                        Contacts.Identity+", distance "+distance.ToString("F2")+
                        "); refusing instead of failing open.");
                continue;
            }
            uint identity=objects.Identity(id);
            // Facing has already been evaluated. Flags and policy remain live reads
            // around synchronous notifications, including when a notification starts another scan.
            NativeManagerSignals.Consider(state, identity, distance, tip, (Owner: this, Id: id, Faces: faces),
                static scan => scan.Owner.objects.Flags(scan.Id), static scan => scan.Faces,
                static scan => scan.Owner.ReadSignalPolicy98(scan.Id),
                static (scan, kind) => scan.Owner.Notify(scan.Id, kind));
        }
    }

    /// <summary>Undecided signals the scanner skipped (no applied aspect in the port).</summary>
    public long UndecidedSignalScans { get; private set; }
    /// <summary>Process-wide total of <see cref="UndecidedSignalScans"/>. A game process is a
    /// session, so a scenario gate on a shipped route can assert this is 0 (the audit's D2
    /// acceptance) instead of the skip being invisible.</summary>
    public static long TotalUndecidedSignalScans { get; private set; }
    /// <summary>The last route object skipped because the host had not decided its aspect.</summary>
    public static string? LastUndecidedSignal { get; private set; }
    /// <summary>Objects the directed limit scan actually walked (per-tip passes included).
    /// A differential run compares this with the control build so a changed scan law is
    /// visible even when the resulting stops are identical.</summary>
    public static long TotalScannedObjects { get; private set; }
    /// <summary>Facing evaluations the scan performed (one eager evaluation per walked object).</summary>
    public static long TotalFacingEvaluations { get; private set; }
    /// <summary>Manager-endpoint signal notifications dispatched.</summary>
    public static long TotalSignalNotifications { get; private set; }
    /// <summary>Trackside trigger observations produced by the scan.</summary>
    public static long TotalTriggerObservations { get; private set; }
    /// <summary>Refuse by name instead of skipping when a signal object has no decided aspect.
    /// Off by default: the decoded consumer reads a policy unconditionally, so the absent-policy
    /// behavior is not established and inventing a stop/clear here would change physics. A test
    /// or a diagnostic run enables this to prove the gap rather than hide it.</summary>
    public bool RequireDecidedSignalPolicy { get; set; }
    /// <summary>Clear the process-wide diagnostics; a fresh session may call this at compose.</summary>
    public static void ResetUndecidedSignalDiagnostics()
    {
        TotalUndecidedSignalScans=0;LastUndecidedSignal=null;
        TotalScannedObjects=0;TotalFacingEvaluations=0;
        TotalSignalNotifications=0;TotalTriggerObservations=0;
    }
    /// <summary>Manager-endpoint notifications dispatched through the real producer.</summary>
    public long SignalNotifications { get; private set; }
    /// <summary>Speed-demand objects the scanner produced through the manager-aware owner.</summary>
    public long ObstacleQueries { get; private set; }

    private uint ReadSignalPolicy98(string id)
        => objects.TrySignalPolicy is { } tryPolicy
            ? tryPolicy(id) ?? throw new InvalidDataException(
                "Signal '" + id + "' lost its decided aspect during the scan.")
            : objects.SignalPolicy(id);

    private void Notify(string routeId,NativeManagerSignals.Notification notification)
    {
        SignalNotifications++;
        TotalSignalNotifications++;
        if (objects.SignalNotificationForManager is { } forManager)
            forManager(Contacts.Identity)(routeId,notification);
        else
            objects.SignalNotification(routeId,notification);
    }

    // Complete nearby policy, using the SAME persistent geometry point cache
    // rather than a second shadow geometry that never sees movement invalidation.
    public void NearbyLimits(NativeManagerState state)
    {
        var ordered=members();if(ordered.Count==0)return;
        var first=vehicle(ordered[0]);var physics=first.Physics();
        byte negative=physics is not null&&(float)(physics.Momentum/first.Mass())<0?(byte)1:(byte)0;
        byte direction=first.Reversed()==negative?(byte)1:(byte)0;
        var a=Endpoint(vehicle(direction!=0?ordered[0]:ordered[^1]),direction);
        var b=Endpoint(vehicle(direction!=0?ordered[^1]:ordered[0]),direction);
        float retained=state.Limit;
        for(int scan=0;scan<2;scan++)
        {
            var endpoint=scan==0?a:b;
            var cursor=Open(new(endpoint.Value,!endpoint.Value.Flipped,20f,0,true),endpoint.HasRegistry);
            while(cursor.Next() is { } id)
            {
                if(!(cursor.Distance<20f)||(objects.Flags(id)&0x2000)==0)continue;
                if(objects.Facing(cursor.State,id))continue;
                float restriction=objects.Speed(id);
                if(scan==0?retained>restriction:retained<restriction)retained=restriction;
            }
        }
        state.Limit=retained;
    }

    private NativeManagerContactProduction.Coordinate Endpoint(Vehicle v,byte direction)
    {
        var kind=v.Geometry.Motion.Front is null?NativeVehiclePoint.FrontCoupler:NativeVehiclePoint.RearCoupler;
        var coordinate=geometry.Coordinate(v.Geometry,kind);
        if(v.Reversed()==direction&&geometry.Route.TryLength(coordinate.Edge,out float length))
            coordinate=new(coordinate.Edge,coordinate.Distance>=length?0:length-coordinate.Distance,!coordinate.Flipped);
        return new(coordinate,v.HasRegistry());
    }

    // Reused contact rows. NativeManagerContactProduction.Update only READS the row fields
    // (the live values arrive through the *Owner delegates), so rows for an unchanged member
    // roster are interchangeable with freshly built ones; the roster is compared by reference
    // before a reuse and any change rebuilds the rows through the same construction.
    private readonly List<Vehicle> _contactOwners=[];
    private readonly Dictionary<NativeManagerContactProduction.Vehicle,Vehicle> _contactMap=new();
    private NativeManagerContactProduction.Vehicle[] _contactValues=[];

    public void ProduceContacts()
    {
        IReadOnlyList<T> source=members();
        bool reused=source.Count==_contactOwners.Count;
        if(reused)
            for(int i=0;i<source.Count;i++)
                if(!ReferenceEquals(_contactOwners[i],vehicle(source[i]))){reused=false;break;}
        if(!reused)
        {
            _contactOwners.Clear();_contactMap.Clear();
            _contactValues=new NativeManagerContactProduction.Vehicle[source.Count];
            for(int i=0;i<source.Count;i++)
            {
                var v=vehicle(source[i]);
                _contactOwners.Add(v);
                var value=new NativeManagerContactProduction.Vehicle{Identity=v.Identity,
                    ReversedOwner=v.Reversed,DerailedOwner=()=>v.Failure.Derailed,
                    CentreOwner=()=>new(v.Geometry.Coordinate,v.HasRegistry())};
                _contactMap.Add(value,v);_contactValues[i]=value;
            }
        }
        NativeManagerContactProduction.Update(Contacts,_contactValues,(value,point)=>
        {
            var owner=_contactMap[value];
            return new(geometry.Coordinate(owner.Geometry,point),owner.HasRegistry());
        },objects.ContactNode,objects.EnsureLength);
    }
    private void PublishContact(NativeManagerTrackContacts.Track track,string minor)
    {
        if(objects.ContactMessageForManager is {} send)send(Contacts.Identity,track,minor);
        else objects.ContactMessage(track,minor);
    }
    public void PublishContacts()=>Contacts.Update(PublishContact,objects.BeforeContactErase);
    /// <summary>Retire contacts using the same actual publication/erase owners
    /// as main. The invocation is a managed lifetime binding, not a recovered
    /// native destructor call site.</summary>
    public void RetireContacts()
    {
        if(members().Count!=0)
            throw new InvalidDataException("Track contact retirement requires an actual empty manager.");
        Contacts.Retire(PublishContact,objects.BeforeContactErase);
    }
    public NativeManagerSpeedDemand.QueryResult NextSpeed(Cursor cursor)
    {
        var id=cursor.Next();
        if(id is null)return new(null,cursor.Distance);
        ObstacleQueries++;
        return new(objects.ObstacleForManager is { } produce
            ? produce(Contacts.Identity,cursor.State,id)
            : objects.Obstacle(id),cursor.Distance);
    }
}
