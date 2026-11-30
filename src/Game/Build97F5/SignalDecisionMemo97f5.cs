namespace TrainzLab.Engine;

/// <summary>build97-fix5 (lag): what one compiled signal decision read from the world. The track search records every
/// registry node it looked objects up on and every route continuation it took; the body's callbacks record the other
/// signals' states, vehicle velocities/travel and junction directions they returned. Set only on the thread that runs the
/// signal batch while a decision is being made.</summary>
internal sealed class SignalWalkRecorder97f5
{
    [ThreadStatic] internal static SignalWalkRecorder97f5? Current;
    internal readonly List<int> Nodes = new();
    private readonly HashSet<int> _seen = new();
    internal readonly List<(int Edge, bool Forward, bool Ok, int Next, bool Flipped)> Continues = new();
    internal readonly List<(int Index, uint Value)> Owners = new();
    internal readonly List<(string Key, int Direction, uint Bits)> Velocities = new();
    internal readonly List<(string Key, int? Value)> Travels = new();
    internal readonly List<(string Key, int Value)> Junctions = new();
    internal void Clear()
    {
        Nodes.Clear(); _seen.Clear(); Continues.Clear(); Owners.Clear(); Velocities.Clear(); Travels.Clear(); Junctions.Clear();
    }
    internal void Node(int node) { if (_seen.Add(node)) Nodes.Add(node); }
}

/// <summary>build97-fix5: the last decision of one signal plus everything it read. The searched nodes are not stored:
/// the slot is subscribed to them and loses this memo as soon as a vehicle on one of them changes.</summary>
internal sealed class SignalDecisionMemo97f5
{
    internal CompiledSignalDecision83 Decision;
    internal CompiledSignalEffects83 Effects = null!;
    internal long Epoch;
    internal long CatalogVersion;
    /// <summary>Continuations through junction knots: re-checked only when a junction branch/preference changed.</summary>
    internal (int Edge, bool Forward, bool Ok, int Next, bool Flipped)[] Continues = [];
    /// <summary>Continuations on turntable decks/outlets (or on a route without a known catalog): re-checked every time.</summary>
    internal (int Edge, bool Forward, bool Ok, int Next, bool Flipped)[] Always = [];
    internal (int Index, uint Value)[] Owners = [];
    internal (string Key, int Direction, uint Bits)[] Velocities = [];
    internal (string Key, int? Value)[] Travels = [];
    internal (string Key, int Value)[] Junctions = [];
}

/// <summary>build97-fix5 (lag): exact reuse of a signal decision.
///
/// <para>The native scheduler law is unchanged: every signal still refreshes on the same frames (elapsed &gt; 0.5 and
/// dirty), draws the same jitter word and commits a decision. What changes is how the decision is obtained. The port
/// marks every signal dirty whenever any vehicle anywhere moves, so on a large route hundreds of signals re-ran their
/// full track searches (up to 5 signals / 16 km each) every half second although nothing near them had changed - on
/// Rosworth about a third of the main thread's work while a train moved.</para>
///
/// <para>A decision is a pure function of what it read: the registry objects on the nodes its searches visited, the
/// route continuations it took, the other signals' states, the vehicle velocities/travel axes and junction directions it
/// asked for, and static data (route version, membership). When every one of those reads returns the same value again,
/// the previous decision is returned without searching; any difference (a vehicle moved on or onto a searched node, a
/// junction or turntable changed a continuation, another signal changed) runs the full body again. Verified by identical
/// whole-world fingerprints with the reuse on and off. Set TRAINZLAB_SIGNAL_MEMO97F5=0 to always run the body.</para></summary>
public sealed partial class CompiledSignalRuntime83
{
    internal static readonly bool SignalMemo97f5 =
        !string.Equals(Environment.GetEnvironmentVariable("TRAINZLAB_SIGNAL_MEMO97F5"), "0", StringComparison.Ordinal);
    private readonly SignalWalkRecorder97f5 _recorder97f5 = new();
    // Per-frame working sets of StepOwn, reused instead of reallocated every frame.
    private readonly List<(CompiledSignalSlot83 Slot, bool Refresh, bool Pending)> plan97f5 = new();
    private readonly Dictionary<int, CompiledSignalDecision83> decisions97f5 = new();
    private readonly Dictionary<int, CompiledSignalEffects83> effects97f5 = new();
    private readonly Dictionary<int, uint> simulated97f5 = new();
    internal long MemoHits97f5;
    internal long MemoMisses97f5;
    internal long MemoRecorded97f5;

    private bool TryReuseSignalDecision97f5(CompiledSignalSlot83 slot, TrainSim world, GslHost host,
        Dictionary<int, uint> simulated, out CompiledSignalDecision83 decision, out CompiledSignalEffects83 effects)
    {
        decision = default; effects = null!;
        if (!SignalMemo97f5) return false;
        var frame = world.MemoFrame97f5(); // also drops the memos of slots whose searched nodes changed
        if (slot.Memo97f5 is not SignalDecisionMemo97f5 memo) return false;
        if (memo.Epoch != frame.Epoch) return Miss97f5(slot);
        var route = frame.Route;
        if (memo.CatalogVersion != frame.CatalogVersion)
        {
            foreach (var c in memo.Continues)
                if (!SameContinue97f5(route, c)) return Miss97f5(slot);
            memo.CatalogVersion = frame.CatalogVersion;
        }
        foreach (var c in memo.Always)
            if (!SameContinue97f5(route, c)) return Miss97f5(slot);
        foreach (var o in memo.Owners)
            if (simulated.GetValueOrDefault(o.Index) != o.Value) return Miss97f5(slot);
        foreach (var t in memo.Travels)
            if (VehicleTravelByKey(t.Key) != t.Value) return Miss97f5(slot);
        foreach (var j in memo.Junctions)
            if (world.PeekSignalJunctionDirectionByKey83(j.Key) != j.Value) return Miss97f5(slot);
        foreach (var v in memo.Velocities)
            if (BitConverter.SingleToUInt32Bits(SearchVelocity(host, v.Key, v.Direction)) != v.Bits) return Miss97f5(slot);
        decision = memo.Decision; effects = memo.Effects;
        MemoHits97f5++;
        return true;
    }

    private static bool SameContinue97f5(INativeTrackRoute route, (int Edge, bool Forward, bool Ok, int Next, bool Flipped) c)
    {
        bool ok = route.TryContinue(new(c.Edge, 0f, true), c.Forward, out int next, out bool flipped);
        return ok == c.Ok && next == c.Next && flipped == c.Flipped;
    }

    private bool Miss97f5(CompiledSignalSlot83 slot) { slot.Memo97f5 = null; MemoMisses97f5++; return false; }

    private CompiledSignalDecision83 DecideRecorded97f5(CompiledSignalSlot83 slot, TrainSim world, GslHost host,
        Dictionary<int, uint> simulated, out CompiledSignalEffects83 effects)
    {
        var rec = _recorder97f5; rec.Clear();
        var outer = SignalWalkRecorder97f5.Current;
        SignalWalkRecorder97f5.Current = SignalMemo97f5 ? rec : null;
        CompiledSignalDecision83 decision;
        try
        {
            decision = body.Decide(world, host, slot,
                index => { uint value = simulated.GetValueOrDefault(index); rec.Owners.Add((index, value)); return value; },
                SignalIndexOf,
                (key, direction) =>
                {
                    float value = SearchVelocity(host, key, direction);
                    rec.Velocities.Add((key, direction, BitConverter.SingleToUInt32Bits(value)));
                    return value;
                },
                SignalFacingByKey,
                key => { int? value = VehicleTravelByKey(key); rec.Travels.Add((key, value)); return value; },
                out effects);
        }
        finally { SignalWalkRecorder97f5.Current = outer; }
        slot.Memo97f5 = null;
        if (SignalMemo97f5 && decision.Supported)
        {
            var frame = world.MemoFrame97f5();
            var catalogued = new List<(int, bool, bool, int, bool)>(rec.Continues.Count);
            var always = new List<(int, bool, bool, int, bool)>();
            foreach (var c in rec.Continues)
                (frame.CatalogOnly(c.Edge) ? catalogued : always).Add(c);
            slot.Memo97f5 = new SignalDecisionMemo97f5
            {
                Decision = decision, Effects = effects, Epoch = frame.Epoch, CatalogVersion = frame.CatalogVersion,
                Continues = catalogued.ToArray(), Always = always.ToArray(), Owners = rec.Owners.ToArray(),
                Velocities = rec.Velocities.ToArray(), Travels = rec.Travels.ToArray(), Junctions = rec.Junctions.ToArray(),
            };
            foreach (int node in rec.Nodes) frame.Subscribe(node, slot);
            MemoRecorded97f5++;
        }
        return decision;
    }
}

public sealed partial class TrainSim
{
    /// <summary>build97-fix5: one world frame's view of the vehicles per registry node, for the signal decision reuse.
    /// A node's hash covers every vehicle registered on it (identity, coordinate, registry flag); static objects never
    /// move. When a node's hash differs from the previous frame, every signal whose last search visited that node loses
    /// its remembered decision. A change of registry/route/version/membership starts a new epoch (all memos dropped).</summary>
    internal sealed class SignalMemoFrame97f5
    {
        internal object? Environment;
        internal object? Registry;
        internal INativeTrackRoute Route = null!;
        internal int Version = int.MinValue;
        internal int Membership = int.MinValue;
        internal long Epoch;
        internal long CatalogVersion;
        internal NativePortCurveCatalog? Catalog;
        internal NativeTurntableTrackAdapter20261104? Turntables;
        internal Dictionary<int, ulong> NodeHashes = new();
        internal Dictionary<int, ulong> PreviousHashes = new();
        internal readonly Dictionary<int, HashSet<CompiledSignalSlot83>> Subscribers = new();
        internal void Subscribe(int node, CompiledSignalSlot83 slot)
        {
            if (!Subscribers.TryGetValue(node, out var set)) Subscribers[node] = set = new();
            set.Add(slot);
        }
        internal void Changed(int node)
        {
            if (!Subscribers.TryGetValue(node, out var set) || set.Count == 0) return;
            foreach (var slot in set) slot.Memo97f5 = null;
            set.Clear();
        }
        /// <summary>True when the continuation out of this edge depends only on the junction catalogue (not a turntable).</summary>
        internal bool CatalogOnly(int edge) => Catalog is not null && (Turntables is null || !Turntables.Involves97f5(edge));
    }
    private readonly SignalMemoFrame97f5 _signalMemoFrame97f5 = new();

    internal SignalMemoFrame97f5 MemoFrame97f5()
    {
        var environment = PeekQueryEnvironment83();
        var frame = _signalMemoFrame97f5;
        if (ReferenceEquals(frame.Environment, environment)) return frame;
        var route = environment.Route.Route;
        bool newEpoch = !ReferenceEquals(frame.Registry, environment.Registry) || !ReferenceEquals(frame.Route, route) ||
                        frame.Version != SourceMapTargetRegistryVersion83 || frame.Membership != MembershipGeneration;
        frame.Environment = environment; frame.Registry = environment.Registry; frame.Route = route;
        frame.Version = SourceMapTargetRegistryVersion83; frame.Membership = MembershipGeneration;
        var authored = route as NativeAuthoredTrackRoute;
        frame.Catalog = authored?.Catalog97f5; frame.Turntables = authored?.Turntables;
        frame.CatalogVersion = frame.Catalog?.SelectionVersion97f5 ?? -1;
        // Current vehicle hashes per registry node.
        (frame.PreviousHashes, frame.NodeHashes) = (frame.NodeHashes, frame.PreviousHashes);
        var hashes = frame.NodeHashes; hashes.Clear();
        var entries = environment.Registry.Entries;
        foreach (var car in environment.Cars)
        {
            if (!entries.TryGetValue(car.SourceKey, out var entry) || entry.Owner is not int node) continue;
            ulong hash = Mix97f5((uint)StringComparer.Ordinal.GetHashCode(car.SourceKey) ^ ((ulong)(uint)entry.Coordinate.Edge << 32));
            hash = Mix97f5(hash ^ BitConverter.SingleToUInt32Bits(entry.Coordinate.Distance) ^
                (entry.Coordinate.Flipped ? 0x100000000UL : 0UL) ^ (entry.HasRegistry ? 0x200000000UL : 0UL));
            hashes[node] = hashes.GetValueOrDefault(node) + hash;
        }
        if (newEpoch)
        {
            frame.Epoch++;
            foreach (var set in frame.Subscribers.Values) { foreach (var slot in set) slot.Memo97f5 = null; set.Clear(); }
            return frame;
        }
        var previous = frame.PreviousHashes;
        foreach (var (node, hash) in hashes)
            if (!previous.TryGetValue(node, out ulong old) || old != hash) frame.Changed(node);
        foreach (var node in previous.Keys)
            if (!hashes.ContainsKey(node)) frame.Changed(node);
        return frame;
    }

    private static ulong Mix97f5(ulong x)
    {
        x ^= x >> 33; x *= 0xff51afd7ed558ccdUL; x ^= x >> 33; x *= 0xc4ceb9fe1a85ec53UL; x ^= x >> 33;
        return x;
    }

    // build97-fix5: the session iterator holds no per-frame state (each search owns its State); it only depends on the
    // environment's route/registry/placements/boundary tables/metadata and the car membership. Reuse it across frames
    // while those are the same objects instead of rebuilding its classification table every frame.
    private (int Version, int Membership, object Route, object Registry, object? Placements, object? Queue,
        object? Boundaries, object? Metadata, int Cars)? _sessionIteratorKey97f5;

    internal NativeTrackObjectIterator? ReuseSessionIterator97f5(QueryEnvironment83 environment, int version)
    {
        if (peekIteratorCache83 is not { } cached || _sessionIteratorKey97f5 is not { } key) return null;
        return key.Version == version && key.Membership == MembershipGeneration &&
               ReferenceEquals(key.Route, environment.Route) && ReferenceEquals(key.Registry, environment.Registry) &&
               ReferenceEquals(key.Placements, environment.Placements) && ReferenceEquals(key.Queue, environment.Queue) &&
               ReferenceEquals(key.Boundaries, environment.Boundaries) && ReferenceEquals(key.Metadata, environment.Metadata) &&
               key.Cars == environment.Cars.Count
            ? cached : null;
    }

    internal void RememberSessionIterator97f5(QueryEnvironment83 environment, int version)
        => _sessionIteratorKey97f5 = (version, MembershipGeneration, environment.Route, environment.Registry,
            environment.Placements, environment.Queue, environment.Boundaries, environment.Metadata, environment.Cars.Count);
}
