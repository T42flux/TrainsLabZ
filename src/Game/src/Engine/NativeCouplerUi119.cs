using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Source oCoupling554170/5542e0/554f94 and permission51f720.
/// No speed, selected consist, driver portrait or distance gate belongs here.</summary>
public static class NativeCouplerUi119
{
    public const float QuadSide=2,HeightAboveAttachment=1,InitialActionTime=-100;
    public const int ConstructorMask=3;
    public static bool ModeAllows(uint mode,byte automaticActive)
        =>mode==1||mode==3&&automaticActive==0; //5658c8(manager,false)
    public static bool SourcePermission(int end,bool hasPeer,bool connected,int couplingMask,int decouplingMask,
        bool ownLive,bool peerLive,bool ownNonempty,bool peerNonempty,
        uint ownMode,byte ownAutomatic,uint peerMode,byte peerAutomatic,bool editor=false)
    {
        if(editor)return true;
        if(end is not(1 or 2)||!hasPeer||!(ownLive||peerLive)||
            ownNonempty&&!ownLive||peerNonempty&&!peerLive||
            !ModeAllows(ownMode,ownAutomatic)||!ModeAllows(peerMode,peerAutomatic))return false;
        return ((connected?decouplingMask:couplingMask)&(end==1?1:2))!=0;
    }
    public static bool SceneEnd(bool hasPeer,int end,byte direction,bool firstMember)
        =>hasPeer&&(end==(direction==0?2:1)||firstMember);
    public static float Opacity(float value,float now,float lastAction,float dt,bool decoupleMode,bool allowed)
        =>lastAction>now-.25f?MathF.Min(value+dt*3,allowed?1:.8f):
            MathF.Max(value-dt*3,decoupleMode?.6f:0);
}

/// <summary>Source554474 distinguishes an admitted endpoint invocation from
/// its inner native mutation result. Refusals produce error2, hidden/stale
/// receivers are silent; only admitted invocations update the action time.</summary>
public readonly record struct NativeCouplerUiFeedback119(bool Invoked,bool ErrorSound);

public sealed record NativeCouplerSceneEnd119(TrainVehicle Vehicle,TrainVehicle Peer,int End,
    bool Connected,bool Allowed);

public sealed partial class TrainSim
{
    internal bool TryCurrentNativeCouplerVehicle119(string sourceKey,out TrainVehicle car,out object manager)
        =>TryCurrentNativeCouplerVehicleCore119(sourceKey,out car,out manager,null);
    private bool TryCurrentNativeCouplerVehicleCore119(string sourceKey,out TrainVehicle car,out object manager,
        Func<IReadOnlyList<NativeProductionWorld.Manager>>? managerQuery)
    {
        var found=NativeWorld?.MovementWorldOrder.SingleOrDefault(c=>c.SourceKey==sourceKey);
        car=found!;manager=found is null?null!:ManagerOfCar(found)!;
        // The original setter/scene receiver is a current native actor. The
        // QuickDrive editing resolver additionally rejects MotionBlockerWord;
        // neither522b90/522bfc nor554170 reads that editing gate.
        if(found is null||manager is null||NativeWorld is null)return false;
        object currentManager=manager;
        return (managerQuery?.Invoke()??NativeWorld.Managers).Any(m=>ReferenceEquals(m.Key,currentManager)&&m.Members.Contains(found));
    }
    // A retained contact is not proof that its actor/manager is still published.
    // Resolve by current object ownership, not an identity that a retired manager
    // or an old-world callback happened to retain. Duplicate owners still diagnose.
    internal bool TryCurrentNativeCouplerManager119(TrainVehicle car,out NativeProductionWorld.Manager manager)
        =>TryCurrentNativeCouplerManagerCore119(car,out manager,null);
    private bool TryCurrentNativeCouplerManagerCore119(TrainVehicle car,out NativeProductionWorld.Manager manager,
        Func<IReadOnlyList<NativeProductionWorld.Manager>>? managerQuery)
    {
        manager=null!;
        if(!TryCurrentNativeCouplerVehicleCore119(car.SourceKey,out var current,out var key,managerQuery)||
            !ReferenceEquals(current,car))return false;
        manager=(managerQuery?.Invoke()??NativeWorld!.Managers).Single(m=>ReferenceEquals(m.Key,key)&&m.Members.Contains(car));
        return true;
    }
    public bool SetNativeVehicleCouplerMask119(TrainVehicle car,int mask,bool decoupling)
    {
        if(!TryCurrentNativeCouplerVehicle119(car.SourceKey,out var current,out _)||!ReferenceEquals(current,car))
            throw new InvalidDataException("Coupler mask has no current original vehicle receiver.");
        var permission=VehiclePermission(car);if(permission.Active&&!permission.Authorised)return false;
        var state=car.Dynamics??throw new InvalidOperationException("The source vehicle has no retained physics fields.");
        if(decoupling)state.DecouplerCapabilities=mask;else state.CouplerCapabilities=mask;
        return true;
    }
    public bool SetNativeTrainCouplerMask119(uint identity,int mask,bool decoupling)
    {
        var manager=ResolveNativePriorityManager(identity);var permission=TrainPriorityPermission(manager);
        if(permission.Active&&!permission.Authorised)return false;
        //56a93c/56a9d4 gates the manager once, then directly stores every CURRENT
        // member. Do not add the per-car wrapper's independent permission gate.
        foreach(var car in manager.Members)
        {
            var state=car.Dynamics??throw new InvalidOperationException("The source train member has no retained physics fields.");
            if(decoupling)state.DecouplerCapabilities=mask;else state.CouplerCapabilities=mask;
        }
        return true;
    }
    public void ShowNativeTrainInConsistMenu119(uint identity,bool shown)
        =>ResolveNativePriorityManager(identity).ManagerGraph.State.ShowInConsistMenu=(byte)(shown?1:0);

    public bool NativeCouplerUiPermission119(TrainVehicle car,TrainVehicle peer,int end)
        =>NativeCouplerUiPermissionCore119(car,peer,end,null);
    private bool NativeCouplerUiPermissionCore119(TrainVehicle car,TrainVehicle peer,int end,
        Func<IReadOnlyList<NativeProductionWorld.Manager>>? managerQuery,
        Func<TrainVehicle,NativeProductionWorld.Manager?>? sceneManager=null)
    {
        NativeProductionWorld.Manager a,b;
        if(sceneManager is null)
        {
            if(!TryCurrentNativeCouplerManagerCore119(car,out a,managerQuery)||
                !TryCurrentNativeCouplerManagerCore119(peer,out b,managerQuery))return false;
        }
        else
        {
            var ownManager=sceneManager(car);if(ownManager is null)return false;
            var peerManager=sceneManager(peer);if(peerManager is null)return false;
            a=ownManager;b=peerManager;
        }
        var own=DriverOwnerFor(a.Key);var other=DriverOwnerFor(b.Key);
        var state=car.Dynamics??throw new InvalidOperationException("The native coupler masks have no physics owner.");
        var motion=car.SourceGeometry?.Motion??throw new InvalidOperationException("The native coupler has no motion owner.");
        var sa=a.ManagerGraph.State;var sb=b.ManagerGraph.State;
        return NativeCouplerUi119.SourcePermission(end,true,end==1?motion.FrontConnected:motion.RearConnected,
            state.CouplerCapabilities,state.DecouplerCapabilities,own.IsLive(),other.IsLive(),
            own.ObservedOwner is{References:>0},other.ObservedOwner is{References:>0},
            sa.ControlType,sa.ForceEnabled,sb.ControlType,sb.ForceEnabled);
    }

    public IReadOnlyList<NativeCouplerSceneEnd119> NativeCouplerScene119()
    {
        if(NativeWorld is null||PhysicalMembership is null)return [];
        var rows=new List<NativeCouplerSceneEnd119>();
        // This synchronous scene query has no input/script callbacks or native
        // steps. Admit the current roster lazily at the original first lookup,
        // then reuse only that operation's validated manager order. Live member,
        // driver-reference and permission reads still execute for every end.
        IReadOnlyList<NativeProductionWorld.Manager>? managers=null;
        Func<IReadOnlyList<NativeProductionWorld.Manager>> managerQuery=()=>managers??=NativeWorld.Managers;
        // All indices die on return. Counts retain Single/SingleOrDefault's lazy
        // duplicate diagnostics; no invalid unused identity is admitted or thrown.
        bool customMembers=false;
        Dictionary<string,(TrainVehicle Car,int Count)>? bySource=null;
        var currentKeys=new Dictionary<TrainVehicle,object?>(ReferenceEqualityComparer.Instance);
        Dictionary<object,(NativeProductionWorld.Manager First,List<NativeProductionWorld.Manager>? More)>? byKey=null;
        Dictionary<uint,(NativeProductionWorld.Manager First,int Count)>? byIdentity=null;
        var plainMembers=new Dictionary<NativeProductionWorld.Manager,HashSet<TrainVehicle>>();
        object? CurrentKey(TrainVehicle car)
        {
            if(currentKeys.TryGetValue(car,out var key))return key;
            key=ManagerOfCar(car);currentKeys.Add(car,key);return key;
        }
        void IndexManagers()
        {
            if(byKey is not null)return;
            byKey=new(ReferenceEqualityComparer.Instance);byIdentity=new();
            foreach(var manager in managerQuery())
            {
                if(!byKey.TryGetValue(manager.Key,out var keys))byKey.Add(manager.Key,(manager,null));
                else
                {
                    var rest=keys.More??new List<NativeProductionWorld.Manager>();
                    rest.Add(manager);byKey[manager.Key]=(keys.First,rest);
                }
                customMembers|=manager.MembersOverride is not null;
                uint id=manager.Clone?.ManagerIdentity??manager.Train.NativeIdentity;
                if(!byIdentity.TryGetValue(id,out var ids))byIdentity.Add(id,(manager,1));
                else byIdentity[id]=(ids.First,ids.Count+1);
            }
        }
        bool Contains(NativeProductionWorld.Manager manager,TrainVehicle car)
        {
            // Unknown/custom getters keep their original per-query effects and
            // short circuit order. Only concrete Train.Vehicles is indexed.
            if(manager.MembersOverride is not null)return manager.Members.Contains(car);
            if(!plainMembers.TryGetValue(manager,out var members))
                plainMembers.Add(manager,members=new(manager.Train.Vehicles));
            return members.Contains(car);
        }
        bool CurrentVehicle(string sourceKey,out TrainVehicle current,out object key)
        {
            if(customMembers)return TryCurrentNativeCouplerVehicleCore119(sourceKey,out current,out key,managerQuery);
            if(bySource is null)
            {
                IReadOnlyList<TrainVehicle> order=NativeWorld!.MovementWorldOrder;
                // Only known concrete owners: never query a custom Count getter.
                int capacity=order is TrainVehicle[] array?array.Length:
                    order is List<TrainVehicle> list?list.Count:0;
                bySource=new(capacity,StringComparer.Ordinal);
                currentKeys.EnsureCapacity(capacity);
                foreach(var vehicle in order)
                {
                    if(bySource.TryGetValue(vehicle.SourceKey,out var old))
                        bySource[vehicle.SourceKey]=(old.Car,old.Count+1);
                    else bySource.Add(vehicle.SourceKey,(vehicle,1));
                }
            }
            current=null!;key=null!;
            if(!bySource.TryGetValue(sourceKey,out var entry))return false;
            if(entry.Count!=1)throw new InvalidOperationException("Sequence contains more than one matching element");
            current=entry.Car;key=CurrentKey(current)!;
            if(key is null||NativeWorld is null)return false;
            IndexManagers();
            if(customMembers)
            {
                object currentKey=key;var found=current;
                return managerQuery().Any(m=>ReferenceEquals(m.Key,currentKey)&&m.Members.Contains(found));
            }
            if(!byKey!.TryGetValue(key,out var candidates))return false;
            if(Contains(candidates.First,current))return true;
            if(candidates.More is not null)
                foreach(var manager in candidates.More)if(Contains(manager,current))return true;
            return false;
        }
        NativeProductionWorld.Manager? CurrentManager(TrainVehicle car)
        {
            if(customMembers)return TryCurrentNativeCouplerManagerCore119(car,out var fallback,managerQuery)?fallback:null;
            if(!CurrentVehicle(car.SourceKey,out var current,out var key)||!ReferenceEquals(current,car))return null;
            var candidates=byKey![key];
            NativeProductionWorld.Manager? found=Contains(candidates.First,car)?candidates.First:null;
            if(candidates.More is not null)
                foreach(var manager in candidates.More)
                {
                    if(!Contains(manager,car))continue;
                    if(found is not null)throw new InvalidOperationException("Sequence contains more than one matching element");
                    found=manager;
                }
            return found??throw new InvalidOperationException("Sequence contains no matching element");
        }
        NativeProductionWorld.Manager ResolveSceneManager(uint identity)
        {
            if(identity==0||NativeWorld is null)throw new InvalidDataException("Train priority has no installed native manager.");
            IndexManagers();
            if(customMembers)
            {
                var live=managerQuery().Where(m=>(m.Clone?.ManagerIdentity??m.Train.NativeIdentity)==identity).ToArray();
                if(live.Length!=1)throw new InvalidDataException("Train priority receiver is not one current canonical native manager.");
                return live[0];
            }
            if(!byIdentity!.TryGetValue(identity,out var matches)||matches.Count!=1)
                throw new InvalidDataException("Train priority receiver is not one current canonical native manager.");
            return matches.First;
        }
        Func<TrainVehicle,NativeProductionWorld.Manager?>? sceneManager=null;
        foreach(var car in NativeWorld.MovementWorldOrder)
        {
            if(!CurrentVehicle(car.SourceKey,out var current,out var key)||!ReferenceEquals(current,car))continue;
            var owner=ResolveSceneManager(customMembers?NativeManagerIdentityOf(car):key switch
            {NativeManagerClone clone=>clone.ManagerIdentity,Train train=>train.NativeIdentity,_=>0u});
            var source=car.SourceGeometry!;var motion=source.Motion;
            foreach(int end in new[]{1,2})
            {
                var physical=end==1?motion.Front:motion.Rear;
                if(!NativeCouplerUi119.SceneEnd(physical is not null,end,PhysicalMembership.ControlOrientation(car),
                    owner.Members.Count>0&&ReferenceEquals(owner.Members[0],car)))continue;
                if(!TryCarOfMotion(physical!,out var peer))continue;
                rows.Add(new(car,peer,end,end==1?motion.FrontConnected:motion.RearConnected,
                    NativeCouplerUiPermissionCore119(car,peer,end,managerQuery,sceneManager??=CurrentManager)));
            }
        }
        return rows;
    }

    public bool TryNativeCouplerUiAction119(TrainVehicle car,TrainVehicle expectedPeer,int end,
        bool expectedConnected,out string detail)
        =>TryNativeCouplerUiAction119(car,expectedPeer,end,expectedConnected,out detail,out _);

    public bool TryNativeCouplerUiAction119(TrainVehicle car,TrainVehicle expectedPeer,int end,
        bool expectedConnected,out string detail,out NativeCouplerUiFeedback119 feedback)
    {
        feedback=default;detail="The original coupling changed before the tap.";
        if(end is not(1 or 2)||!TryCurrentNativeCouplerVehicle119(car.SourceKey,out var current,out var manager)||
            !ReferenceEquals(current,car)||car.SourceGeometry?.Motion is not{}motion)return false;
        var owner=ResolveNativePriorityManager(NativeManagerIdentityOf(car));
        //5544ac returns before peer/permission lookup, error sound or timestamp.
        if(owner.ManagerGraph.State.ShowInConsistMenu==0)
        {detail="The source train is hidden from consist-menu actions.";return false;}
        var physical=end==1?motion.Front:motion.Rear;
        bool connected=end==1?motion.FrontConnected:motion.RearConnected;
        if(physical is null){feedback=new(false,true);return false;}
        if(!TryCarOfMotion(physical,out var peer)||!ReferenceEquals(peer,expectedPeer)||connected!=expectedConnected)return false;
        if(!TryCurrentNativeCouplerManager119(peer,out _)||peer.SourceGeometry?.Motion is not{}peerMotion)
        {detail="The retained coupling peer no longer has a current native manager.";return false;}
        bool peerFront=ReferenceEquals(peerMotion.Front,motion),peerRear=ReferenceEquals(peerMotion.Rear,motion);
        if(peerFront==peerRear||(peerFront?peerMotion.FrontConnected:peerMotion.RearConnected)!=connected)
        {detail="The retained coupling is no longer a reciprocal native endpoint.";return false;}
        if(!NativeCouplerUiPermission119(car,peer,end))
        {feedback=new(false,true);detail="The original coupling masks, mode or current client owner refuse this action.";return false;}
        //5545b4 timestamps an admitted invocation after the void native
        // endpoint, even if its independent client permission silently no-ops.
        feedback=new(true,false);
        if(!connected)return TryNativeCoupleEnd(car,end,out detail);
        Train helper=manager is Train train?train:((NativeManagerClone)manager).Source;
        bool changed=ApplyCouplerBreak(helper,car,peer,end)==NativeCouplerBreak.Result.Cleared;
        if(changed)
        {
            FlushDeferredSplits();
            MembershipGeneration++;
            // Original 0x5437ec reads the peer's new manager first, then the selected member's.
            DriverMessageEvents.PostLocalDecouple(NativeManagerIdentityOf(peer), NativeManagerIdentityOf(car));
        }
        // fix10: a split pair that is still touching must not auto-couple again until it has been driven 1 m apart
        // (the original contact owner's existing-peer branch); the legacy split already did this, the native paths did not.
        if(changed)LiveVehicleContacts?.SuppressUntilSeparated(car,peer);
        //55468c..5546c0 re-resolves the peer's current manager after the split
        // and invokes568b70(manager,1). This is the real existing member stop
        // request publisher, not a brake/momentum approximation.
        DirectDriverHandBrake83(NativeManagerIdentityOf(peer),true);
        detail=changed?"The original physical coupling was disconnected.":"The original native coupling permission refused the split.";
        return changed;
    }
}
