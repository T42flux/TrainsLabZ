using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainSim
{
    /// <summary>AVD-6 phase 1: contact-driven re-coupling speed. The driven train
    /// must be slower than this and the target consist stationary; the exact
    /// original threshold is not recovered (UNVERIFIED, documented in RECEIPT).</summary>
    public const float AutoCoupleSpeedMetresPerSecond = .5f;

    private const float AutoCoupleStationarySpeedMetresPerSecond = .01f;
    /// <summary>Near-stationary allowance for the target consist in contact re-coupling.</summary>
    private const float AutoCoupleTargetCreepMetresPerSecond = .2f;
    private const float AutoCoupleContactGapMetres = .5f;

    /// <summary>Bumped by every accepted split/merge so the window can disarm
    /// contact re-coupling after ANY membership change (including engine-level
    /// scenario calls that do not go through the marker tap).</summary>
    internal int MembershipGeneration { get; private set; }

    /// <summary>Split at a real coupling, preserving source vehicle identity,
    /// poses, and the driver's queue on the original leading portion.</summary>
    public bool TrySplit(Train train,int cut,out Train? detached,out string reason)
    {
        detached=null;
        if(!Trains.Contains(train)||train.Consumed||cut<=0||cut>=train.Vehicles.Count)
        {reason="Choose a coupling inside the selected train.";return false;}
        if(!float.IsFinite(train.Speed)||MathF.Abs(train.Speed)>.01f||train.ControlOwner!=TrainControlOwner.Manual)
        {reason="Stop the train and release script/AI control before uncoupling.";return false;}
        Action? publishPhysical=null;
        try{publishPhysical=PhysicalMembership?.PrepareSplit(train,cut);}
        catch(InvalidDataException ex){reason=ex.Message;return false;}
        // The original break wrapper clears demand before the physical split
        // receiver migrates controls. Copying demand first would retain stale
        // control state in the detached manager.
        publishPhysical?.Invoke();
        var tail=train.Vehicles.Skip(cut).ToList();
        train.Vehicles.RemoveRange(cut,tail.Count);
        detached=new Train(Network) {Name=tail[0].Name+" (detached)",ConsistIndex=Trains.Count,
            Vehicles=tail,BindProjectionError=train.BindProjectionError,BindReconstructionError=train.BindReconstructionError};
        detached.Physics.EngineControls.Restore(train.Physics.EngineControls.Capture());
        detached.RestoreSnapshot(train.Direction,0,0,false,true,false);
        if(train.Driver is { } driver && tail.Any(v=>v.SourceKey==driver.VehicleKey))
        {detached.Driver=driver;train.Driver=null;}
        train.RestoreSnapshot(train.Direction,0,train.Distance,false,true,false);
        Trains.Add(detached);
        PhysicalMembership?.PublishCurrentMembership();
        // Route the accepted uncoupling through the native receivers when the manager
        // membership owns this world. The legacy list edit above is retained until the
        // replacement path is complete; this makes the native effects follow it.
        if(ManagerMembership is { } membership)
        {
            try{membership.Sync(train);membership.Sync(detached);}
            catch(NotSupportedException ex){reason=ex.Message;return false;}
        }
        // Keep the installed native manager graph equal to the application roster. The
        // detached consist becomes a first-class native manager before the next frame
        // validates the world's manager order; otherwise the composed graph would report a
        // missing live manager and the native world would suspend (the pre-fix behaviour).
        if(NativeWorld is not null)
        {
            try
            {
                AddNativeTrainManager(detached);
                AfterNativeMembershipChange(train);
                AfterNativeMembershipChange(detached);
            }
            catch(Exception ex) when(ex is NotSupportedException or InvalidDataException
                or InvalidOperationException)
            {
                NativeWorldRefusal="Uncoupled manager could not be installed natively: "+ex.Message;
            }
        }
        reason=$"Uncoupled {tail.Count} vehicles behind {train.Vehicles[^1].Name}.";
        LiveVehicleContacts?.SuppressUntilSeparated(train.Vehicles[^1],tail[0]);
        MembershipGeneration++;
        return true;
    }
    public bool TryCouple(Train train,Train other,out string reason)
        =>TryCoupleCore(train,other,contactCouple:false,out reason);

    /// <summary>AVD-6 phase 1: merge when the driven train's coupler face has
    /// reached a stationary consist. The same decoded coupler-topology and contact
    /// test as <see cref="TryCouple"/> validates the pair; only the "both stopped"
    /// rule is relaxed for the driven train (below 0.5 m/s, snapped to zero by the
    /// merge) so driving back into the detached cars re-couples.</summary>
    internal bool TryCoupleAtContact(Train driven,Train other,out string reason)
        =>TryCoupleCore(driven,other,contactCouple:true,out reason);

    private bool TryCoupleCore(Train train,Train other,bool contactCouple,out string reason)
    {
        if(train==other||!Trains.Contains(train)||!Trains.Contains(other)||train.Consumed||other.Consumed||train.Vehicles.Count==0||other.Vehicles.Count==0)
        {reason="Choose two separate trains.";return false;}
        if(contactCouple)
        {
            // A detached consist can keep a few cm/s of creep from the physics
            // feed, and the phase-1 card only asks for a "near stationary" target.
            // The driven train must still be manual and below 0.5 m/s.
            if(MathF.Abs(train.Speed)>=AutoCoupleSpeedMetresPerSecond||
               MathF.Abs(other.Speed)>=AutoCoupleTargetCreepMetresPerSecond||
               train.ControlOwner!=TrainControlOwner.Manual)
            {reason=$"Contact coupling needs a slow manual driven train and a stationary consist (driven={train.Speed:F3} target={other.Speed:F3} owners={train.ControlOwner}/{other.ControlOwner}).";return false;}
        }
        else if(train.Speed>.01f||other.Speed>.01f||train.ControlOwner!=TrainControlOwner.Manual||other.ControlOwner!=TrainControlOwner.Manual)
        {reason="Both trains must be stopped with manual control.";return false;}
        if(train.Driver is not null&&other.Driver is not null)
        {reason="Unassign one driver before coupling two assigned trains.";return false;}
        // Test exact topological coupler positions, not just world proximity:
        // adjacent parallel lines must never be joined by this operation.
        if(!TryFindCouplerContact(train,other,out (bool HeadA,bool HeadB,float Gap) match))
        {reason="No matching couplers within the original contact gap on the same track.";return false;}
        Action? publishPhysical=null;
        try{publishPhysical=PhysicalMembership?.PrepareCouple(train,other,match.HeadA,match.HeadB);}
        catch(InvalidDataException ex){reason=ex.Message;return false;}
        if(match.HeadA==match.HeadB)
        {
            other.Vehicles.Reverse();
            foreach(var v in other.Vehicles){v.Pose.Dir=(sbyte)-v.Pose.Dir;v.Reversed=!v.Reversed;}
        }
        if(match.HeadA)train.Vehicles.InsertRange(0,other.Vehicles);else train.Vehicles.AddRange(other.Vehicles);
        train.Driver??=other.Driver;other.Driver=null;
        other.Vehicles.Clear();other.Consumed=true;other.RestoreSnapshot(other.Direction,0,other.Distance,false,true,true);
        train.RestoreSnapshot(train.Direction,0,train.Distance,false,true,false);
        publishPhysical?.Invoke();
        PhysicalMembership?.PublishCurrentMembership();
        if(ManagerMembership is { } membership)
        {
            // The consumed manager still owns its retained collection until
            // its remove receivers run. Retire those memberships before the
            // survivor publishes additions and aggregate state.
            try{membership.Sync(other);membership.Sync(train);}
            catch(NotSupportedException ex){reason=ex.Message;return false;}
        }
        // The installed native world follows the merge through its real membership owners:
        // the moved cars alias the survivor manager's shared controls, the survivor registry
        // covers them and the decoded follow-up member prefixes are rebuilt. Without this the
        // manager main would refuse the foreign cars and the native world would suspend.
        if(NativeWorld is not null)
        {
            try{AfterNativeMembershipChange(train);}
            catch(Exception ex) when(ex is NotSupportedException or InvalidDataException
                or InvalidOperationException)
            {
                NativeWorldRefusal="Coupled manager could not be re-pointed natively: "+ex.Message;
            }
        }
        reason=$"Coupled into {train.Name}: {train.Vehicles.Count} vehicles.";
        MembershipGeneration++;
        return true;
    }

    /// <summary>The decoded coupler-topology/contact search shared by TryCouple and
    /// the phase-1 contact re-couple: consist ends only, same track, outward normals
    /// facing (dot &lt; -0.95) and within the contact gap / retained contact.</summary>
    internal bool TryFindCouplerContact(Train train,Train other,
        out (bool HeadA,bool HeadB,float Gap) best)
    {
        (bool HeadA,bool HeadB,float Gap)? found=null;
        foreach(bool headA in new[]{true,false})foreach(bool headB in new[]{true,false})
        {
            var a=train.Vehicles[headA?0:^1];var b=other.Vehicles[headB?0:^1];
            var pa=Network.Advance(a.Pose,headA?-a.Length/2:a.Length/2);
            var pb=Network.Advance(b.Pose,headB?-b.Length/2:b.Length/2);
            float gap=(Network.PositionAt(pa)-Network.PositionAt(pb)).Length;
            if(gap>AutoCoupleContactGapMetres)continue;
            // Projection onto the other coupler's path rejects nearby rails.
            var ahead=Network.Advance(pa,headA?-.5f:.5f);
            var back=Network.Advance(pa,headA?.5f:-.5f);
            bool samePath=pa.Edge==pb.Edge||ahead.Edge==pb.Edge||back.Edge==pb.Edge;
            var outwardA=Network.DirectionAt(pa)*(headA?-1:1);
            var outwardB=Network.DirectionAt(pb)*(headB?-1:1);
            if(!samePath||Vector3.Dot(outwardA,outwardB)>-.95f)continue;
            var otherFront=Network.Advance(b.Pose,-b.Length/2);
            var otherRear=Network.Advance(b.Pose,b.Length/2);
            var contact=NativeContactGeometry.Evaluate(Network.PositionAt(a.Pose),Network.PositionAt(pa),
                Network.PositionAt(otherFront),Network.PositionAt(otherRear),a.Spec.MaxCouplerGap,b.Spec.MaxCouplerGap);
            if(!contact.CandidateRetained||contact.Separated||contact.Derail)continue;
            if(found is null||gap<found.Value.Gap)found=(headA,headB,gap);
        }
        best=found??default;
        return found is not null;
    }

    /// <summary>Nearest facing-coupler distance to any other live consist (same
    /// track and facing ends only); float.MaxValue when the train is alone. Used
    /// only to arm contact re-coupling after the driven train has driven clear.</summary>
    internal float NearestCouplerGap(Train train)
    {
        float best=float.MaxValue;
        if(!Trains.Contains(train)||train.Consumed||train.Vehicles.Count==0)return best;
        foreach(var other in Trains)
        {
            if(ReferenceEquals(other,train)||other.Consumed||other.Vehicles.Count==0)continue;
            best=MathF.Min(best,FacingCouplerGap(train,other));
        }
        return best;
    }

    /// <summary>Acceptance diagnostics: facing-coupler distance to every live consist.</summary>
    internal string DescribeCouplerGaps(Train train)
    {
        var sb=new System.Text.StringBuilder();
        foreach(var other in Trains)
        {
            if(ReferenceEquals(other,train)||other.Consumed||other.Vehicles.Count==0)continue;
            sb.Append($"[{other.Name} cars={other.Vehicles.Count} gap={FacingCouplerGap(train,other):F2}] ");
        }
        return sb.ToString();
    }

    private float FacingCouplerGap(Train train,Train other)
    {
        // Arming metric only: the nearest pair of facing coupler ends. The
        // coupling action itself still requires the strict same-track/contact
        // test in TryFindCouplerContact; here a cross-edge boundary must not
        // hide the real separation or a drive-away would never arm the feature.
        float best=float.MaxValue;
        foreach(bool headA in new[]{true,false})foreach(bool headB in new[]{true,false})
        {
            var a=train.Vehicles[headA?0:^1];var b=other.Vehicles[headB?0:^1];
            var pa=Network.Advance(a.Pose,headA?-a.Length/2:a.Length/2);
            var pb=Network.Advance(b.Pose,headB?-b.Length/2:b.Length/2);
            float gap=(Network.PositionAt(pa)-Network.PositionAt(pb)).Length;
            if(gap>=best||gap>200f)continue;
            var outwardA=Network.DirectionAt(pa)*(headA?-1:1);
            var outwardB=Network.DirectionAt(pb)*(headB?-1:1);
            if(Vector3.Dot(outwardA,outwardB)>-.95f)continue;
            best=gap;
        }
        return best;
    }

    /// <summary>AVD-6 phase 1 contact re-couple. Tries every other live consist with
    /// the contact-relaxed coupler merge; returns the merged consist and a
    /// history-ready reason. Only meaningful while the driven train is below
    /// <see cref="AutoCoupleSpeedMetresPerSecond"/>.</summary>
    internal bool TryAutoCouple(Train driven,out Train? coupled,out string reason)
    {
        if(LiveVehicleContacts is not null)
            return TryNativeRetainedCouple(driven,out coupled,out reason);
        coupled=null;reason="No stationary consist within the contact gap.";
        if(!Trains.Contains(driven)||driven.Consumed||driven.Vehicles.Count==0)return false;
        foreach(var other in Trains)
        {
            if(ReferenceEquals(other,driven)||other.Consumed||other.Vehicles.Count==0)continue;
            if(TryCoupleCore(driven,other,contactCouple:true,out reason))
            {coupled=other;return true;}
        }
        return false;
    }
}
