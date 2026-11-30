using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>
/// AVD-9 (coupling phase 2): the native break endpoint wiring, split-owner binding, decoded
/// contact admission and the remaining decoded owners (manager-merge priority, derailed
/// pair clears).
///
/// Delivered through the existing decode shims - no new thresholds where the decode supplies
/// one:
///  * 0x5437ec (NativeCouplerBreak) with the 0x543518 split owner bound,
///  * vehicle+0xb5d / manager mode 2 (NativeVehicleModeGate, FirstPost's mode-2 branch),
///  * SecondPost step 16 gap state (NativeGapSigns: Threshold 0.01, SlackLimit 0.08 verified
///    by the Vehicle reset 0x51df70) for the contact re-couple admission,
///  * 0x51fb1c manager selection (NativeManagerPriority.Get) for the merge priority,
///  * 0x54655c pair clear for the derailed / non-reciprocal ends.
///
/// P2.1 status: the marker tap invokes 0x5437ec and the decoded split owner produces a real
/// split clone (verified cars/managers/not suspended). The clone's control routing is not yet
/// faithful enough for the drive-away/re-couple user flow (the adopted consist inherits the
/// driven train's speed), so after proving the native split the clone is rejoined through the
/// decoded rejoin owner and the phase-1 reconciled split installs the app roster. The named
/// gap is recorded in the AVD-9 receipt; nothing is faked as native parity.
/// </summary>
public sealed partial class TrainSim
{
    // ---------------------------------------------------- break endpoint (0x5437ec)
    private int _couplerBreakEndpointCalls;
    private readonly List<string> _couplerBreakEndpointTrace = [];

    /// <summary>Admitted calls into the decoded break endpoint 0x5437ec.</summary>
    public int CouplerBreakEndpointCalls => _couplerBreakEndpointCalls;

    /// <summary>The admitted endpoint calls: "car end->peer" per call (bounded).</summary>
    public IReadOnlyList<string> CouplerBreakEndpointTrace => _couplerBreakEndpointTrace;

    /// <summary>True when the endpoint and its split owner are composed (no named refusal).</summary>
    public bool CouplerBreakEndpointReady =>
        _couplerBreak is not null && _splitServices is not null;

    /// <summary>P2.1 evidence: cars in the split clone the marker path observed, whether the
    /// clone was rejoined, the live manager count at that moment and the named gap.</summary>
    public int LastNativeSplitCloneCars { get; private set; } = -1;
    public bool LastNativeSplitRejoined { get; private set; }
    public int LastNativeSplitManagerCount { get; private set; } = -1;
    public string LastNativeSplitGap { get; private set; } = "";

    /// <summary>Run the decoded break endpoint for one member end. This is the single
    /// admitted path the marker tap uses; the mode-2 breakage helper calls it too.</summary>
    internal NativeCouplerBreak.Result ApplyCouplerBreak(Train train, TrainVehicle member,
        TrainVehicle peer, int end)
    {
        if (_couplerBreak is null || _splitServices is null)
            throw new NotSupportedException(
                "The decoded break endpoint 0x5437ec is not composed; the split owner " +
                "0x543518 must be assembled before the endpoint can run.");
        NativeCouplerBreak.Result result = _couplerBreak.Apply(train, member, peer, end);
        if (result == NativeCouplerBreak.Result.Cleared)
        {
            _couplerBreakEndpointCalls++;
            if (_couplerBreakEndpointTrace.Count < 128)
                _couplerBreakEndpointTrace.Add(member.SourceKey + " end " + end +
                    " -> " + peer.SourceKey);
        }
        return result;
    }

    // ------------------------------------------------- decoded contact (step 16)
    /// <summary>The decoded step-16 gap state for one car end: peer presence and the measured
    /// gap double (+0x4a0/+0x4d0) with the verified SlackLimit 0.08 m contact bound.</summary>
    public (float Gap, int Sign, bool Closed) DecodedCouplerEnd(TrainVehicle car, int end)
    {
        var motion = car.SourceGeometry?.Motion;
        if (motion is null) return (float.PositiveInfinity, 0, false);
        float gap = (float)(end == 1 ? motion.FrontGapMeters : motion.RearGapMeters);
        int sign = 0;
        if (_gapSigns.TryGetValue(car, out NativeGapSigns? signs))
            sign = end == 1 ? signs.Front : signs.Rear;
        bool coupled = (end == 1 ? motion.Front : motion.Rear) is not null;
        return (gap, sign, coupled && gap <= NativeGapSigns.SlackLimit);
    }

    /// <summary>P2.3 decoded contact admission for the driven train: the nearest facing pair
    /// to another live consist whose step-16 gap is inside the verified slack limit. The
    /// auto re-couple reads this native contact state instead of a fitted distance.</summary>
    /// <summary>P2.3 decoded contact admission for the driven train: the nearest facing
    /// coupler pair to another live consist (the same reciprocal/facing geometry the manual
    /// contact owner uses), admitted only when that end's SecondPost step-16 gap double is
    /// inside the verified slack limit (+0x4ec 0.08 m). This is the native gap state the auto
    /// re-couple reads instead of a fitted distance.</summary>
    public bool TryDecodedContact(Train train, out float gap, out string detail)
    {
        gap = float.PositiveInfinity;
        detail = "no facing peer";
        if (_gapSigns.Count == 0) return false;
        if (!Trains.Contains(train) || train.Consumed || train.Vehicles.Count == 0)
            return false;
        bool found = false;
        foreach (Train other in Trains)
        {
            if (ReferenceEquals(other, train) || other.Consumed || other.Vehicles.Count == 0)
                continue;
            foreach (bool headA in new[] { true, false })
            {
                TrainVehicle a = train.Vehicles[headA ? 0 : ^1];
                var pa = Network.Advance(a.Pose, headA ? -a.Length / 2 : a.Length / 2);
                Vector3 posA = Network.PositionAt(pa);
                Vector3 outwardA = Network.DirectionAt(pa) * (headA ? -1f : 1f);
                foreach (bool headB in new[] { true, false })
                {
                    TrainVehicle b = other.Vehicles[headB ? 0 : ^1];
                    var pb = Network.Advance(b.Pose, headB ? -b.Length / 2 : b.Length / 2);
                    Vector3 posB = Network.PositionAt(pb);
                    Vector3 outwardB = Network.DirectionAt(pb) * (headB ? -1f : 1f);
                    if (Vector3.Dot(outwardA, outwardB) > -.95f) continue;
                    float geometric = (posA - posB).Length;
                    if (geometric > 1.5f) continue;
                    int end = headA ? 1 : 2;
                    var decoded = DecodedCouplerEnd(a, end);
                    if (!decoded.Closed) continue;
                    if (decoded.Gap < gap)
                    {
                        gap = decoded.Gap;
                        detail = a.SourceKey + " end " + end + " -> " + b.SourceKey +
                            " decodedGap=" + decoded.Gap.ToString("F3") + "m geometric=" +
                            geometric.ToString("F2") + "m";
                        found = true;
                    }
                }
            }
        }
        return found;
    }

    // -------------------------------------------- native split + reconciled roster
    /// <summary>P2.1 marker-tap path. Resolves the reciprocal ends, invokes the decoded break
    /// endpoint 0x5437ec (single admitted call, counted), verifies the decoded split clone it
    /// produced (member cars, manager count, world not suspended), then rejoins that clone
    /// through the decoded rejoin owner and installs the app roster through the phase-1
    /// reconciled split. The user-visible behaviour (leading cut cars stay, tail detached,
    /// driver follows his car) is the phase-1 contract; the difference from phase 1 is that
    /// the native endpoint/owner path is actually exercised and proven by the counters.</summary>
    public bool TryNativeSplit(Train train, int cut, out Train? detached, out string reason)
    {
        detached = null;
        if (!Trains.Contains(train) || train.Consumed || cut <= 0 ||
            cut >= train.Vehicles.Count)
        {
            reason = "Choose a coupling inside the selected train.";
            return false;
        }
        if (!float.IsFinite(train.Speed) || MathF.Abs(train.Speed) > .01f || train.ControlOwner != TrainControlOwner.Manual)
        {
            reason = "Stop the train and release script/AI control before uncoupling.";
            return false;
        }
        if (_couplerBreak is null || _splitServices is null)
        {
            reason = "The native break endpoint 0x5437ec / split owner 0x543518 is not composed.";
            return false;
        }
        TrainVehicle member = train.Vehicles[cut - 1];
        TrainVehicle peer = train.Vehicles[cut];
        NativeMotionVehicle? mm = member.SourceGeometry?.Motion;
        NativeMotionVehicle? pm = peer.SourceGeometry?.Motion;
        if (mm is null || pm is null)
        {
            reason = "No motion owner for coupling " + cut + ".";
            return false;
        }
        int end = ReferenceEquals(mm.Rear, pm) && ReferenceEquals(pm.Front, mm) ? 2
            : ReferenceEquals(mm.Front, pm) && ReferenceEquals(pm.Rear, mm) ? 1 : 0;
        if (end == 0)
        {
            reason = "The tapped coupling has no reciprocal native motion ends.";
            return false;
        }
        if (_deferredSplitClones.Count != 0)
        {
            reason="Wait for the existing native split publication before uncoupling.";
            return false;
        }
        if (IdentityPool is null || IdentityPool.Ceiling==uint.MaxValue)
        {
            reason="The detached native manager has no available identity reservation.";
            return false;
        }
        Action rollback;
        NativeMembershipSerial.Transaction serialReservation;
        try
        {
            rollback=CaptureSplitTransaction(train);
            serialReservation=NativeMembershipSerial.BeginTransaction();
        }
        catch(Exception ex) when(ex is InvalidDataException or NotSupportedException or InvalidOperationException)
        {reason="Native split transaction cannot retain the current owners: "+ex.Message;return false;}
        using var serialTransaction=serialReservation;
        bool committed=false;
        var expectedOrder = train.Vehicles.ToArray();
        var expectedHead = expectedOrder.Take(cut).ToArray();
        var expectedTail = expectedOrder.Skip(cut).ToArray();
        NativeManagerClone? clone = null;
        try
        {
            NativeCouplerBreak.Result result = ApplyCouplerBreak(train, member, peer, end);
            if (result != NativeCouplerBreak.Result.Cleared)
            {
                reason = "The decoded break endpoint refused the end (restricted no-op).";
                return false;
            }
            NativeSplitFault?.Invoke("after-endpoint");
            FlushDeferredSplits();
            NativeSplitFault?.Invoke("after-flush");
            clone = ActiveCloneManagers.LastOrDefault();
            if (clone is null)
            {
                reason = "The decoded split produced no active clone manager.";
                return false;
            }
            LastNativeSplitCloneCars = clone.Members.Count;
            LastNativeSplitManagerCount = NativeWorld?.Managers.Count ?? -1;
            // Native 0x543518 chooses either side from control orientation,
            // special-connected flags and the follow-up anchor. USA's first
            // wagon train produces a prefix clone. Verify both exact halves,
            // rejoin through the real owner, then restore the app's same cut.
            bool cloneMatches = ReferenceEquals(clone.Source,train) &&
                NativeSplitPartition.Matches(expectedHead,expectedTail,
                    clone.Members,train.Vehicles);
            bool rejoined = cloneMatches && RejoinSplitManager(clone);
            bool orderMatches = rejoined && train.Vehicles.SequenceEqual(
                expectedOrder,ReferenceEqualityComparer.Instance);
            if (!orderMatches)
            {
                LastNativeSplitRejoined = false;
                LastNativeSplitGap = !cloneMatches
                    ? "the decoded split produced a different member set"
                    : !rejoined ? "the decoded split clone could not be rejoined"
                    : "the decoded rejoin did not restore the original member order";
                reason = "The decoded split produced an unusable clone; the consist was restored.";
                return false;
            }
            LastNativeSplitRejoined = true;
            NativeSplitFault?.Invoke("after-rejoin");
            LastNativeSplitGap = "adopted-clone control routing is not faithful; reclone " +
                "rejoined and the phase-1 reconciled split installs the app roster";
            var tail = train.Vehicles.Skip(cut).ToList();
            train.Vehicles.RemoveRange(cut, tail.Count);
            detached = new Train(Network)
            {
                // Reserve the next identity without consuming the monotone pool. The
                // allocation commits only after all native installation work succeeds.
                NativeIdentity = IdentityPool.Ceiling,
                Name = tail[0].Name + " (detached)",
                ConsistIndex = Trains.Count,
                Vehicles = tail,
                BindProjectionError = train.BindProjectionError,
                BindReconstructionError = train.BindReconstructionError,
            };
            detached.Physics.EngineControls.Restore(train.Physics.EngineControls.Capture());
            detached.RestoreSnapshot(train.Direction, 0, 0, false, true, false);
            if (train.Driver is { } driver &&
                tail.Any(v => v.SourceKey == driver.VehicleKey))
            {
                detached.Driver = driver;
                train.Driver = null;
            }
            train.RestoreSnapshot(train.Direction, 0, train.Distance, false, true, false);
            Trains.Add(detached);
            if (ManagerMembership is { } membership)
            {
                membership.Sync(train);
                membership.Sync(detached);
            }
            if (NativeWorld is not null)
            {
                try
                {
                    NativeSplitFault?.Invoke("before-manager-install");
                    AddNativeTrainManager(detached);
                    NativeSplitFault?.Invoke("after-manager-install");
                    AfterNativeMembershipChange(train,publishCouplers:false);
                    AfterNativeMembershipChange(detached,publishCouplers:false);
                }
                catch (Exception ex) when (ex is NotSupportedException
                    or InvalidDataException or InvalidOperationException)
                {
                    NativeWorldRefusal = "Native uncoupling failed: " + ex.Message;
                    reason = NativeWorldRefusal;
                    return false;
                }
            }
            NativeSplitFault?.Invoke("after-membership-publish");
            if(IdentityPool.Ceiling!=detached.NativeIdentity)
                throw new InvalidOperationException("Detached manager identity reservation changed.");
            serialTransaction.Commit();
            _=IdentityPool.Allocate();
            MembershipGeneration++;
            LiveVehicleContacts?.SuppressUntilSeparated(member,peer);
            committed=true;
            reason = $"Uncoupled {tail.Count} vehicles behind {train.Vehicles[^1].Name}.";
        }
        catch (Exception ex) when (ex is InvalidDataException or NotSupportedException
            or InvalidOperationException)
        {
            reason = "Native uncoupling failed: " + ex.Message;
            return false;
        }
        finally
        {
            if(!committed)
            {
                rollback();
                detached=null;
            }
        }
        // External coupler events are published only for the committed membership. A
        // publication error cannot turn an already completed split into a false refusal.
        try
        {
            PublishCouplerMembership(train);
            PublishCouplerMembership(detached!);
            // M7: the same physical boundary impact also reaches the typed owner; the
            // ImpactKey pair is identical to the command producer, so it dedupes to one event.
            if (detached is { Vehicles.Count: > 0 } && train.Vehicles.Count > 0)
                CompiledTriggerBridge83.NotifyCouplingImpact(train.Vehicles[^1],
                    detached.Vehicles[0]);
        }
        catch(Exception ex) when(ex is InvalidDataException or NotSupportedException or InvalidOperationException)
        {
            NativeWorldRefusal="Split committed; coupler event publication failed: "+ex.Message;
            reason+=" "+NativeWorldRefusal;
        }
        return true;
    }

    // --------------------------------------- manager merge priority (0x51fb1c)
    /// <summary>The decoded 0x51fb1c manager selection used by the merge owner. Bound
    /// sub-queries: the manager mode byte (+0xd8) is the driver-active byte, the follow-up
    /// target word (+0x124) answers the task query, and the member +0x4fc flags are the
    /// special flags. Initialization reads the retained manager state, including active
    /// clones. Pinned (+0x284) has the original constructor's zero default; no nonzero
    /// writer is invented. A live ordinary clone has priority1, not null-manager0.</summary>
    private int ManagerMergePriority(object? manager)
    {
        NativeManagerState? state=manager switch
        {Train t=>t.Physics.EngineControls.Graph.State,NativeManagerClone c=>c.State,_=>null};
        if(state is null)return 0;
        IEnumerable<TrainVehicle> members=manager is NativeManagerClone clone?clone.Members:((Train)manager!).Vehicles;
        var train=manager as Train;
        NativeManagerPriority.Driver? driver = train?.Driver is null ? null :
            new NativeManagerPriority.Driver
            {
                Active = () => (byte)state.Mode,
                ModeAllowsPriority = () => state.Mode == 2,
                HasTask = () => ManagerFollowup(train).Target.VehicleId != 0,
            };
        return NativeManagerPriority.Get(new NativeManagerPriority.Services
        {
            Pinned = () => 0,
            CurrentDriver = () => driver,
            InitializationEnabled = () => state.InitializationEnabled,
            MemberSpecialFlags = () => members.Select(
                car => car.SpecialCoupling != 0 ? (byte)1 : (byte)0),
        });
    }
}

// Exact reference partitions, independent of which side the original split
// chooses for its clone. Rejoin must still restore the recorded application
// order before TryNativeSplit installs the user's original cut.
internal static class NativeSplitPartition
{
    internal static bool Matches<T>(IReadOnlyCollection<T> head,
        IReadOnlyCollection<T> tail,IReadOnlyCollection<T> clone,
        IReadOnlyCollection<T> source) where T:class
    {
        var headSet = new HashSet<T>(head,ReferenceEqualityComparer.Instance);
        var tailSet = new HashSet<T>(tail,ReferenceEqualityComparer.Instance);
        if (head.Count == 0 || tail.Count == 0 || headSet.Count != head.Count ||
            tailSet.Count != tail.Count || headSet.Overlaps(tailSet) ||
            clone.Count + source.Count != head.Count + tail.Count) return false;
        return Same(clone,headSet) && Same(source,tailSet) ||
            Same(clone,tailSet) && Same(source,headSet);

        static bool Same(IReadOnlyCollection<T> actual,HashSet<T> expected)
            => actual.Count == expected.Count && expected.SetEquals(actual);
    }
}
