namespace TrainzLab.Engine;

/// <summary>The +0x408 connected-mode holder. Adding a member does not store the mode
/// at +0x408: 0x56f668 forms vehicle+0x408 as an address and calls a helper with
/// (that address, manager+0xd8). The helper reads its current value from +0xc, returns
/// without writing when it already equals the requested mode, and otherwise stores it.
/// The equality guard is reproduced here because a repeat add with an unchanged mode
/// must be a no-op, and a plain assignment would not be.</summary>
public sealed class NativeConnectedModeHolder
{
    public uint Mode { get; private set; }   // +0xc
    public bool Publish(uint requested)
    {
        if(Mode==requested)return false;
        Mode=requested;return true;
    }
}

/// <summary>Per-manager permission owner at manager+0x1bc dereferenced to +0xbc0.
/// The admission predicate is shared by add and remove and is deliberately not the
/// rebind receiver's guard, which reads car+0x2a4 instead.</summary>
public sealed class NativeManagerPermissionHolder
{
    public NativeManagerRebind.Permission? Owner { get; set; }
}

/// <summary>Retained native per-member state the membership lifecycle writes.
///
/// These fields have no existing owner in the port. They are modelled explicitly
/// rather than folded into an unrelated field: native +0x408 is a mode holder whose
/// value lives at +0xc, +0x40c is the manager link whose +8 word is cleared on removal
/// and whose +0xc byte the insertion reads, and +0xc24 is the specification frame
/// whose +0x2cc byte decides whether a member counts. Whether each one should
/// ultimately alias a loaded specification owner is a separate question; until it
/// does, the stores are performed against this storage instead of being skipped.</summary>
public sealed class NativeMemberNativeState
{
    public NativeConnectedModeHolder ConnectedMode { get; } = new();   // +0x408
    public NativeMemberManagerLink ManagerLink { get; } = new();       // +0x40c
    public NativeSpecificationFrame Specification { get; } = new();    // +0xc24
}

/// <summary>Per-manager membership store and the lifecycle receivers that operate on
/// it, built from actual owners.
///
/// The manager is the live Train: its recovered state is
/// train.Physics.EngineControls.Graph.State and its members are train.Vehicles, both
/// of which already exist at run time. Endpoints come from the persistent per-car
/// control owners, whose Front/Rear are the native +0x488 and +0x4b8 peers.
///
/// Services with no producer yet are NOT supplied as empty callbacks. They throw when
/// used, so an unbound notification surfaces as a failure instead of a silent success.
/// The list is named on the class so the remaining work is explicit.</summary>
public sealed class NativeManagerMembershipOwner
{
    public required Train Manager { get; init; }
    public required NativeManagerMembers<TrainVehicle> Members { get; init; }
    public required NativeManagerPermissionHolder Permission { get; init; }
    public required NativeManagerLifecycle<TrainVehicle,Train>.Services Lifecycle { get; init; }
    /// <summary>manager+0xf0 cursor.</summary>
    public required NativeMemberCursor<TrainVehicle> CursorFirst { get; init; }
    /// <summary>manager+0x124 cursor.</summary>
    public required NativeMemberCursor<TrainVehicle> CursorSecond { get; init; }
    /// <summary>manager+0x218 secondary registration collection.</summary>
    public required NativeSecondaryRegistry Secondary { get; init; }
    /// <summary>manager+0x124 anchor used by the split walk.</summary>
    public TrainVehicle? Anchor { get; set; }
}

public sealed class NativeManagerMembershipBinding
{
    private readonly Dictionary<Train,NativeManagerMembershipOwner> owners;
    private readonly Dictionary<TrainVehicle,NativeMemberNativeState> memberState;
    private readonly Dictionary<NativeVehicleControlOwner,TrainVehicle> byControl;
    private readonly IReadOnlyDictionary<TrainVehicle,NativeVehicleControlOwner> byCar;
    private readonly Func<uint> frameWord;
    private readonly Dictionary<TrainVehicle,Train> currentManagers931=new();
    private long indexedMembers931=-1,indexedOwners931=-1,ownersVersion931;

    public IReadOnlyDictionary<Train,NativeManagerMembershipOwner> Owners => owners;
    internal Train? FindCurrentManager83(TrainVehicle car)
    {
        long version=NativeManagerMembers<TrainVehicle>.MutationVersion931;
        if(indexedMembers931!=version||indexedOwners931!=ownersVersion931)
        {
            currentManagers931.Clear();
            // Retain the old dictionary-owner first-match precedence even
            // during the synchronous intermediate states of a rebind.
            foreach(var owner in owners.Values)
                foreach(var member in owner.Members.Ordered)
                    currentManagers931.TryAdd(member,owner.Manager);
            indexedMembers931=version;indexedOwners931=ownersVersion931;
        }
        return currentManagers931.GetValueOrDefault(car);
    }
    public IReadOnlyDictionary<TrainVehicle,NativeMemberNativeState> MemberState => memberState;
    /// <summary>Called after the lifecycle receiver adds a car to a manager through
    /// <see cref="Sync"/> (the application coupling/uncoupling reconciliation). The native
    /// control tick reads its OWNING manager's shared controls, so a car moved into another
    /// manager must be re-pointed at that manager's graph; the composition supplies the
    /// receiver that owns the per-car production record. Null until the native world is
    /// composed (the initial manager construction does not need it).</summary>
    public Action<TrainVehicle,Train>? MemberAdded { get; set; }

    internal NativeManagerMembershipBinding(TrainSim world,NativeAuthoredControlBinding controls,Func<uint> frameWord)
    {
        ArgumentNullException.ThrowIfNull(frameWord);
        this.frameWord=frameWord;
        var live=world.Trains.ToArray();
        // Route-only QuickDrive legitimately starts with no managers. Still bind
        // the real empty orientation/control dictionaries: the first later append
        // publishes into these same owners through the existing transaction.
        if(live.Length==0&&controls.Owners.Count!=0)
            throw new InvalidDataException("Empty membership has foreign control owners.");
        byCar=controls.Owners;
        byControl=byCar.ToDictionary(p=>p.Value,p=>p.Key);
        if(byControl.Count!=byCar.Count)
            throw new InvalidDataException("Control owners must map one-to-one to members.");
        memberState=new Dictionary<TrainVehicle,NativeMemberNativeState>();
        owners=new Dictionary<Train,NativeManagerMembershipOwner>();

        foreach(var train in live)
        foreach(var car in train.Vehicles)
            memberState[car]=new NativeMemberNativeState();
        (world.PhysicalMembership??throw new InvalidOperationException("Missing physical orientation owner."))
            .BindManagerOrientationLinks(memberState);

        foreach(var train in live){owners.Add(train,CreateOwner(train));ownersVersion931++;}
    }

    internal NativeQuickDriveAdmissionStep PrepareQuickDriveAppend(NativeQuickDrivePlacementPlan plan,
        IReadOnlyDictionary<TrainVehicle,NativeVehicleControlOwner> controls)
    {
        if(owners.ContainsKey(plan.Train)||controls.Count!=plan.Train.Vehicles.Count||
            !controls.Keys.ToHashSet().SetEquals(plan.Train.Vehicles)||
            controls.Any(p=>memberState.ContainsKey(p.Key)||byControl.ContainsKey(p.Value)))
            throw new InvalidDataException("New manager members duplicate existing membership/control owners.");
        var rows=controls.ToDictionary(p=>p.Key,p=>new NativeMemberNativeState());
        foreach(var row in rows)
        {
            row.Value.ManagerLink.ByteC=plan.ControlOrientation[row.Key];
            row.Value.Specification.Value2d0=row.Key.Spec.MassKg;
            row.Value.Specification.Byte2cc=row.Key.Spec.DccDisabledByte;
        }
        return new(()=>
        {
            foreach(var row in rows){memberState.Add(row.Key,row.Value);byControl.Add(controls[row.Key],row.Key);}
        },()=>
        {
            if(owners.Remove(plan.Train))ownersVersion931++;
            foreach(var row in rows){memberState.Remove(row.Key);byControl.Remove(controls[row.Key]);}
        });
    }

    // A synchronous membership transaction restores retained owners without replaying
    // lifecycle notifications or allocating replacement member state.
    internal Action CaptureTransaction()
    {
        var savedOwners=owners.ToArray();
        var undo=new List<Action>();
        foreach(var owner in owners.Values)
        {
            var order=owner.Members.Ordered.ToArray();
            var cleared=owner.Members.ClearedMember;
            var anchor=owner.Anchor;
            var first=(owner.CursorFirst.Current,owner.CursorFirst.Exhausted);
            var second=(owner.CursorSecond.Current,owner.CursorSecond.Exhausted);
            undo.Add(()=>
            {
                owner.Members.Clear();
                foreach(var car in order)owner.Members.Insert(car,_=>null,_=>0);
                owner.Members.ClearedMember=cleared;owner.Anchor=anchor;
                owner.CursorFirst.Restore(first.Current,first.Exhausted);
                owner.CursorSecond.Restore(second.Current,second.Exhausted);
            });
        }
        foreach(var state in memberState.Values)
        {
            var mode=state.ConnectedMode.Mode;var link=state.ManagerLink.Word8;
            var direction=state.ManagerLink.ByteC;
            var spec=(state.Specification.Word34,state.Specification.Byte2a4,
                state.Specification.Byte2cc,state.Specification.Value2d0);
            undo.Add(()=>
            {
                state.ConnectedMode.Publish(mode);
                if(link==0)state.ManagerLink.Clear();else state.ManagerLink.Bind(link);
                state.ManagerLink.ByteC=direction;
                state.Specification.Word34=spec.Word34;
                state.Specification.Byte2a4=spec.Byte2a4;
                state.Specification.Byte2cc=spec.Byte2cc;
                state.Specification.Value2d0=spec.Value2d0;
            });
        }
        return ()=>
        {
            owners.Clear();foreach(var row in savedOwners)owners.Add(row.Key,row.Value);
            ownersVersion931++;
            foreach(var restore in undo)restore();
        };
    }

    private NativeManagerMembershipOwner CreateOwner(Train train)
    {
        {
            var state=train.Physics.EngineControls.Graph.State;
            var members=new NativeManagerMembers<TrainVehicle>();
            // The collection is built by inserting the consist in order. That is a PORT
            // CONSTRUCTION CHOICE, not a fact recovered from the binary: the native
            // collection's order results from the actual coupling history. Whether this
            // initial order should match train.Vehicles at all is an open question, which
            // is why the host reports sameOrder rather than requiring it.
            // Populate through the lifecycle below, rather than filling only
            // the container and leaving the shared declared count at zero.
            var permission=new NativeManagerPermissionHolder();
            var cursorFirst=new NativeMemberCursor<TrainVehicle>();
            var cursorSecond=new NativeMemberCursor<TrainVehicle>();
            var secondary=new NativeSecondaryRegistry();
            var owner=new NativeManagerMembershipOwner
            {
                Manager=train,Members=members,Permission=permission,
                CursorFirst=cursorFirst,CursorSecond=cursorSecond,Secondary=secondary,
                Lifecycle=new NativeManagerLifecycle<TrainVehicle,Train>.Services
                {
                    Members=members,State=state,Permission=_=>permission.Owner,
                    Specification=car=>memberState[car].Specification,
                    ManagerLink=car=>memberState[car].ManagerLink,
            ManagerIdentity=manager=>manager.NativeIdentity,
                    SetConnectedMode=(car,mode)=>memberState[car].ConnectedMode.Publish(mode),
                    FrontEndpoint=Front,RearEndpoint=Rear,
                    Mode=manager=>manager.Physics.EngineControls.Graph.State.Mode,
                    AdvanceCursorFirst=(car,_)=>cursorFirst.AdvancePast(car,members.Ordered),
                    AdvanceCursorSecond=(car,_)=>cursorSecond.AdvancePast(car,members.Ordered),
                    MemberValue=car=>NativeManagerAggregate.MemberMaximumSpeed(
                        car.Spec.Engine,train.MaxSpeedMps),   // loaded MaxSpeedMps (+0x174)
                    RecomputeAggregate=target=>NativeManagerAggregate.Recompute(
                        target.Physics.EngineControls.Graph.State,members.Ordered,FrameWord(),
                        c=>memberState[c].Specification,car=>NativeManagerAggregate.MemberMaximumSpeed(
                            car.Spec.Engine,train.MaxSpeedMps)),
                    ValidateMemberOrientation=target=>NativeManagerAggregate.OrientationAgrees(
                        members.Ordered,c=>memberState[c].Specification,
                        c=>memberState[c].ManagerLink),
                    SecondaryOwners=()=>secondary.Entries,
                    UnregisterFromSecondary=(entry,manager)=>entry.Unregister(manager),
                    ClearSecondary=secondary.Clear,
                    FrameWord=FrameWord,
                },
            };
            foreach(var car in train.Vehicles)
                if(!NativeManagerLifecycle<TrainVehicle,Train>.Add(train,car,null,owner.Lifecycle))
                    throw new InvalidDataException("Initial manager membership was refused.");
            // A manager attached AFTER composition (a legacy uncouple's detached consist)
            // starts with its cars already in the collection, so the reconciliation's add
            // loop would never fire for them. Publish the same move notification the Sync
            // path publishes; during the initial binding construction this is a no-op
            // (MemberAdded is not bound until the composition has built the per-car owners).
            if(MemberAdded is { } attached)
                foreach(var car in train.Vehicles)attached(car,train);
            return owner;
        }
    }

    /// <summary>Give a newly created manager its own membership owner. A split creates
    /// a detached Train that did not exist when the binding was made; its vehicles are
    /// a subset of the bound control owners, so no new control state is invented.</summary>
    public NativeManagerMembershipOwner Attach(Train manager)
    {
        if(owners.TryGetValue(manager,out var existing))return existing;
        foreach(var car in manager.Vehicles)
            if(!byCar.ContainsKey(car))
                throw new InvalidDataException("A new manager's member has no bound control owner.");
        var owner=CreateOwner(manager);
        owners.Add(manager,owner);
        ownersVersion931++;
        return owner;
    }

    /// <summary>Reconcile a manager's member collection with the application's current
    /// vehicle list using the real native receivers, so the counted-member rules, the
    /// retained cursors, the manager link and the aggregate all follow a coupling or
    /// uncoupling instead of the collection silently drifting from the consist.
    ///
    /// A removal that empties the manager now completes: the +0x218 walk is implemented
    /// over the modelled collection. No live owner registers into that collection yet,
    /// so an empty one is the ordinary case; when a producer registers, the erase and
    /// clear already run.</summary>
    public void Sync(Train manager)
    {
        var owner=Attach(manager);
        var services=owner.Lifecycle;
        var live=manager.Vehicles;
        var removing=owner.Members.Ordered.Where(c=>!live.Contains(c)).ToArray();
        var adding=live.Where(c=>!owner.Members.Contains(c)).ToArray();
        foreach(var car in removing)
            NativeManagerLifecycle<TrainVehicle,Train>.Remove(manager,car,null,services);
        foreach(var car in adding)
        {
            if(NativeManagerLifecycle<TrainVehicle,Train>.Add(manager,car,null,services))
                MemberAdded?.Invoke(car,manager);
        }
    }

    private TrainVehicle? Front(TrainVehicle car)=>Peer(car,front:true);
    private TrainVehicle? Rear(TrainVehicle car)=>Peer(car,front:false);
    private TrainVehicle? Peer(TrainVehicle car,bool front)
    {
        var peer=front?Control(car).Front:Control(car).Rear;
        if(peer is null)return null;
        return byControl.TryGetValue(peer,out var other)?other:null;
    }
    private NativeVehicleControlOwner Control(TrainVehicle car)
        =>byCar.TryGetValue(car,out var owner)
            ? owner
            : throw new InvalidDataException("Member has no bound control owner.");

    /// <summary>The process-global word stored into the specification frame's +0x34.
    /// The original reads it through a data slot. The owning producer must be
    /// supplied and reloaded; there is no implicit fixed-zero gameplay value.</summary>
    private uint FrameWord()=>frameWord();

    private static Action<TVehicle,TManager> Unbound<TVehicle,TManager>(string what)
        where TVehicle:class where TManager:class
        =>(_,_)=>throw new NotSupportedException(
            "Unbound membership receiver: "+what+". Supply an actual owner before enabling.");

    private static Action<TManager> UnboundManager<TManager>(string what) where TManager:class
        =>_=>throw new NotSupportedException(
            "Unbound membership receiver: "+what+". Supply an actual owner before enabling.");

    private static Func<IEnumerable<TVehicle>> UnboundSecondary<TVehicle>(string what)
        where TVehicle:class
        =>()=>throw new NotSupportedException(
            "Unbound membership receiver: "+what+". Supply an actual owner before enabling.");

    private static Action UnboundAction(string what)
        =>()=>throw new NotSupportedException(
            "Unbound membership receiver: "+what+". Supply an actual owner before enabling.");

    private static Action<TVehicle> UnboundVehicle<TVehicle>(string what) where TVehicle:class
        =>_=>throw new NotSupportedException(
            "Unbound membership receiver: "+what+". Supply an actual owner before enabling.");
}

public sealed partial class TrainSim
{
    public NativeManagerMembershipBinding? ManagerMembership { get; private set; }

    public NativeManagerMembershipBinding BindNativeManagerMembership(Func<uint> frameWord)
    {
        if(ManagerMembership is not null)
            throw new InvalidOperationException("Retain current manager membership; do not bind replacement owners.");
        var controls=AuthoredControls
            ??throw new InvalidOperationException("Bind authored control owners before manager membership.");
        var binding=new NativeManagerMembershipBinding(this,controls,frameWord);
        ManagerMembership=binding;return binding;
    }
}
