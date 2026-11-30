namespace TrainzLab.Engine;

/// <summary>Application membership publication into persistent native physical
/// owners. Disconnect retains contact references and numeric/cached state;
/// connected flags control tension. Full native permission/VM/manager receivers
/// remain distinct from the existing application's accepted stopped operations.</summary>
public sealed class NativePhysicalMembership
{
    private readonly NativeAuthoredWorldBinding binding;
    private readonly Dictionary<TrainVehicle,byte> orientation;
    private IReadOnlyDictionary<TrainVehicle,NativeMemberNativeState>? managerLinks;
    private Dictionary<TrainVehicle,NativeVehicleControlOwner>? controls;
    /// <summary>The current owning manager's +0x1e4 length cache receiver.
    /// Reload current membership when invoked; coupling may migrate managers.</summary>
    public Action<TrainVehicle>? InvalidateManagerLength { get; set; }
    public NativePhysicalMembership(NativeAuthoredWorldBinding binding,NativeProductionVehicleInputs input)
    {
        this.binding=binding;orientation=input.ControlOrientation.ToDictionary(p=>p.Key,p=>p.Value);
        if(input.Bindings.Any(b=>!ReferenceEquals(b.Vehicle.SourceGeometry,b.Geometry))||
            orientation.Values.Any(v=>v>1))throw new InvalidDataException("Physical membership requires actual initialized source owners.");
    }
    public byte ControlOrientation(TrainVehicle vehicle)=>managerLinks is {} links
        ?links[vehicle].ManagerLink.ByteC:orientation[vehicle];

    internal NativeQuickDriveAdmissionStep PrepareQuickDriveAppend(NativeQuickDrivePlacementPlan plan,
        IReadOnlyDictionary<TrainVehicle,NativeVehicleControlOwner> added)
    {
        if(controls is null||managerLinks is null||added.Count!=plan.Train.Vehicles.Count||
            !added.Keys.ToHashSet().SetEquals(plan.Train.Vehicles)||added.Keys.Any(c=>orientation.ContainsKey(c)||controls.ContainsKey(c)))
            throw new InvalidDataException("Incomplete or duplicate new physical control owner.");
        return new(()=>
        {
            foreach(var row in added){orientation.Add(row.Key,plan.ControlOrientation[row.Key]);controls.Add(row.Key,row.Value);}
        },()=>
        {
            foreach(var row in added){orientation.Remove(row.Key);controls.Remove(row.Key);}
        });
    }
    /// <summary>Physical force and membership read the SAME original control+c
    /// byte. Seed the retained manager links from authored controls before adds.</summary>
    internal void BindManagerOrientationLinks(IReadOnlyDictionary<TrainVehicle,NativeMemberNativeState> links)
    {
        if(managerLinks is not null||links.Count!=orientation.Count||links.Keys.Any(c=>!orientation.ContainsKey(c)))
            throw new InvalidDataException("Physical control orientation must alias one complete manager-link owner.");
        foreach(var p in orientation)links[p.Key].ManagerLink.ByteC=p.Value;
        managerLinks=links;
    }
    private void SetOrientation(TrainVehicle car,byte value)
    {
        orientation[car]=value;
        if(managerLinks is {} links)links[car].ManagerLink.ByteC=value;
    }

    /// <summary>Train::Turnaround's 0x57033c control+c XOR1. Physical
    /// coordinates, peer-end identities, body attitudes and momenta do not turn.</summary>
    internal void Turnaround(IReadOnlyList<TrainVehicle> members)
    {
        if(members.Distinct().Count()!=members.Count||members.Any(c=>!orientation.ContainsKey(c)))
            throw new InvalidDataException("Turnaround requires the retained native member set.");
        foreach(var car in members)SetOrientation(car,(byte)(ControlOrientation(car)^1));
    }

    /// <summary>I4 continuation restore: replace the retained physical orientation bytes from
    /// a validated save. The caller validates the values (0/1) and the car coverage first; the
    /// physical peer links themselves are the authored source topology and are not rewritten
    /// here.</summary>
    internal void RestoreControlOrientation(IReadOnlyDictionary<TrainVehicle,byte> saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if(saved.Count!=orientation.Count||saved.Keys.Any(car=>!orientation.ContainsKey(car))||
            saved.Values.Any(value=>value>1))
            throw new InvalidDataException("Invalid saved physical orientation membership.");
        foreach(var pair in saved)SetOrientation(pair.Key,pair.Value);
    }
    /// <summary>Bind existing tick/reservoir owners, never create replacement
    /// control state. Call PublishCurrentMembership after a manager transition.</summary>
    public void BindControls(IReadOnlyDictionary<TrainVehicle,NativeVehicleControlOwner> owners)
    {
        if(controls is not null)throw new InvalidOperationException("Retain already bound physical control owners.");
        var members=binding.CaptureMembership().Keys.SelectMany(t=>t.Vehicles).ToArray();
        if(owners.Count!=members.Length||!owners.Keys.ToHashSet().SetEquals(members)||
            owners.Values.Distinct().Count()!=members.Length)
            throw new InvalidDataException("Missing, foreign or duplicate physical control owner.");
        foreach(var car in members)
        {
            var owner=owners[car];var air=car.Dynamics?.Air;
            if(air is null||owner.Id!=car.SourceKey||!ReferenceEquals(owner.Tick,air.NativeTick)||
                !ReferenceEquals(owner.Atmosphere,air.NativeAtmosphere)||
                owner.Quantities.Count!=air.NativeQuantities.Count||
                air.NativeQuantities.Any(p=>!owner.Quantities.TryGetValue(p.Key,out var q)||!ReferenceEquals(p.Value,q)))
                throw new InvalidDataException("Physical controls must alias actual per-car tick and quantity owners.");
        }
        controls=owners.ToDictionary(p=>p.Key,p=>p.Value);PublishCurrentMembership();
    }
    public void PublishCurrentMembership()
    {
        if(controls is null)return;
        var current=binding.CapturePhysicalMembership();
        if(!controls.Keys.ToHashSet().SetEquals(current.SelectMany(group=>group.Members)))
            throw new InvalidDataException("Current physical manager partition differs from its retained control owners.");
        var byMotion=controls.Keys.ToDictionary(Motion,v=>controls[v]);
        var publication=new List<(NativeVehicleControlOwner Owner,NativeVehicleControlOwner? Front,
            NativeVehicleControlOwner? Rear,byte FrontConnected,byte RearConnected,float Integrity,
            NativeEngineControlTick.Controls Shared)>();
        foreach(var group in current)
        foreach(var car in group.Members)
        {
            var owner=controls[car];var motion=Motion(car);var physics=car.Dynamics!;
            publication.Add((owner,motion.Front is {} front?byMotion[front]:null,
                motion.Rear is {} rear?byMotion[rear]:null,physics.FrontPipeConnected,physics.RearPipeConnected,
                physics.Air?.PipeIntegrity??throw new InvalidDataException("Current physical member has no retained air owner."),group.Controls));
        }
        // Resolve and validate the whole partition before publishing a link.
        foreach(var row in publication)
        {
            row.Owner.Front=row.Front;row.Owner.Rear=row.Rear;
            row.Owner.FrontConnected=row.FrontConnected;row.Owner.RearConnected=row.RearConnected;
            row.Owner.PipeIntegrity=row.Integrity;row.Owner.SharedControls=row.Shared;
        }
    }
    private NativeMotionVehicle Motion(TrainVehicle v)=>v.SourceGeometry?.Motion??throw new InvalidDataException("Missing physical geometry owner.");
    private bool AtFront(TrainVehicle v,bool head)=>head==(ControlOrientation(v)==0);
    private static NativeMotionVehicle? Peer(NativeMotionVehicle v,bool front)=>front?v.Front:v.Rear;
    private static bool Connected(NativeMotionVehicle v,bool front)=>front?v.FrontConnected:v.RearConnected;
    private Action<bool,byte> RawConnection(TrainVehicle vehicle)=> (front,value)=>
    {
        if(vehicle.Dynamics is not {} state)throw new InvalidDataException("Missing shared physical hose owner.");
        if(front)state.FrontPipeConnected=value;else state.RearPipeConnected=value;
        if(controls is not null)
        {if(front)controls[vehicle].FrontConnected=value;else controls[vehicle].RearConnected=value;}
    };
    private NativeVehicleTrackPoint Point(TrainVehicle vehicle,bool front)
        =>binding.Geometry.Point(vehicle.SourceGeometry!,front?NativeVehiclePoint.FrontCoupler:NativeVehiclePoint.RearCoupler);

    /// <summary>Refresh only physical adjacency. Unlike application roster
    /// publication this also covers active native clone members and preserves
    /// each member's independently rebound shared-controls owner.</summary>
    public void PublishPhysicalPeers()
    {
        if(controls is null)return;
        var byMotion=controls.Keys.ToDictionary(Motion,v=>controls[v]);
        foreach(var pair in controls)
        {
            var motion=Motion(pair.Key);var owner=pair.Value;var physics=pair.Key.Dynamics!;
            owner.Front=motion.Front is {} f?byMotion[f]:null;
            owner.Rear=motion.Rear is {} r?byMotion[r]:null;
            owner.FrontConnected=physics.FrontPipeConnected;
            owner.RearConnected=physics.RearPipeConnected;
        }
    }

    /// <summary>Publish a newly discovered collision contact without coupling
    /// manager membership or enabling tensile forces (native 0x5444fc request0).</summary>
    internal bool AttachCollisionContact(TrainVehicle a,TrainVehicle b,bool af,bool bf)
    {
        var invalidate=InvalidateManagerLength??throw new InvalidOperationException("No contact length invalidator.");
        bool attached=NativePhysicalConnection.PublishContact(Motion(a),Motion(b),af,bf,0,
            RawConnection(a),RawConnection(b),f=>Point(a,f),f=>Point(b,f),()=>invalidate(b),()=>invalidate(a));
        if(attached)
        {
            binding.Geometry.RefreshGaps(Motion(a));binding.Geometry.RefreshGaps(Motion(b));
            PublishPhysicalPeers();
        }
        return attached;
    }

    /// <summary>Retire a separated, reciprocal, non-tensile contact through the
    /// decoded pair clear. Its managers are already separate, so the native split
    /// receiver has no membership effect and no Decoupled event is due.</summary>
    internal void RetireCollisionContact(TrainVehicle a,TrainVehicle b)
    {
        var am=Motion(a);var bm=Motion(b);bool af=am.Front==bm,bf=bm.Front==am;
        if(Peer(am,af)!=bm||Peer(bm,bf)!=am||Connected(am,af)||Connected(bm,bf))
            throw new InvalidDataException("Only reciprocal disconnected contact may retire here.");
        var ap=a.Dynamics!;var bp=b.Dynamics!;
        NativePairClear.Apply(am,bm,()=>ap.FrontPipeConnected,()=>ap.RearPipeConnected,
            v=>NativePhysicalConnection.SetConnected(am,true,v,RawConnection(a)),
            v=>NativePhysicalConnection.SetConnected(am,false,v,RawConnection(a)),
            ()=>bp.FrontPipeConnected,()=>bp.RearPipeConnected,
            v=>NativePhysicalConnection.SetConnected(bm,true,v,RawConnection(b)),
            v=>NativePhysicalConnection.SetConnected(bm,false,v,RawConnection(b)),
            ()=>bm.Front is null?(byte)0:bp.FrontPipeConnected,
            ()=>bm.Rear is null?(byte)0:bp.RearPipeConnected,
            _=>false,()=>{},()=>{},()=>{});
        PublishPhysicalPeers();
    }

    internal void ConnectRetainedContact(TrainVehicle a,TrainVehicle b)
    {
        var am=Motion(a);var bm=Motion(b);
        NativePhysicalConnection.Rejoin(am,bm,am.Front==bm,bm.Front==am,RawConnection(a),RawConnection(b));
        PublishPhysicalPeers();
    }

    public void Validate()
    {
        var membership=binding.CapturePhysicalMembership();
        if(controls is not null&&!controls.Keys.ToHashSet().SetEquals(membership.SelectMany(group=>group.Members)))
            throw new InvalidDataException("Current physical manager partition differs from its retained control owners.");
        foreach(var group in membership)
        for(int i=0;i<group.Members.Count;i++)
        {
            var v=group.Members[i];var motion=Motion(v);
            // Composition may retain a separate wrapper over the same tick/air
            // owners. Native rebind updates that runtime wrapper; the authored
            // physical peer wrapper is not the manager tick's alias authority.
            if(controls is not null&&!ReferenceEquals(binding.ComposedMemberControls(v)??controls[v].SharedControls,group.Controls))
                throw new InvalidDataException("Current physical member aliases another manager's controls.");
            for(int side=0;side<2;side++)
            {
                bool head=side==0,front=AtFront(v,head);
                int index=head?i-1:i+1;
                NativeMotionVehicle? expected=index>=0&&index<group.Members.Count?Motion(group.Members[index]):null;
                var actual=Peer(motion,front);
                if(expected is not null&&actual!=expected || expected is null&&actual is not null&&Connected(motion,front))
                    throw new InvalidDataException("Current physical graph disagrees with ordered manager membership.");
                if(actual is not null&&actual.Front!=motion&&actual.Rear!=motion)
                    throw new InvalidDataException("Nonreciprocal retained physical contact.");
            }
        }
    }

    public Action PrepareSplit(Train train,int cut)
    {
        Validate();var left=train.Vehicles[cut-1];var right=train.Vehicles[cut];
        var a=Motion(left);var b=Motion(right);bool af=AtFront(left,false),bf=AtFront(right,true);
        if(left.Dynamics is null||right.Dynamics is null)throw new InvalidDataException("Missing shared physical hose owner.");
        if(Peer(a,af)!=b||Peer(b,bf)!=a)throw new InvalidDataException("Split boundary is not an actual reciprocal physical pair.");
        // Original disconnect retains pointers/gaps/accumulators/cache bits.
        // Changed manager lists are supplied by the application's split.
        return ()=>
        {
            train.Physics.EngineControls.Graph.State.Demand=0;
            NativePhysicalConnection.Disconnect(a,b,af,bf,RawConnection(left),RawConnection(right));
            // Complete 0x5442d8 clears only the caller's capability bit and
            // pipe integrity (+0x160). The peer's capability and all numeric geometry survive.
            NativePhysicalConnection.ClearBreakCallerState(af,()=>left.Dynamics!.CouplerCapabilities,
                value=>left.Dynamics!.CouplerCapabilities=value,
                _=>left.Dynamics!.Air?.OnCouplerBreakage());
        };
    }

    public Action PrepareCouple(Train train,Train other,bool headA,bool headB)
    {
        Validate();var aCar=train.Vehicles[headA?0:^1];var bCar=other.Vehicles[headB?0:^1];
        var a=Motion(aCar);var b=Motion(bCar);bool af=AtFront(aCar,headA),bf=AtFront(bCar,headB);
        if(aCar.Dynamics is null||bCar.Dynamics is null)throw new InvalidDataException("Missing shared physical hose owner.");
        if(Peer(a,af) is {} ap&&ap!=b || Peer(b,bf) is {} bp&&bp!=a)
            throw new InvalidDataException("A retained foreign physical contact needs its own retirement receiver before coupling.");
        if((Peer(a,af)==b)!=(Peer(b,bf)==a))
            throw new InvalidDataException("A physical contact must be reciprocal before rejoining.");
        var invalidate=InvalidateManagerLength;
        if(Peer(a,af) is null&&invalidate is null)
            throw new InvalidDataException("New physical contact requires the current manager length-cache receiver.");
        var reversed=headA==headB?other.Vehicles.ToArray():Array.Empty<TrainVehicle>();
        return ()=>
        {
            // Admitted explicit connected request. The broader original
            // receiver's permission/messages/repositioning remain unbound.
            if(Peer(a,af)==b)
                NativePhysicalConnection.Rejoin(a,b,af,bf,RawConnection(aCar),RawConnection(bCar));
            else
                NativePhysicalConnection.PublishContact(a,b,af,bf,1,RawConnection(aCar),RawConnection(bCar),
                    front=>Point(aCar,front),front=>Point(bCar,front),()=>invalidate!(bCar),()=>invalidate!(aCar));
            foreach(var car in reversed)SetOrientation(car,(byte)(ControlOrientation(car)^1));
        };
    }
}
