using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Normal gameplay binding of recovered registry, query and listener
/// components. Coordinates and junction choices belong to TrackNetwork, NOT
/// native authored curves. This graph supplies derived queries, not collision
/// authority, original scanner signal effects or compiled VM responses.</summary>
public sealed class GameplayNativeQueries
{
    private readonly TrainSim _world;
    private readonly Route _route;
    private TrainVehicle[] _membership = [];
    private bool[] _reversed = [];
    private Train[] _managers = [];
    private Dictionary<string,NativeTrackObjectRegistry.Entry> _entries = [];
    private Dictionary<string,ulong> _flags = [];
    private Dictionary<int,NativeTrackObjectIterator.Node> _nodes = [];
    private Dictionary<uint,NativeTrackObjectIterator.Boundary> _boundaries = [];
    private Dictionary<string,NativeListenerLifecycle.Observer> _observers = [];
    private Dictionary<string,NativeListenerLifecycle.Event> _events = [];
    private Dictionary<Train,Owner> _owners = [];
    private NativeTrackObjectRegistry? _registry;
    private NativeListenerLifecycle? _listeners;
    private NativeSourceVehicleGeometry? _geometry;
    private NativeSourceObjectQueries? _queries;
    private Dictionary<string,NativeSourceVehicleGeometry.Vehicle> _source = [];
    private Dictionary<string,TrainVehicle> _vehicles = [];
    public int Rebuilds { get; private set; }
    public long Publications { get; private set; }
    public long Scans { get; private set; }
    public long Observations { get; private set; }
    public long Notifications { get; private set; }
    public long RetiredSubscriptions { get; private set; }
    public int RegisteredCount => _entries.Count;

    private sealed class Owner
    {
        public required string Id;
        public NativeTrainLengthCache Length { get; } = new();
        public required NativeTracksideQueryScheduler.State Schedule;
        public required NativeCoupledMovementLimits Limits;
        public uint Random=0x9e3779b9;
    }
    public GameplayNativeQueries(TrainSim world) { _world=world;_route=new(world.Network); }

    // The original query convention: facing=true is canonical start->end.
    // NativeTrackNetworkRoute's older motion-preview convention is distinct.
    private sealed class Route(TrackNetwork network):INativeTrackRoute
    {
        public bool TryLength(int edge,out float length)
        {length=edge>=0&&edge<network.EdgeCount?network.Edge(edge).Length:0;return length>0;}
        public bool TryContinue(NativeTrackCoordinate coordinate,bool forward,out int next,out bool facing)
        {
            var edge=network.Edge(coordinate.Edge);
            int vertex=forward==coordinate.Flipped?edge.B:edge.A;
            if(!network.TryChooseNext(vertex,coordinate.Edge,out next,out _)){facing=false;return false;}
            var e=network.Edge(next);facing=forward?e.A==vertex:e.B==vertex;return true;
        }
        public NativeTrackCoordinate FromPose(TrackPose pose,bool reversed)
        {
            bool facing=(pose.Dir>0)==reversed;
            return new(pose.Edge,facing?pose.S:network.Edge(pose.Edge).Length-pose.S,facing);
        }
        public TrackPose ToPose(NativeTrackCoordinate c)=>new(){Edge=c.Edge,
            S=c.Flipped?c.Distance:network.Edge(c.Edge).Length-c.Distance,Dir=c.Flipped?(sbyte)1:(sbyte)-1};
        public NativeVehicleTrackPoint Project(NativeTrackCoordinate c)
        {
            var p=network.PositionAt(ToPose(c));
            return new(new(0,new Vector3(p.X,-p.Z,p.Y)),0);
        }
    }

    public void Synchronize()
    {
        var managers=_world.Trains.Where(t=>!t.Consumed&&t.Vehicles.Count>0).ToArray();
        var members=managers.SelectMany(t=>t.Vehicles).ToArray();
        if(!members.SequenceEqual(_membership)||!managers.SequenceEqual(_managers)||
            !members.Select(v=>v.Reversed).SequenceEqual(_reversed))Rebuild(managers,members);
        if(_registry is null)return;
        foreach(var vehicle in members)
        {
            string id=vehicle.SourceKey;var source=_source[id];
            var coordinate=_route.FromPose(vehicle.Pose,vehicle.Reversed);
            if(source.Coordinate==coordinate)continue;
            source.Coordinate=coordinate;source.State.RefreshFlags=0;
            _entries[id].Coordinate=coordinate;
            _registry.Publish(id,true,_=>{},Context,Notify);
            Publications++;
        }
        foreach(var train in managers)
        {
            var owner=_owners[train];
            foreach(var vehicle in train.Vehicles)
            {
                var m=_source[vehicle.SourceKey].Motion;
                m.MomentumKgMps=vehicle.Spec.MassKg*vehicle.BodyDynamics.Speed;
                _geometry!.RefreshGaps(m);
            }
            // Rigid application movement owns the publication boundary. Rebuild
            // derived length when coordinates change; never copy native lengths.
            owner.Length.Value=0;
        }
    }
    private void Rebuild(Train[] managers,TrainVehicle[] members)
    {
        if(_listeners is not null)
            foreach(string id in _observers.Keys)RetiredSubscriptions+=_listeners.RetireObserver(id).Count;
        if(members.Select(v=>v.SourceKey).Distinct().Count()!=members.Length)
            throw new InvalidDataException("Duplicate production vehicle identity in query registry.");
        _managers=managers;_membership=members;_reversed=members.Select(v=>v.Reversed).ToArray();
        _vehicles=members.ToDictionary(v=>v.SourceKey);
        _entries=[];_flags=[];_nodes=[];_boundaries=[];_observers=[];_events=[];_source=[];_owners=[];
        var registryNodes=new Dictionary<int,NativeTrackObjectRegistry.Node>();
        for(int i=0;i<_world.Network.EdgeCount;i++)
        {
            if(!_world.Network.IsDrivable(i))continue;
            var edge=_world.Network.Edge(i);string context="edge:"+i;
            registryNodes.Add(i,new(){HasContext=true});
            _nodes.Add(i,new((uint)edge.A,(uint)edge.B,context));
            _events.Add(context,new(){OrderKey=(uint)i});
        }
        uint order=(uint)_world.Network.EdgeCount;
        foreach(var vehicle in members)
        {
            string id=vehicle.SourceKey;var spans=vehicle.OriginalCouplerOffsets??new(vehicle.Length*.5f,vehicle.Length*.5f);
            var source=new NativeSourceVehicleGeometry.Vehicle {
                Motion=new(){Id=id,MassKg=vehicle.Spec.MassKg,SlackMeters=vehicle.Spec.MaxCouplerGap},
                Coordinate=_route.FromPose(vehicle.Pose,vehicle.Reversed),
                Offsets=new(spans.FrontMeters,spans.RearMeters,vehicle.ContactFrontZ??0,vehicle.ContactRearZ??0)
            };
            _source.Add(id,source);_entries.Add(id,new(){Coordinate=source.Coordinate,HasRegistry=true});
            // Application vehicle classification only. Do not fabricate the
            // original scanner's 0x8000 blocking/signal classifications.
            _flags.Add(id,1|0x40000);_events.Add(id,new(){OrderKey=order++});
        }
        foreach(var train in managers)
        {
            for(int i=0;i<train.Vehicles.Count;i++)
            {
                var v=train.Vehicles[i];var m=_source[v.SourceKey].Motion;
                int front=v.Reversed?i+1:i-1,rear=v.Reversed?i-1:i+1;
                m.Front=front>=0&&front<train.Vehicles.Count?_source[train.Vehicles[front].SourceKey].Motion:null;
                m.Rear=rear>=0&&rear<train.Vehicles.Count?_source[train.Vehicles[rear].SourceKey].Motion:null;
                m.FrontConnected=m.Front is not null;m.RearConnected=m.Rear is not null;
            }
            string id="manager:"+train.Vehicles[0].SourceKey;
            var observer=new NativeListenerLifecycle.Observer{OrderKey=order++,Flags=1};_observers.Add(id,observer);
            var owner=new Owner{Id=id,Schedule=new(){Observer=observer},Limits=new(train.Vehicles.Select(v=>
                new KeyValuePair<string,NativeMovementLimits>(v.SourceKey,new())))};
            _owners.Add(train,owner);
        }
        _registry=new(_route,registryNodes,_entries);_listeners=new(_observers,_events);
        _geometry=new(_source.Values.ToArray(),_route,_route.Project);
        _queries=new(_route,_registry,_entries,_flags,_nodes,_boundaries,
            id=>_vehicles[id].BodyDynamics.Speed,Context,Notify);
        _queries.Bind(_geometry);
        _geometry.InvalidateTrainLength=v=>{
            foreach(var owner in _owners.Values)owner.Length.Value=0;
        };
        foreach(string id in _entries.Keys)_registry.Publish(id,true,_=>{},Context,Notify);
        Rebuilds++;
    }
    private void Context(int edge,bool inserted)
    {Notifications+=_listeners!.Notify("edge:"+edge).Count;}
    private void Notify(string id) {Notifications+=_listeners!.Notify(id).Count;}

    public void Tick(float elapsed)
    {
        Synchronize();
        if(!float.IsFinite(elapsed)||elapsed<=0)return;
        foreach(var train in _managers)
        {
            var owner=_owners[train];
            // Reuse recovered timing arithmetic for application-derived train
            // queries. This is NOT 0x36f4a0's missing original VM caller.
            NativeTracksideQueryScheduler.Tick(owner.Schedule,elapsed,()=>{},()=>Refresh(train,owner),()=>{
                owner.Random^=owner.Random<<13;owner.Random^=owner.Random>>17;owner.Random^=owner.Random<<5;return owner.Random;
            });
        }
    }
    private float Length(Train train,Owner owner)=>owner.Length.Get(train.Vehicles.Select(v=>{
        var o=_source[v.SourceKey].Offsets;return new NativeTrainLengthMember(v.SourceKey,o.FrontCoupler,o.RearCoupler);
    }).ToArray(),(id,peer)=>NativeTrainLengthCache.PairDistance(_source[id].Motion,peer is null?null:_source[peer].Motion));
    private void Refresh(Train train,Owner owner)
    {
        RetiredSubscriptions+=_listeners!.RetireObserver(owner.Id).Count;
        _queries!.Observe=(_,id)=>_listeners.Subscribe(owner.Id,id);
        float length=Length(train,owner);var first=_source[train.Vehicles[0].SourceKey];
        try {owner.Limits.RefreshQueries(train.Vehicles.Select(v=>v.SourceKey).ToArray(),tip=>{
            Scans++;
            var request=NativeMovementQuerySetup.Prepare(_route,first.Coordinate,
                train.Vehicles[0].Reversed,first.Offsets.FrontCoupler,first.Offsets.RearCoupler,tip,length);
            var chosen=train.Vehicles[tip?0:^1];
            return _queries.Scan(request,tip,chosen.Reversed).Select(row=>{Observations++;return row;});
        });}finally{_queries.Observe=null;}
    }
    public float TrainLength(Train train) {Synchronize();return Length(train,_owners[train]);}
    public bool AllowsPlacement(Train train,TrackPose pose)
    {
        Synchronize();
        if(!_owners.ContainsKey(train))return false;
        var index=_managers.Select((t,i)=>(t,i)).ToDictionary(p=>p.t,p=>(uint)p.i);
        var rows=new Dictionary<string,NativePlacementClearance.Vehicle>();
        foreach(var manager in _managers)foreach(var vehicle in manager.Vehicles)
        {
            var s=_source[vehicle.SourceKey];rows.Add(vehicle.SourceKey,new(s.Coordinate,true,index[manager],
                s.Offsets.FrontCoupler,s.Offsets.RearCoupler,vehicle.Spec.MaxCouplerGap));
        }
        var boundaries=new Dictionary<uint,NativePlacementClearance.Boundary>();
        foreach(var group in _nodes.SelectMany(p=>new[]{(p.Value.Start,p.Key),(p.Value.End,p.Key)}).GroupBy(p=>p.Item1))
        {
            int[] handles=group.Select(p=>p.Key).ToArray();
            var members=rows.Where(p=>{
                var c=p.Value.Coordinate;if(!handles.Contains(c.Edge))return false;
                var edge=_world.Network.Edge(c.Edge);float s=c.Flipped?c.Distance:edge.Length-c.Distance;
                float startSpan=c.Flipped?p.Value.RearSpan:p.Value.FrontSpan;
                float endSpan=c.Flipped?p.Value.FrontSpan:p.Value.RearSpan;
                return edge.A==group.Key&&s<=startSpan || edge.B==group.Key&&edge.Length-s<=endSpan;
            }).Select(p=>p.Key).ToArray();
            boundaries.Add(group.Key,new(handles,members));
        }
        var iterator=new NativeTrackObjectIterator(_route,_registry!.Lookup,_flags,_nodes,_boundaries);
        var policy=new NativePlacementClearance(_route,iterator,rows,_flags,_nodes,boundaries);
        return policy.Allows(index[train],train.Vehicles.Select(v=>v.SourceKey).ToArray(),
            _route.FromPose(pose,train.Vehicles[0].Reversed));
    }
}
