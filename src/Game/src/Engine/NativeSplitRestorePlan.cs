namespace TrainzLab.Engine;

/// <summary>The pre-split application roster a saved active split clone needs.
///
/// A split moves the clone's members out of the source Train's application roster (native
/// 0x51fc78 removes the member from the source manager at transfer time) while the world
/// solver keeps owning every car. A save written at that moment therefore carries:
///  * the source manager's native membership row WITHOUT the clone members,
///  * the clone manager row WITH its ordered members,
///  * the clone's recorded pre-split application order (car, index).
///
/// A continuation must compose the world over the SAME all-car order the uninterrupted
/// session used, and the clone's moved members must have a live Train container before the
/// composition builds the per-car production owners (the clone chain aliases those owners).
/// This plan reconstructs the pre-split roster from the recorded order so the shared normal
/// candidate can rebuild the application side, and the post-composition restore can move the
/// members back into the clone.
///
/// The plan is pure validation/derivation: it never mutates a save or a live world.</summary>
public sealed class NativeSplitRestorePlan
{
    /// <summary>One saved clone manager's reconstruction inputs.</summary>
    public sealed record Clone(
        int SourceConsistIndex,
        uint ManagerIdentity,
        IReadOnlyList<string> Members,
        IReadOnlyList<SnapshotNativePreSplit> PreSplitOrder);

    private readonly Dictionary<int, Clone[]> clonesByConsist;
    private readonly Dictionary<int, string[]> preSplitByConsist;

    public static NativeSplitRestorePlan Empty { get; } = new(Array.Empty<Clone>());

    public bool HasClones => clonesByConsist.Count > 0;

    /// <summary>The saved clone rows grouped by their source consist index.</summary>
    public IReadOnlyDictionary<int, Clone[]> ClonesByConsist => clonesByConsist;

    private NativeSplitRestorePlan(IReadOnlyList<Clone> clones)
    {
        clonesByConsist = new Dictionary<int, Clone[]>();
        preSplitByConsist = new Dictionary<int, string[]>();
        if (clones.Count == 0) return;
        foreach (var group in clones.GroupBy(clone => clone.SourceConsistIndex))
            clonesByConsist[group.Key] = group.ToArray();
        foreach (var pair in clonesByConsist)
        {
            // Merge every clone's recorded order for one source consist. The order covers the
            // whole source roster at split time, so an index can only ever name one car.
            var byIndex = new Dictionary<int, string>();
            var byCar = new Dictionary<string, int>(StringComparer.Ordinal);
            int count = 0;
            foreach (Clone clone in pair.Value)
            {
                foreach (SnapshotNativePreSplit entry in clone.PreSplitOrder)
                {
                    if (entry.Index < 0)
                        throw new InvalidDataException(
                            "Saved split clone has a negative pre-split source index.");
                    count = Math.Max(count, entry.Index + 1);
                    if (byIndex.TryGetValue(entry.Index, out string? existing))
                    {
                        if (!string.Equals(existing, entry.Car, StringComparison.Ordinal))
                            throw new InvalidDataException(
                                "Saved split clones disagree about pre-split index " +
                                entry.Index + " of consist " + pair.Key + ".");
                    }
                    else byIndex.Add(entry.Index, entry.Car);
                    if (byCar.TryGetValue(entry.Car, out int knownIndex))
                    {
                        if (knownIndex != entry.Index)
                            throw new InvalidDataException(
                                "Saved split clones place car '" + entry.Car +
                                "' at two pre-split indexes.");
                    }
                    else byCar.Add(entry.Car, entry.Index);
                }
            }
            // An empty sibling no longer owns cars and needs no missing-order
            // fallback. It must not suppress a populated sibling's recorded
            // all-car roster. A populated legacy clone without an order keeps
            // the existing fallback; never infer its missing history.
            // No recorded entries means fallback too, not an empty roster that
            // erases the ordinary Train. Use entry count, not max-index count,
            // so malformed overflowing indexes still reach the checks below.
            if (byIndex.Count == 0 || pair.Value.Any(clone =>
                clone.Members.Count != 0 && clone.PreSplitOrder.Count == 0))
                continue;
            if (byIndex.Count != count)
                throw new InvalidDataException(
                    "Saved split-clone pre-split order has a hole for consist " + pair.Key + ".");
            var roster = new string[count];
            for (int index = 0; index < count; index++)
            {
                if (!byIndex.TryGetValue(index, out string? car))
                    throw new InvalidDataException(
                        "Saved split-clone pre-split order omits index " + index +
                        " of consist " + pair.Key + ".");
                roster[index] = car;
            }
            preSplitByConsist.Add(pair.Key, roster);
        }
    }

    public static NativeSplitRestorePlan From(SnapshotNativeContinuation native)
    {
        ArgumentNullException.ThrowIfNull(native);
        if (native.Clones.Count == 0) return Empty;
        return new NativeSplitRestorePlan(native.Clones.Select(clone => new Clone(
            clone.SourceConsistIndex, clone.ManagerIdentity,
            clone.Members.ToArray(), clone.PreSplitOrder.ToArray())).ToArray());
    }

    /// <summary>The complete pre-split application roster for one source consist, or null when
    /// the save did not record a pre-split order (the application row must then already carry
    /// the full roster).</summary>
    public IReadOnlyList<string>? PreSplitRoster(int consistIndex)
        => preSplitByConsist.TryGetValue(consistIndex, out string[]? roster) ? roster : null;

    /// <summary>The union of every clone's members for one source consist.</summary>
    public HashSet<string> SplitMembers(int consistIndex)
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        if (!clonesByConsist.TryGetValue(consistIndex, out Clone[]? clones)) return set;
        foreach (Clone clone in clones)
            foreach (string member in clone.Members) set.Add(member);
        return set;
    }

    /// <summary>Resolve the recorded pre-split application roster of one source manager to
    /// live cars. The ordinary save and the shared candidate both need this: the moved members
    /// still have live per-car owners and must be written/read as part of the source manager's
    /// application row even though the native split currently owns them. A roster that names a
    /// car the process does not own is refused by name.</summary>
    public static IReadOnlyList<TrainVehicle> PreSplitCars(TrainSim sim, Train train,
        SnapshotNativeContinuation native)
    {
        ArgumentNullException.ThrowIfNull(sim);
        ArgumentNullException.ThrowIfNull(train);
        ArgumentNullException.ThrowIfNull(native);
        var plan = From(native);
        if (plan.PreSplitRoster(train.ConsistIndex) is not { } roster)
            return train.Vehicles.ToArray();
        var all = new Dictionary<string, TrainVehicle>(StringComparer.Ordinal);
        foreach (Train candidate in sim.Trains)
            foreach (TrainVehicle car in candidate.Vehicles) all.TryAdd(car.SourceKey, car);
        foreach (NativeManagerClone clone in sim.ActiveCloneManagers)
            foreach (TrainVehicle car in clone.Members) all.TryAdd(car.SourceKey, car);
        foreach (NativeManagerClone clone in sim.QuickDriveRetainedCloneTombstones)
            foreach (TrainVehicle car in clone.Members) all.TryAdd(car.SourceKey, car);
        var cars = new TrainVehicle[roster.Count];
        for (int index = 0; index < roster.Count; index++)
            cars[index] = all.TryGetValue(roster[index], out TrainVehicle? car) ? car :
                throw new InvalidDataException(
                    "Saved split pre-split roster names car '" + roster[index] +
                    "', which the live world does not own.");
        return cars;
    }

    /// <summary>Capture one car's per-vehicle physics state (the same fields
    /// SnapshotPhysics.CaptureDynamics writes) for an application row that includes split-clone
    /// members. The per-car owner exists on the car itself even while a split owns its manager
    /// membership, so the application save is complete rather than silently short.</summary>
    public static SnapshotVehiclePhysics CaptureVehiclePhysics(TrainVehicle car)
    {
        ArgumentNullException.ThrowIfNull(car);
        VehiclePhysicsState dynamics = car.Dynamics ??
            throw new InvalidDataException("No physics owner for car '" + car.SourceKey + "'");
        dynamics.Air ??= new PneumaticBrake(dynamics.Spec.Engine);
        return new SnapshotVehiclePhysics
        {
            Air = dynamics.Air.Capture(),
            Slipping = dynamics.Slipping,
            SlipRecovery = dynamics.SlipRecovery,
            DccLoad = dynamics.DccLoad,
            CouplerCapabilities = dynamics.CouplerCapabilities,
            DecouplerCapabilities = dynamics.DecouplerCapabilities,
            FrontPipeConnected = dynamics.FrontPipeConnected,
            RearPipeConnected = dynamics.RearPipeConnected,
            NativeForce = dynamics.NativeForce.Capture(),
            EngineTick = dynamics.Air.NativeTick?.Capture(),
            Products = dynamics.Products?.Capture(),
        };
    }
}
