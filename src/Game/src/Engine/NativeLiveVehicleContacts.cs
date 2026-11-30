using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Additive host contact continuation. Car IDs are durable source keys;
/// this is port arming state plus exact physical peers, not native addresses.</summary>
public sealed class SnapshotNativePhysicalContacts
{
    public string Schema { get; set; }="physical-contact-state/1";
    public List<string> WorldOrder { get; set; }=[];
    public List<SnapshotNativePhysicalLink> Links { get; set; }=[];
    public List<string[]> Disarmed { get; set; }=[];
    public List<string[]> Discovered { get; set; }=[];
    public NativeTrackObjectRegistryCheckpoint? Registry { get; set; }
}
public sealed class SnapshotNativePhysicalLink
{
    public string A { get; set; }="";
    public string B { get; set; }="";
    public bool AFront { get; set; }
    public bool BFront { get; set; }
}

/// <summary>World-level vehicle-end discovery, missing from the earlier port:
/// 0x540074 searches along the selected track, then compares physical endpoints;
/// 0x54737c retires a changed peer and publishes the new reciprocal contact.
/// Existing native prediction/constraint/commit and slack-sound owners consume
/// those links. This is NOT a second collision impulse or sound implementation.
///
/// The host uses its drawn-body contact geometry (as its existing solver does)
/// and adds a swept, one-frame look-ahead to the native one-metre end candidate
/// band. The broadphase is a bounded authored-topology walk, not world proximity.
/// Exact global native iterator scheduling remains a separate parity
/// question; the recovered 0x540074 overlap receiver admits both real cars. New closed contacts use the recovered 0x54737c -> 0x545054
/// automatic receiver, including permission/capability admission and the
/// post-connect relative-speed damage rule. There is no .5 m/s admission.</summary>
public sealed class NativeLiveVehicleContacts
{
    private static readonly bool[] ContactEnds88=[true,false];
    private readonly TrainSim world;
    private readonly NativeSourceVehicleGeometry geometry;
    private readonly List<TrainVehicle> cars;
    private readonly IReadOnlyList<TrainVehicle> movementOrder;
    internal long MovementOrderVersion98 { get; private set; }
    private readonly Dictionary<NativeMotionVehicle,TrainVehicle> byMotion;
    private readonly HashSet<(TrainVehicle,TrainVehicle)> discovered=[];
    private readonly HashSet<(TrainVehicle,TrainVehicle)> unarmed=[];
    // +0xb0c is a binary32 cached speed. Preserve its pre-movement value while
    // the host defers roster mutations until all manager post callbacks finish.
    private readonly Dictionary<TrainVehicle,float> incomingSpeed=[];
    private NativeTrackObjectRegistry? registry;
    private NativeTrackObjectIterator? iterator;
    private readonly NativeRegionListenerOwner registryListener=new();
    private readonly Action<string> registryNotify83;
    private readonly Action<int,bool> registryContext83;
    private readonly Dictionary<string,TrainVehicle> byId;
    public long PublishedContacts { get; private set; }
    public long RetiredContacts { get; private set; }
    public long CoupledManagers { get; private set; }
    public string LastCouplingDetail { get; private set; }="";
    /// <summary>Durable native world solver order, independent of a manager's
    /// changed roster order after coupling/splitting.</summary>
    public IReadOnlyList<TrainVehicle> MovementOrder => movementOrder;
    internal TrainVehicle? VehicleWithSourceKey(string key)=>byId.GetValueOrDefault(key);
    private readonly record struct End(TrainVehicle Car,bool Front,NativeTrackCoordinate Coordinate,
        Vector3 Centre,Vector3 Point,Vector3 Outward);

    public NativeLiveVehicleContacts(TrainSim world)
    {
        this.world=world;geometry=world.AuthoredGeometry!.Geometry;
        // The same live subscriber receiver runs on every publication; only
        // its delegate wrapper is shared, never its handles or registry data.
        registryNotify83=_=>registryListener.NotifyWithoutReceipt(1);
        registryContext83=(_,_)=>registryListener.NotifyWithoutReceipt(1);
        cars=geometry.Vehicles.Select(g=>world.Trains.SelectMany(t=>t.Vehicles)
            .Single(c=>ReferenceEquals(c.SourceGeometry,g))).ToList();
        movementOrder = cars.AsReadOnly();
        byMotion=cars.ToDictionary(c=>c.SourceGeometry!.Motion);
        byId=cars.ToDictionary(c=>c.SourceKey,StringComparer.Ordinal);
    }
    internal NativeQuickDriveAdmissionStep PrepareQuickDriveAppend(NativeQuickDrivePlacementPlan plan)
    {
        var rows=plan.Bindings.ToArray();
        if(rows.Any(r=>cars.Contains(r.Vehicle)||byMotion.ContainsKey(r.Geometry.Motion)||byId.ContainsKey(r.Vehicle.SourceKey)))
            throw new InvalidDataException("New contact member duplicates an existing native world identity.");
        var append=registry is not null?NativeSourceRegistryFactory.PrepareQuickDriveAppend(registry,
            rows.ToDictionary(r=>r.Vehicle.SourceKey,r=>r.Geometry.Coordinate,StringComparer.Ordinal)):null;
        var oldIterator=iterator;
        NativeQuickDriveAdmissionStep? subscribers=null;
        return new(()=>
        {
            MovementOrderVersion98++;
            foreach(var row in rows)
            {
                cars.Add(row.Vehicle);byMotion.Add(row.Geometry.Motion,row.Vehicle);byId.Add(row.Vehicle.SourceKey,row.Vehicle);
            }
            if(registry is not null)
            {
                subscribers=registryListener.PrepareQuickDriveSubscribers(rows.Select(r=>r.Vehicle.NativeIdentity).ToArray());
                subscribers.Commit();append!.Commit();iterator=world.CreateContactIterator(registry,cars);
            }
        },()=>
        {
            append?.Rollback();subscribers?.Rollback();iterator=oldIterator;
            MovementOrderVersion98++;
            foreach(var row in rows)
            {
                cars.Remove(row.Vehicle);byMotion.Remove(row.Geometry.Motion);byId.Remove(row.Vehicle.SourceKey);
                incomingSpeed.Remove(row.Vehicle);
            }
        });
    }
    private (TrainVehicle,TrainVehicle) Pair(TrainVehicle a,TrainVehicle b)
        =>string.CompareOrdinal(a.SourceKey,b.SourceKey)<0?(a,b):(b,a);

    private bool Live(TrainVehicle car)=>car.SourceGeometry is {Coordinate.Edge:>=0,Motion.MotionBlockerWord:<1}&&
        !world.TryGetNativeOffTrack(car,out _);

    internal void RetireQuickDriveVehicles(IReadOnlyList<TrainVehicle> retiring)
    {
        RefreshRegistry();var removed=retiring.ToHashSet();
        // A retained non-tensile contact at a deleted manager's outer end
        // must release its live neighbour. Internal deleted-manager adjacency
        // remains a tombstone for exact membership/save ownership.
        foreach(var car in retiring)
        foreach(bool front in ContactEnds88)
        {
            var motion=car.SourceGeometry!.Motion;var peer=Peer(motion,front);
            if(peer is null||!byMotion.TryGetValue(peer,out var other)||removed.Contains(other))continue;
            bool otherFront=peer.Front==motion;
            if(Connected(motion,front)||Connected(peer,otherFront))
                throw new InvalidDataException("DeleteTrain did not include its connected current manager.");
            world.PhysicalMembership!.RetireCollisionContact(car,other);
            world.RecordPhysicalContactPeers(car,other);
        }
        unarmed.RemoveWhere(p=>removed.Contains(p.Item1)||removed.Contains(p.Item2));
        discovered.RemoveWhere(p=>removed.Contains(p.Item1)||removed.Contains(p.Item2));
        foreach(var car in retiring)NativeSourceRegistryFactory.RetireVehicle(registry!,car.SourceKey);
    }

    public void SuppressUntilSeparated(TrainVehicle a,TrainVehicle b)=>unarmed.Add(Pair(a,b));

    // Membership/solver operations may retire a provisional peer before the
    // next discovery pass. The derived discovery set must follow the current
    // reciprocal pointers; disarming is separate and still lasts until separation.
    private void PruneRetiredDiscoveries91()
    {
        discovered.RemoveWhere(pair=>
        {
            var a=pair.Item1.SourceGeometry!.Motion;var b=pair.Item2.SourceGeometry!.Motion;
            return !(a.Front==b||a.Rear==b)||!(b.Front==a||b.Rear==a);
        });
    }

    public SnapshotNativePhysicalContacts Capture()
    {
        RefreshRegistry();
        PruneRetiredDiscoveries91();
        var result=new SnapshotNativePhysicalContacts();
        result.WorldOrder=cars.Select(c=>c.SourceKey).ToList();
        result.Registry=NativeTrackObjectRegistryCheckpoint.Capture(registry!);
        result.Registry.Version=world.SourceMapTargetRegistryVersion83;
        foreach(var a in cars.OrderBy(c=>c.SourceKey,StringComparer.Ordinal))
        foreach(bool front in ContactEnds88)
        {
            var am=a.SourceGeometry!.Motion;var bm=Peer(am,front);
            if(bm is null||!byMotion.TryGetValue(bm,out var b)||string.CompareOrdinal(a.SourceKey,b.SourceKey)>=0)continue;
            bool bf=bm.Front==am;
            if(Peer(bm,bf)!=am)throw new InvalidDataException("Cannot save a nonreciprocal physical contact.");
            result.Links.Add(new(){A=a.SourceKey,B=b.SourceKey,AFront=front,BFront=bf});
        }
        result.Disarmed=unarmed.OrderBy(p=>p.Item1.SourceKey,StringComparer.Ordinal)
            .ThenBy(p=>p.Item2.SourceKey,StringComparer.Ordinal).Select(p=>new[]{p.Item1.SourceKey,p.Item2.SourceKey}).ToList();
        result.Discovered=discovered.OrderBy(p=>p.Item1.SourceKey,StringComparer.Ordinal)
            .ThenBy(p=>p.Item2.SourceKey,StringComparer.Ordinal).Select(p=>new[]{p.Item1.SourceKey,p.Item2.SourceKey}).ToList();
        Validate(result,cars.Select(c=>c.SourceKey));
        return result;
    }
    public static void Validate(SnapshotNativePhysicalContacts? saved,IEnumerable<string> carIds)
    {
        if(saved is null)return;
        if(saved.Schema!="physical-contact-state/1"||saved.WorldOrder is null||saved.Links is null||saved.Disarmed is null||saved.Discovered is null)
            throw new InvalidDataException("Unsupported physical contact state layout.");
        var ids=carIds.ToHashSet(StringComparer.Ordinal);var ends=new HashSet<(string,bool)>();var links=new HashSet<(string,string)>();
        if(saved.WorldOrder.Count!=ids.Count||saved.WorldOrder.Distinct(StringComparer.Ordinal).Count()!=ids.Count||
            !saved.WorldOrder.ToHashSet(StringComparer.Ordinal).SetEquals(ids))
            throw new InvalidDataException("Physical world order omits, duplicates or adds a source vehicle.");
        bool PairIds(string a,string b)=>a is not null&&b is not null&&ids.Contains(a)&&ids.Contains(b)&&string.CompareOrdinal(a,b)<0;
        foreach(var link in saved.Links)
            if(link is null||!PairIds(link.A,link.B)||!ends.Add((link.A,link.AFront))||
                !ends.Add((link.B,link.BFront))||!links.Add((link.A,link.B)))
                throw new InvalidDataException("Invalid, duplicate or foreign physical contact endpoint.");
        foreach(var list in new[]{saved.Disarmed,saved.Discovered})
        {
            var pairs=new HashSet<(string,string)>();
            foreach(var p in list)
                if(p is null||p.Length!=2||!PairIds(p[0],p[1])||!pairs.Add((p[0],p[1])))
                    throw new InvalidDataException("Invalid or duplicate physical contact arming identity.");
        }
        foreach(var p in saved.Discovered)
            if(!links.Contains((p[0],p[1])))throw new InvalidDataException("Discovered contact has no reciprocal saved link.");
    }
    public void Restore(SnapshotNativePhysicalContacts? saved)
    {
        if(saved is null)return;
        Validate(saved,cars.Select(c=>c.SourceKey));
        var byId=cars.ToDictionary(c=>c.SourceKey,StringComparer.Ordinal);
        var restoredOrder=saved.WorldOrder.Select(id=>byId[id]).ToArray();
        MovementOrderVersion98++;
        cars.Clear();cars.AddRange(restoredOrder);
        foreach(var car in cars){car.SourceGeometry!.Motion.Front=null;car.SourceGeometry.Motion.Rear=null;}
        foreach(var link in saved.Links)
        {
            var a=byId[link.A].SourceGeometry!.Motion;var b=byId[link.B].SourceGeometry!.Motion;
            if(link.AFront)a.Front=b;else a.Rear=b;
            if(link.BFront)b.Front=a;else b.Rear=a;
        }
        unarmed.Clear();discovered.Clear();
        foreach(var p in saved.Disarmed)unarmed.Add(Pair(byId[p[0]],byId[p[1]]));
        foreach(var p in saved.Discovered)discovered.Add(Pair(byId[p[0]],byId[p[1]]));
        RefreshRegistry();
        saved.Registry?.Restore(registry!);
        world.PhysicalMembership!.PublishPhysicalPeers();
    }

    /// <summary>Validate graph, complete route/object identities and every
    /// coordinate before the candidate may commit. No live registry mutates.</summary>
    public static void ValidateRegistry(NativeTrackObjectRegistryCheckpoint? saved,
        IReadOnlyList<SnapshotNativeVehicle> vehicles,TrainzLab.Assets.SceneAssets assets,bool includeProfileObjects=true)
    {
        if(saved is null)return;
        var source=assets.AuthoredRoute??throw new InvalidDataException("Missing saved registry source route.");
        if(saved.Version is not(1 or 2 or 3 or 4 or 5))throw new InvalidDataException("Unknown physical registry source population version.");
        var expected=NativeNormalSession.LoadContactRegistryPlacements(assets,includeProfileObjects,saved.Version>=2,saved.Version>=3,saved.Version<4,saved.Version>=5)
            .ToDictionary(p=>p.Id,p=>p.Coordinate,StringComparer.Ordinal);
        foreach(var car in vehicles)
            expected.Add(car.Id,new(car.Coordinate.Edge,car.Coordinate.Distance,car.Coordinate.Flipped));
        var retired=vehicles.Where(v=>v.MotionBlockerWord>=1||v.Derailed==1&&
            (v.OffTrack is not null||v.RigidHistory is not null)&&v.Coordinate.Edge==-1&&
            BitConverter.SingleToUInt32Bits(v.Coordinate.Distance)==0&&!v.Coordinate.Flipped)
            .Select(v=>v.Id).ToHashSet(StringComparer.Ordinal);
        if(saved.Entries is null||saved.Nodes is null||saved.Entries.Count!=expected.Count||
            saved.Entries.Any(e=>e is null||!expected.TryGetValue(e.Id,out var coordinate)||
                e.Edge!=coordinate.Edge||e.DistanceBits!=BitConverter.SingleToUInt32Bits(coordinate.Distance)||
                e.Flipped!=coordinate.Flipped||!e.HasRegistry&&!retired.Contains(e.Id)))
            throw new InvalidDataException("Physical registry contains foreign, stale or nonfinite coordinates.");
        var nodes=source.Links.Keys.ToDictionary(id=>checked((int)id),_=>new NativeTrackObjectRegistry.Node());
        var entries=expected.ToDictionary(p=>p.Key,p=>new NativeTrackObjectRegistry.Entry{Coordinate=p.Value,HasRegistry=true},StringComparer.Ordinal);
        // Checkpoint.Restore only touches the staging dictionaries; it does not
        // call route methods. This validates full intrusive linkage atomically.
        saved.Restore(new NativeTrackObjectRegistry(null!,nodes,entries));
    }

    /// <summary>Read the already-installed live source registry. Query calls do
    /// not refresh coordinates, retire actors or publish synthetic moves.</summary>
    internal NativeTrackObjectRegistry SourceQueryRegistry83
    {
        get
        {
            if(registry is null)
            {
                registry=world.CreateContactRegistry(cars,registryListener);
                iterator=world.CreateContactIterator(registry,cars);
            }
            return registry;
        }
    }

    /// <summary>Read an already restored canonical row without initializing,
    /// refreshing or publishing the registry. Retired cars keep this source
    /// tombstone after their manager registration owner is gone.</summary>
    internal bool TrySourceQueryRegistration83(TrainVehicle car,out NativeTrackObjectRegistry.Entry entry)
    {
        entry=null!;
        return ReferenceEquals(byId.GetValueOrDefault(car.SourceKey),car)&&registry is not null&&
            registry.Entries.TryGetValue(car.SourceKey,out entry!);
    }

    private void RefreshRegistry()
    {
        if(registry is null)
        {
            registry=world.CreateContactRegistry(cars,registryListener);
            iterator=world.CreateContactIterator(registry,cars);
        }
        foreach(var car in cars)
        {
            var entry=registry.Entries[car.SourceKey];var coordinate=car.SourceGeometry!.Coordinate;
            if(!Live(car))
            {
                // Deferred owners can finish a committed coordinate readback
                // after their registry link is retired. Retain their CURRENT
                // geometry coordinate in the same unregistered entry; a cold
                // continuation must not revive a stale pre-release position.
                entry.Coordinate=coordinate;
                NativeSourceRegistryFactory.RetireVehicle(registry,car.SourceKey);continue;
            }
            if(entry.Coordinate==coordinate)continue;
            entry.Coordinate=coordinate;
            registry.Publish(car.SourceKey,false,registryNotify83,registryContext83,registryNotify83);
        }
    }

    /// <summary>0x540074 initializes at the CENTRE, adds 50m to iterator
    /// distance, and 0x121e74 takes the first returned vehicle (0x40000).
    /// Actual car identities supply that classification, not world proximity.</summary>
    public TrainVehicle? FirstVehicleAhead(TrainVehicle car,bool front)
    {
        RefreshRegistry();
        return FirstVehicleAheadInCurrentRegistry(car,front);
    }

    private TrainVehicle? FirstVehicleAheadInCurrentRegistry(TrainVehicle car,bool front)
    {
        var coordinate=car.SourceGeometry!.Coordinate;
        var state=new NativeTrackObjectIterator.State{Coordinate=coordinate,
            Direction=front?coordinate.Flipped:!coordinate.Flipped,Maximum=50f,Current=car.SourceKey};
        string? id;
        while((id=iterator!.Next(state)) is not null)
            if(byId.TryGetValue(id,out var candidate)&&Live(candidate))return candidate;
        return null;
    }
    private Vector3 Point(TrainVehicle car,NativeVehiclePoint kind)
    {
        var source=car.SourceGeometry!;
        var p=geometry.PhysicalContactPoint?.Invoke(source,kind)??geometry.Point(source,kind).Coordinates;
        return NativeNormalReadback.RenderPosition(p);
    }
    private End MakeEnd(TrainVehicle car,bool front)
    {
        var kind=front?NativeVehiclePoint.FrontCoupler:NativeVehiclePoint.RearCoupler;
        Vector3 centre=Point(car,NativeVehiclePoint.Centre),point=Point(car,kind),outward=point-centre;
        if(outward.LengthSquared>1e-8f)outward.Normalize();
        return new(car,front,geometry.Coordinate(car.SourceGeometry!,kind),centre,point,outward);
    }
    private bool SweptContact98(End a,End b,float dt)
    {
        if(!(dt>0f)||Vector3.Dot(a.Outward,b.Outward)>=0f)return false;
        double av=a.Car.Dynamics!.NativeForce.Pipeline.Motion.Momentum/a.Car.SourceGeometry!.Motion.MassKg;
        double bv=b.Car.Dynamics!.NativeForce.Pipeline.Motion.Momentum/b.Car.SourceGeometry!.Motion.MassKg;
        double closing=(a.Front?av:-av)+(b.Front?bv:-bv);
        if(!(closing>0d)||!double.IsFinite(closing))return false;
        float band=1f+(float)(closing*dt);
        if(!float.IsFinite(band)||(a.Point-b.Point).LengthSquared>band*band)return false;
        // The original iterator established which car is ahead. Confirm the
        // two coupler planes on its reciprocal authored path before adding
        // the look-ahead contact. The existing solver owns the impact.
        return Along(a.Coordinate,b.Coordinate,a.Front,band) is float gap&&gap>=0f;
    }
    private static bool Connected(NativeMotionVehicle m,bool front)=>front?m.FrontConnected:m.RearConnected;
    private static NativeMotionVehicle? Peer(NativeMotionVehicle m,bool front)=>front?m.Front:m.Rear;

    /// <summary>Selected-branch authored distance to an endpoint. Different
    /// nearby parallel rails cannot pass this test. A small negative distance
    /// permits resolving an end that already overlaps within one prediction.</summary>
    private float? Along(NativeTrackCoordinate from,NativeTrackCoordinate target,bool forward,float maximum)
    {
        float travelled=0;var c=from;var seen=new HashSet<(int,bool)>();
        for(int count=0;count<512&&travelled<=maximum;count++)
        {
            if(!geometry.Route.TryLength(c.Edge,out float length)||length<=0)return null;
            if(c.Edge==target.Edge)
            {
                float d=target.Flipped==c.Flipped?target.Distance:length-target.Distance;
                float result=travelled+(forward?d-c.Distance:c.Distance-d);
                if(result>=-maximum&&result<=maximum)return result;
            }
            if(!seen.Add((c.Edge,c.Flipped)))return null;
            travelled+=forward?length-c.Distance:c.Distance;
            if(travelled>maximum||!geometry.Route.TryContinue(c,forward,out int next,out bool flipped))return null;
            if(!geometry.Route.TryLength(next,out float nextLength))return null;
            if(!geometry.Route.TryContinue(new(next,forward?0:nextLength,flipped),!forward,out int back,out _)||back!=c.Edge)return null;
            c=new(next,forward?0:nextLength,flipped);
        }
        return null;
    }

    public void Refresh(float dt)
    {
        PruneRetiredDiscoveries91();
        incomingSpeed.Clear();
        foreach(var car in cars)incomingSpeed[car]=car.SourceGeometry!.Speed;
        RefreshRegistry();
        // 0x540074 evaluates a retained peer too, including a connected peer.
        // Its deep-overlap branch calls both real admission receivers BEFORE
        // deciding whether the candidate remains. Do not discard that side
        // effect merely because no new contact needs to be published.
        foreach(var car in cars)
        foreach(bool front in ContactEnds88)
        {
            if(!Live(car))continue;
            var peer=Peer(car.SourceGeometry!.Motion,front);
            if(peer is null||!byMotion.TryGetValue(peer,out var other)||!Live(other))continue;
            var end=MakeEnd(car,front);
            var contact=NativeContactGeometry.Evaluate(end.Centre,end.Point,
                Point(other,NativeVehiclePoint.FrontCoupler),Point(other,NativeVehiclePoint.RearCoupler),
                car.Spec.MaxCouplerGap,other.Spec.MaxCouplerGap);
            NativeContactDerailment.Apply(world,car,other,contact.Derail);
        }
        // Marker publication may have removed the old pointers already. Arming
        // still belongs to that pair, not the currently selected train or UI.
        foreach(var pair in unarmed.ToArray())
        {
            if(!Live(pair.Item1)||!Live(pair.Item2))continue;
            float nearest=float.PositiveInfinity;
            foreach(bool af in ContactEnds88)foreach(bool bf in ContactEnds88)
                nearest=Math.Min(nearest,(MakeEnd(pair.Item1,af).Point-MakeEnd(pair.Item2,bf).Point).Length);
            if(nearest>1f)unarmed.Remove(pair);
        }
        // First retire distant non-connected peers. Keeping the old split peer
        // forever prevented a detached car from contacting a THIRD train.
        foreach(var a in cars)
        foreach(bool af in ContactEnds88)
        {
            var am=a.SourceGeometry!.Motion;var bm=Peer(am,af);
            if(bm is null||Connected(am,af)||!byMotion.TryGetValue(bm,out var b)||
                !Live(a)||!Live(b)||
                string.CompareOrdinal(a.SourceKey,b.SourceKey)>=0)continue;
            bool bf=bm.Front==am;
            if(Peer(bm,bf)!=am||Connected(bm,bf))continue;
            var pair=Pair(a,b);
            if(!discovered.Contains(pair))unarmed.Add(pair);
            var ae=MakeEnd(a,af);var be=MakeEnd(b,bf);
            var contact=NativeContactGeometry.Evaluate(ae.Centre,ae.Point,
                Point(b,NativeVehiclePoint.FrontCoupler),Point(b,NativeVehiclePoint.RearCoupler),
                a.Spec.MaxCouplerGap,b.Spec.MaxCouplerGap);
            if(!contact.CandidateRetained&&(ae.Point-be.Point).Length>1f&&
                (!discovered.Contains(pair)||!SweptContact98(ae,be,dt)))
            {
                world.PhysicalMembership!.RetireCollisionContact(a,b);
                world.RecordPhysicalContactPeers(a,b);
                unarmed.Remove(pair);discovered.Remove(pair);RetiredContacts++;
            }
        }
        // The source asks the original iterator for ONE candidate per end.
        // Do not sort global endpoint pairs by Euclidean distance: on curves
        // and ties that could skip the first car on the selected authored line.
        // Only the installed drawn-contact producer with already-published
        // bodies is read-only here: a lazy EnsureBody can publish/derail, and an
        // arbitrary research callback can mutate the world. The first query
        // still refreshes after every earlier overlap/retirement operation.
        // Once current, do not rescan ALL cars for each remaining free end.
        // Any admission/contact mutation below restores the original refresh
        // behavior for the remainder of this pass. Public queries always refresh.
        bool reuseRegistry=geometry.Route is NativeAuthoredTrackRoute&&
            geometry.PhysicalContactPoint is {} contactPoint&&
            contactPoint.Target is NativeDrawnVehicleContacts&&contactPoint.GetInvocationList().Length==1;
        if(reuseRegistry)
            foreach(var member in cars)
                if(member.SourceGeometry!.Body is null){reuseRegistry=false;break;}
        bool registryCurrent=false;
        foreach(var car in cars)
        foreach(bool front in ContactEnds88)
        {
            if(!Live(car))continue;
            if(Peer(car.SourceGeometry!.Motion,front) is not null)continue;
            var other=reuseRegistry&&registryCurrent
                ?FirstVehicleAheadInCurrentRegistry(car,front):FirstVehicleAhead(car,front);
            registryCurrent=true;
            if(other is null||ReferenceEquals(car,other))continue;
            var a=MakeEnd(car,front);
            var bf=MakeEnd(other,true);var br=MakeEnd(other,false);
            var c=NativeContactGeometry.Evaluate(a.Centre,a.Point,bf.Point,br.Point,
                car.Spec.MaxCouplerGap,other.Spec.MaxCouplerGap);
            NativeContactDerailment.Apply(world,car,other,c.Derail);
            if(c.Derail)reuseRegistry=false;
            if(!Live(car)||!Live(other))continue;
            // The new receiver's peer-end inference uses the nearer endpoint.
            static float PlanarSquared(Vector3 p,Vector3 q)
            {var d=p-q;return d.X*d.X+d.Z*d.Z;}
            var b=PlanarSquared(a.Point,bf.Point)<=PlanarSquared(a.Point,br.Point)?bf:br;
            if(Peer(other.SourceGeometry!.Motion,b.Front) is not null)continue;
            uint ma=world.NativeManagerIdentityOf(a.Car),mb=world.NativeManagerIdentityOf(b.Car);
            if(ma==0||mb==0||ma==mb)continue;
            double av=a.Car.Dynamics!.NativeForce.Pipeline.Motion.Momentum/a.Car.SourceGeometry!.Motion.MassKg;
            double bv=b.Car.Dynamics!.NativeForce.Pipeline.Motion.Momentum/b.Car.SourceGeometry!.Motion.MassKg;
            float band=1f+(float)(Math.Abs(av)+Math.Abs(bv))*dt;
            float distance=(a.Point-b.Point).Length;
            if(distance>band)continue;
            if(!c.CandidateRetained&&distance>1f&&!SweptContact98(a,b,dt))continue;
            reuseRegistry=false;
            if(world.PhysicalMembership!.AttachCollisionContact(a.Car,b.Car,a.Front,b.Front))
            {discovered.Add(Pair(a.Car,b.Car));world.RecordPhysicalContactPeers(a.Car,b.Car);PublishedContacts++;}
        }
    }

    /// <summary>Commit after every manager completed its post and readback, never
    /// during a manager-order iteration. Momentum remains in each car's actual
    /// force/motion owner; membership does not snap either train to zero.</summary>
    public void CoupleClosedContacts()
    {
        PruneRetiredDiscoveries91();
        foreach(var pair in discovered.ToArray())
        {
            if(!Live(pair.Item1)||!Live(pair.Item2)){discovered.Remove(pair);unarmed.Remove(pair);continue;}
            // Source ordering is the durable world list, not string ordering of
            // the identity pair used by the save's sets. Native tie ownership
            // and the caller's +b54/+b5d fields are asymmetric.
            var a=pair.Item1;var b=pair.Item2;
            if(cars.IndexOf(a)>cars.IndexOf(b))(a,b)=(b,a);
            var am=a.SourceGeometry!.Motion;var bm=b.SourceGeometry!.Motion;
            if(unarmed.Contains(pair)||am.Front!=bm&&am.Rear!=bm)continue;
            bool af=am.Front==bm,bf=bm.Front==am;
            if(Connected(am,af)||Peer(bm,bf)!=am)continue;
            double gap=geometry.MeasureContactGap(am,bm);
            if(gap>Math.Min(a.Spec.MaxCouplerGap,b.Spec.MaxCouplerGap))continue;
            float va=incomingSpeed.GetValueOrDefault(a,a.SourceGeometry!.Speed);
            float vb=incomingSpeed.GetValueOrDefault(b,b.SourceGeometry!.Speed);
            // build97-fix3: a crash (closing far faster than coupling speed, derailment realism on) derails both contact cars
            // through the original 0x53a714 receivers instead of coupling them.
            if(world.TryCollisionDerail97f3(a,b,af,bf,va,vb,out string crash97f3))
            {LastCouplingDetail=crash97f3;discovered.Remove(pair);unarmed.Remove(pair);continue;}
            bool request=world.NativeAutomaticConnectRequest(a,b);
            bool joined=request&&world.MergePhysicalContact(a,b,out _);
            world.ApplyAutomaticContactFeedback(a,b,af,bf,va,vb,joined,out string detail);
            LastCouplingDetail=detail;
            if(joined)CoupledManagers++;
            // 0x54737c's existing-peer branch returns immediately. A refused
            // request or a damaged new joint must not retry every frame while
            // these same physical peers remain touching.
            if(!joined||!Connected(am,af))unarmed.Add(pair);
            if(joined&&Connected(am,af))discovered.Remove(pair);
        }
    }
}

/// <summary>Original 0x545054's POST-connect speed branch. +b54 is the
/// calling vehicle's maximum relative couple velocity; equality is admitted.
/// All 81 captured cars carry 8 m/s. Zero/negative disables the comparison.
/// Both +4fd feedback bytes bypass this branch and its final pair messages.</summary>
public static class NativeAutomaticContactPolicy
{
    public readonly record struct Impact(float RelativeSpeed,bool OverLimit,bool BreakBoth);
    public static Impact Evaluate(float ownSpeed,float peerSpeed,bool sameEnd,float limit,
        bool suppressed,bool breakageEnabled,uint resultingManagerMode)
    {
        float other=sameEnd?-peerSpeed:peerSpeed;
        float relative=MathF.Abs(other-ownSpeed);
        bool over=!suppressed&&limit>0&&limit<relative;
        return new(relative,over,over&&breakageEnabled&&resultingManagerMode==2);
    }
}

public sealed partial class TrainSim
{
    public NativeLiveVehicleContacts? LiveVehicleContacts { get; internal set; }

    internal NativeTrackObjectRegistry CreateContactRegistry(IReadOnlyList<TrainVehicle> cars,
        NativeRegionListenerOwner listener)
    {
        foreach(var car in cars)listener.Subscribe(car.NativeIdentity!=0?car.NativeIdentity:
            throw new InvalidDataException("Contact registry requires allocated source identities."));
        var services=new NativeSourceRegistryFactory.RegistrationServices
        {
            HasContext=_=>listener.HasContext(0),Phase=(_,_)=>listener.NotifyWithoutReceipt(1),
            Context=(_,_)=>listener.NotifyWithoutReceipt(1),Notify=_=>listener.NotifyWithoutReceipt(1),
        };
        return NativeSourceRegistryFactory.Build(AuthoredGeometry!.Route,cars,services,_authoredTrackObjects,
            ValidateQuickDriveVehicleOrigin,NativeDetachedRestoreAdmitted);
    }
    internal NativeTrackObjectIterator CreateContactIterator(NativeTrackObjectRegistry registry,
        IReadOnlyList<TrainVehicle> cars)
        =>NativeSourceRegistryFactory.BuildIterator(AuthoredGeometry!.Route,registry,cars,_authoredTrackObjects);

    internal void RecordPhysicalContactPeers(TrainVehicle a,TrainVehicle b)
    {
        foreach(var car in new[]{a,b})
        {
            var m=car.SourceGeometry!.Motion;
            // A detached end can still have a collision peer. The original
            // retained-end receiver checks its separate connected flag before
            // joining; pending contacts must not consume the command's join.
            _couplerPeers[car]=(m.FrontConnected&&m.Front is {} f&&TryCarOfMotion(f,out var fc)?fc:null,
                m.RearConnected&&m.Rear is {} r&&TryCarOfMotion(r,out var rc)?rc:null);
        }
    }

    /// <summary>Registered Vehicle.Couple ->0x523664's immediate retained-end
    /// operation. No contact search, velocity cap, damage policy or demand clear
    /// is part of this path. Script-owned deferral remains a separate receiver.</summary>
    public bool TryNativeCoupleEnd(TrainVehicle member,int end,out string detail)
    {
        detail="No disconnected retained native peer at this end.";
        if(NativeWorld is null||PhysicalMembership is null||ManagerMembership is null||end is not(1 or 2)||
            member.SourceGeometry is not {} source)return false;
        var motion=source.Motion;var peerMotion=end==1?motion.Front:motion.Rear;
        bool connected=end==1?motion.FrontConnected:motion.RearConnected;
        if(peerMotion is null||connected||!TryCarOfMotion(peerMotion,out var peer))return false;
        if(!TryCurrentNativeCouplerManager119(member,out _)||!TryCurrentNativeCouplerManager119(peer,out _))
        {detail="The retained Couple endpoint no longer has two current native managers.";return false;}
        bool peerFront=ReferenceEquals(peerMotion.Front,motion),peerRear=ReferenceEquals(peerMotion.Rear,motion);
        if(peerFront==peerRear||(peerFront?peerMotion.FrontConnected:peerMotion.RearConnected))
        {detail="The retained Couple endpoint is not reciprocal and disconnected.";return false;}
        if(_worldPermission.Active!=0&&_worldPermission.Unrestricted==0)
        {detail="The original world client permission refused the retained Couple request.";return false;}
        object? own=ManagerOfCar(member),other=ManagerOfCar(peer);
        if(own is null||other is null)return false;
        if(!NativeCouplingOwnersCompatible89(own,other))
        {detail="Distinct nonempty native client owners refused the retained-end request.";return false;}
        foreach(var manager in new[]{own,other}.OfType<Train>())
            if(ManagerDeferredSlot(manager)?.Owner is {References:>0,ReadyByte:0})
            {detail="Native scripted Couple requires its asynchronous manager invocation receiver.";return false;}
        IReadOnlyList<TrainVehicle> members=own switch
        {Train train=>ManagerMembership.Owners[train].Members.Ordered,NativeManagerClone clone=>clone.Members,_=>[]};
        if(members.Any(car=>!_vehicleRecords.ContainsKey(car)))
            throw new InvalidDataException("Explicit Couple has no retained per-member stop-request owner.");
        // 0x568b70(manager,0): clear every caller-manager control+164 byte.
        foreach(var car in members)_vehicleRecords[car].StopRequestReceiver(0);
        if(ReferenceEquals(own,other))PhysicalMembership.ConnectRetainedContact(member,peer);
        else if(!MergePhysicalContact(member,peer,out detail))return false;
        PhysicalMembership.PublishPhysicalPeers();RecordPhysicalContactPeers(member,peer);
        if(!TryCompiledVehiclePair(member,peer,"Coupled"))
        {
            VehicleMessageEndpoint(member).Send("Vehicle","Coupled",0);
            VehicleMessageEndpoint(peer).Send("Vehicle","Coupled",0);
        }
        detail=$"Explicit native retained-end Couple {member.SourceKey}:{end} -> {peer.SourceKey}; physical state and demand retained.";
        return true;
    }

    private int _decodedContactAdmissions;
    private int _decodedContactRefusals;
    /// <summary>D2: decoded step-16 admissions/refusals for the native retained couple.
    /// The end is admitted only when its SecondPost step-16 gap double is inside the
    /// verified slack limit (0.08 m); an end above it is refused with the decoded gap.</summary>
    public int DecodedContactAdmissions=>_decodedContactAdmissions;
    public int DecodedContactRefusals=>_decodedContactRefusals;
    public float LastDecodedContactGap {get;private set;}=float.NaN;
    public string LastDecodedContactDetail {get;private set;}="";
    internal bool TryNativeRetainedCouple(Train driven,out Train? coupled,out string detail)
    {
        coupled=null;detail="No disconnected retained peer in this manager.";
        if(ManagerMembership is null||!ManagerMembership.Owners.TryGetValue(driven,out var owner))return false;
        foreach(var member in owner.Members.Ordered.ToArray())
        foreach(int end in new[]{1,2})
        {
            var motion=member.SourceGeometry!.Motion;var peer=end==1?motion.Front:motion.Rear;
            if(peer is null||(end==1?motion.FrontConnected:motion.RearConnected))continue;
            var decoded=DecodedCouplerEnd(member,end);
            LastDecodedContactGap=decoded.Gap;
            if(!decoded.Closed)
            {
                _decodedContactRefusals++;
                detail="Decoded step-16 gap "+decoded.Gap.ToString("F3")+" m is above the "+
                    "verified slack limit "+NativeGapSigns.SlackLimit.ToString("F3")+" m.";
                LastDecodedContactDetail=detail;
                continue;
            }
            _decodedContactAdmissions++;
            LastDecodedContactDetail="decoded gap "+decoded.Gap.ToString("F3")+" m <= "+
                NativeGapSigns.SlackLimit.ToString("F3")+" m";
            Train? previous=TryCarOfMotion(peer,out var car)?ManagerOfCar(car) switch
                {Train t=>t,NativeManagerClone c=>c.Source,_=>null}:null;
            if(TryNativeCoupleEnd(member,end,out detail)){coupled=previous;return true;}
        }
        return false;
    }

    private bool NativeCouplingOwnersCompatible89(object own,object other)
    {
        var a=DriverOwnerFor(own).ObservedOwner;
        var b=DriverOwnerFor(other).ObservedOwner;
        return a is not {References:>0}||b is not {References:>0}||ReferenceEquals(a,b);
    }

    /// <summary>0x54737c first/last member capability checks, followed by
    /// 0x545054's world permission and distinct script-owner checks.</summary>
    internal bool NativeAutomaticConnectRequest(TrainVehicle a,TrainVehicle b)
    {
        if(_worldPermission.Active!=0&&_worldPermission.Unrestricted==0)return false;
        foreach(var car in new[]{a,b})
        {
            IReadOnlyList<TrainVehicle> members=ManagerOfCar(car) switch
            {
                NativeManagerClone clone=>clone.Members,
                Train train when ManagerMembership is not null=>ManagerMembership.Owners[train].Members.Ordered,
                _=>Array.Empty<TrainVehicle>(),
            };
            if(members.Count==0)return false;
            int mask=car.Dynamics!.CouplerCapabilities;
            if(ReferenceEquals(members[0],car)&&(mask&1)==0)return false;
            if(ReferenceEquals(members[^1],car)&&(mask&2)==0)return false;
        }
        var own=ManagerOfCar(a);var other=ManagerOfCar(b);
        return own is not null&&other is not null&&NativeCouplingOwnersCompatible89(own,other);
    }

    internal void ApplyAutomaticContactFeedback(TrainVehicle a,TrainVehicle b,bool af,bool bf,
        float ownSpeed,float peerSpeed,bool request,out string detail)
    {
        bool suppressed=a.CouplingFeedbackSuppressed!=0||b.CouplingFeedbackSuppressed!=0;
        uint mode=ManagerOfCar(a) switch
        {Train t=>t.Physics.EngineControls.Graph.State.Mode,NativeManagerClone c=>c.State.Mode,_=>0};
        var impact=NativeAutomaticContactPolicy.Evaluate(ownSpeed,peerSpeed,af==bf,
            a.Spec.MaxCoupleSpeedMps,suppressed,a.ModeGate.Read(),mode);
        if(impact.BreakBoth)
        {
            // 0x545054 calls the COMPLETE 0x5442d8 twice, in this order. Each
            // invocation clears its current manager's demand, runs 0x5437ec's
            // native split, then damages ONLY its caller's end and pipe.
            BreakAutomaticContactCaller(a,b,af);
            BreakAutomaticContactCaller(b,a,bf);
        }
        else if(impact.OverLimit)
        {
            if(!TryCompiledVehiclePair(a,b,"BadCouple"))
            {
                VehicleMessageEndpoint(a).Send("Vehicle","BadCouple",0);
                VehicleMessageEndpoint(b).Send("Vehicle","BadCouple",0);
            }
        }
        if(!suppressed)
        {
            string message=request?"Coupled":"Collided";
            if(!TryCompiledVehiclePair(a,b,message))
            {
                VehicleMessageEndpoint(a).Send("Vehicle",message,0);
                VehicleMessageEndpoint(b).Send("Vehicle",message,0);
            }
        }
        detail=$"Automatic contact {a.SourceKey} -> {b.SourceKey}: request={request}, "+
            $"relative={impact.RelativeSpeed:R}m/s, limit={a.Spec.MaxCoupleSpeedMps:R}m/s, "+
            $"mode={mode}, damaged={impact.BreakBoth}; source 0x54737c/0x545054.";
    }

    private void BreakAutomaticContactCaller(TrainVehicle member,TrainVehicle peer,bool front)
    {
        object? manager=ManagerOfCar(member);
        Train train=manager switch
        {Train t=>t,NativeManagerClone c=>c.Source,_=>throw new InvalidDataException("Automatic break has no manager.")};
        if(manager is NativeManagerClone clone)clone.State.Demand=0;
        else train.Physics.EngineControls.Graph.State.Demand=0;
        ApplyCouplerBreak(train,member,peer,front?1:2);
        NativePhysicalConnection.ClearBreakCallerState(front,()=>member.Dynamics!.CouplerCapabilities,
            value=>member.Dynamics!.CouplerCapabilities=value,_=>member.Dynamics!.Air!.OnCouplerBreakage());
        if(!TryCompiledVehicleEvent(member,"Coupler breakage",member.NativeIdentity))
            VehicleMessageEndpoint(member).Send("Vehicle","Coupler breakage",member.NativeIdentity);
        if(!TryCompiledVehicleEvent(member,"Coupler breakage notify",0))
            VehicleMessageEndpoint(member).Send("Vehicle","Coupler breakage notify",0);
        PhysicalMembership!.PublishPhysicalPeers();
        RecordPhysicalContactPeers(member,peer);
        RefreshFollowupMaps();
    }

    /// <summary>Contact merge through decoded manager selection/transfer, with
    /// application roster reconciliation afterwards. No velocity reset occurs.
    /// Native manager priority determines the survivor. A selectable Train
    /// container is materialised for each clone as an application adapter,
    /// preserving its identity-bearing car owners and source state.</summary>
    internal bool MergePhysicalContact(TrainVehicle a,TrainVehicle b,out string detail)
    {
        detail="";object? ao=ManagerOfCar(a),bo=ManagerOfCar(b);
        if(ao is null||bo is null||ReferenceEquals(ao,bo))return false;
        if(_splitServices is null||PhysicalMembership is null||ManagerMembership is null)return false;
        if(!NativeCouplingOwnersCompatible89(ao,bo))
        {detail="Distinct nonempty native client owners retain separate managers.";return false;}
        if(ao is NativeManagerClone ac)
        {
            // Explicit application adapter: native clones have no selectable
            // Train container. Materialise one through real membership receivers
            // before merging; every existing car/geometry/momentum
            // stays the same owner. The new manager gets a fresh identity.
            PromoteContactClone(ac);
            ao=ManagerOfCar(a);bo=ManagerOfCar(b);
        }
        if(bo is NativeManagerClone bc)
        {
            PromoteContactClone(bc);
            ao=ManagerOfCar(a);bo=ManagerOfCar(b);
        }
        var trains=new[]{ao as Train,bo as Train}.OfType<Train>().ToArray();
        // Bind peers BEFORE add's physical endpoint insertion rule runs.
        PhysicalMembership.ConnectRetainedContact(a,b);
        NativeManagerMembership.Merge(a,b,_splitServices.Membership);
        object? survivor=ManagerOfCar(a);
        if(!ReferenceEquals(survivor,ManagerOfCar(b))||survivor is not Train train)
            throw new InvalidDataException("Physical contact merge did not produce one Train manager.");
        foreach(var manager in trains)
        {
            var members=ManagerMembership.Owners[manager].Members.Ordered.ToArray();
            manager.Vehicles.Clear();manager.Vehicles.AddRange(members);
            if(members.Length==0)
            {
                train.Driver??=manager.Driver;manager.Driver=null;manager.Consumed=true;
                manager.Throttle=false;manager.VmDccThrottle=0;
            }
        }
        foreach(var car in train.Vehicles)RebindMembershipMember(car,train);
        NativeDriverLocationsChanged();
        foreach(var clone in new[]{ao as NativeManagerClone,bo as NativeManagerClone}.OfType<NativeManagerClone>())
            if(clone.Members.Count==0)_cloneSourceOrder[clone]=[];
        AfterNativeMembershipChange(train,publishCouplers:false);
        PhysicalMembership.PublishPhysicalPeers();MembershipGeneration++;
        RecordPhysicalContactPeers(a,b);
        detail=$"Contact coupled {a.SourceKey} and {b.SourceKey} into {train.Name} ({train.Vehicles.Count} cars); momenta retained.";
        return true;
    }

    private Train PromoteContactClone(NativeManagerClone clone)
    {
        var members=clone.Members.ToArray();
        if(members.Length==0||IdentityPool is null||ManagerMembership is null||_splitServices is null)
            throw new InvalidOperationException("A contact clone needs live members and membership services.");
        var train=new Train(Network){Name=clone.Name+" (contact)",ConsistIndex=Trains.Count,
            NativeIdentity=IdentityPool.Allocate(),Vehicles=[],
            BindProjectionError=clone.Source.BindProjectionError,
            BindReconstructionError=clone.Source.BindReconstructionError};
        var state=CaptureManagerRow(train.ConsistIndex,train.NativeIdentity,new NativeManagerControlGraph(clone.State));
        NativeContinuation.ApplyManagerState(train.Physics.EngineControls.Graph.State,state);
        // The copied controls belong to an EMPTY destination collection. Its
        // add receivers count each incoming member; copying the source count
        // here counted the clone's members twice and broke cold restoration.
        train.Physics.EngineControls.Graph.State.DeclaredMemberCount=0;
        train.VmDccThrottle=0;train.Brake=false;
        Trains.Add(train);ManagerMembership.Attach(train);AddNativeTrainManager(train);
        var first=members[0];var set=members.ToHashSet();
        var previous=new[]{_splitServices.Membership.Front(first),_splitServices.Membership.Rear(first)}
            .FirstOrDefault(p=>p is not null&&!set.Contains(p));
        NativeManagerMembership.Transfer(first,train,NativeManagerMembership.Entry.ExcludingPeer,previous,_splitServices.Membership);
        if(clone.Members.Count!=0)throw new InvalidDataException("Contact clone materialisation left members unbound.");
        train.Vehicles.AddRange(ManagerMembership.Owners[train].Members.Ordered);
        _cloneSourceOrder[clone]=[];
        foreach(var car in train.Vehicles)RebindMembershipMember(car,train);
        AfterNativeMembershipChange(train,publishCouplers:false);
        return train;
    }
}
