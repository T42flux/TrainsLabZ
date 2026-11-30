using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Additive, independently versioned save field. Null in an older native/v1 save.</summary>
public sealed class SnapshotNativeJunctionState
{
    public int Version { get; set; } = 1;
    public List<SnapshotNativeJunctionBranch> Branches { get; set; } = new();
}
public sealed class SnapshotNativeJunctionBranch
{
    public uint Knot { get; set; }
    public sbyte Branch { get; set; }
}
public sealed record NativePointPosition(sbyte State, int Edge, int FittedDirection);
public sealed record NativePointControl(uint Knot, int Vertex, int Incoming,
    IReadOnlyList<NativePointPosition> Positions);

public sealed partial class NativeJunctionController
{
    private readonly SceneAssets? _assets;
    private readonly Dictionary<uint, sbyte> _initialBranches;
    private readonly Dictionary<(uint Knot, int Vertex, int Edge), uint?> _portMatches = new();
    private readonly Dictionary<int, NativePointControl> _controls = new();
    /// <summary>One committed byte change; initialization, identical requests
    /// and refused/occupied changes do not publish a physical lever throw.</summary>
    public event Action<int,sbyte,sbyte>? PositionChanged;

    // Candidate migration needs only original identities/port order plus fitted source paths.
    // This detached binder never constructs a live resource/terrain owner or publishes a point.
    private NativeJunctionController(SceneAssets assets, TrackNetwork track)
    {
        route = null!;
        _assets = assets;
        network = () => track;
        var source = assets.AuthoredRoute ?? throw new InvalidDataException("Legacy junctions have no original route");
        string directory = Path.Combine(assets.AssetsDir,"maps",assets.MapId);
        var loaded = NativeCompletionBindings93.JunctionSources(assets,source);
        if (loaded.Refused != 0) throw new InvalidDataException("Legacy junction source records are incomplete");
        records = loaded.Records;
        foreach (var record in records) byKnot.Add(record.Knot,record);
        var initial = NativeRouteJunctionOwner.ReadInitialBranches(source,
            UserTrackSourceInput93.ReadRouteBytes(assets));
        _initialBranches = records.ToDictionary(r => r.Knot,r => initial[r.Knot]);
    }

    internal static SnapshotNativeJunctionState RecoverLegacySave(SceneAssets assets, TrackNetwork track,
        IReadOnlyDictionary<(int Vertex,int Incoming),int> rows)
        => new NativeJunctionController(assets,track).RecoverLegacyState(rows);

    /// <summary>Read current native state into every fitted approach, without a player throw,
    /// invalidation, branch publication or a fitted automatic-route heuristic.</summary>
    public void SynchroniseCurrentState()
    {
        MapVertices();
        foreach (var record in records) SynchroniseFitted(record.Knot);
    }

    /// <summary>Global point positions, independent of which arm a train approaches on.
    /// The singleton group is the common stem of a normal turnout. Ordered opposite-group
    /// ports are the decoded native branch values. Other supported groups use their native
    /// ordering too; a missing/ambiguous port is not invented into a connection.</summary>
    public bool TryGetPointControl(int vertex, out NativePointControl control, out string reason)
    {
        reason = "";
        if (_controls.TryGetValue(vertex, out control!)) return true;
        control = null!;
        MapVertices();
        var track = network();
        if (track is null || !byVertex.TryGetValue(vertex, out var record))
        { reason = $"junction vertex {vertex} has no authored point owner"; return false; }
        var knot = Source.Knots[record.Knot];
        var ports = Enumerable.Range(0, 4).Where(i => knot.Handles[i] != uint.MaxValue).ToArray();
        var groupCounts = ports.GroupBy(i => knot.Groups[i]).ToDictionary(g => g.Key, g => g.Count());
        int stem = ports.OrderBy(i => groupCounts[knot.Groups[i]]).ThenBy(i => i).First();
        var incident = track.IncidentEdges(vertex).ToArray().Where(track.IsDrivable).ToArray();
        var edges = new Dictionary<uint, int>();
        foreach (int e in incident)
        {
            uint? handle = MatchAuthoredPort(knot, vertex, track, e);
            if (handle is null || !edges.TryAdd(handle.Value, e))
            { reason = $"authored point {record.Knot} cannot bind fitted arm {e} uniquely"; return false; }
        }
        if (ports.Any(i => !edges.ContainsKey(knot.Handles[i])))
        { reason = $"authored point {record.Knot} has an unmapped source port"; return false; }
        int incoming = edges[knot.Handles[stem]];
        var branches = track.Branches(vertex, incoming);
        int count = groupCounts.Values.Max();
        if (count < 2 || count > 3)
        { reason = $"authored point {record.Knot} has no supported switch position set"; return false; }
        var positions = new List<NativePointPosition>();
        for (sbyte state = 0; state < count; state++)
        {
            uint? exit = SelectExit(knot, state, knot.Handles[stem]);
            if (exit is null || !edges.TryGetValue(exit.Value, out int e) || branches.IndexOf(e) < 0)
            { reason = $"authored point {record.Knot} position {state} has no fitted exit"; return false; }
            positions.Add(new(state, e, branches.IndexOf(e)));
        }
        if (positions.Select(p => p.Edge).Distinct().Count() != count)
        { reason = $"authored point {record.Knot} has repeated global exits"; return false; }
        control = new(record.Knot, vertex, incoming, positions);
        _controls.Add(vertex, control);
        return true;
    }

    private bool Refused(string message, out string reason)
    { reason = message; Refuse(message); return false; }

    public bool TryCycle(int vertex, TrainSim? sim, out string reason)
    {
        if (!TryGetPointControl(vertex, out var control, out string error)) return Refused(error, out reason);
        sbyte current = Branch(control.Knot);
        int index = control.Positions.ToList().FindIndex(p => p.State == current);
        if (index < 0) return Refused($"authored point {control.Knot} has invalid current state {current}", out reason);
        return TrySet(vertex, control.Positions[(index + 1) % control.Positions.Count].State, sim, out reason);
    }

    /// <summary>One native-first request used by player, keyboard and script. Validation and
    /// occupancy precede every write; all fitted approaches mirror the committed byte.</summary>
    public bool TrySet(int vertex, int state, TrainSim? sim, out string reason)
    {
        if (!TryGetPointControl(vertex, out var control, out string error)) return Refused(error, out reason);
        if (!control.Positions.Any(p => p.State == state))
            return Refused($"authored point {control.Knot} has no position {state}", out reason);
        sbyte before = Branch(control.Knot);
        if (before == state)
        {
            SynchroniseFitted(control.Knot);
            reason = $"{network()!.JunctionLabel(vertex)} already in position {state + 1}";
            return true;
        }
        if (!CanChangePoint93(vertex, sim, out reason)) return Refused(reason, out reason);
        var track = network()!;
        var previous = track.ExplicitSwitchDirections.Where(p => (int)(p.Key >> 32) == vertex)
            .ToDictionary(p => (int)(p.Key & 0xffffffff), p => p.Value);
        try
        {
            // Preflight every link before Catalog/Refresh touches any current state.
            if (route.Source.Knots[control.Knot].Handles.Any(h => h != uint.MaxValue && !route.Source.Links.ContainsKey(h)))
                return Refused($"authored point {control.Knot} has a foreign invalidation handle", out reason);
            route.Catalog.PublishBranch(control.Knot, (sbyte)state);
            Refresh(control.Knot, (sbyte)state);
            reason = $"{track.JunctionLabel(vertex)} -> position {state + 1}/{control.Positions.Count}";
        }
        catch (Exception ex) when (ex is InvalidDataException or InvalidOperationException or NotSupportedException)
        {
            route.Catalog.PublishBranch(control.Knot, before);
            track.RestoreSwitchRows(vertex, previous);
            return Refused($"authored point {control.Knot} request refused: {ex.Message}", out reason);
        }
        // Audio/scene consumers observe an already committed point. A failing
        // publication must never roll back the route after a sound has played.
        if(PositionChanged is { } changed)
            foreach(Action<int,sbyte,sbyte> publish in changed.GetInvocationList())
                try{publish(vertex,before,(sbyte)state);}
                catch(Exception ex){DebugLog.Add(DebugSeverity.Error,"junction-publication",ex.ToString());}
        return true;
    }

    /// <summary>Shared read-only eligibility for arrows/lock badges and actual throws.
    /// Does not record a refused command merely because the UI inspected a point.</summary>
    public bool CanChangePoint93(int vertex, TrainSim? sim, out string reason)
    {
        if (!TryGetPointControl(vertex, out var control, out reason)) return false;
        // The physical-occupancy guard alone is too late: an approaching AI
        // already owns a directional point permit before its wheels reach it.
        // Use that SAME canonical JunctionBase owner, rather than invalidating
        // the route byte underneath the live native command/scanner.
        if(sim?.SourceTrackGraph is{HasJunctionContext:true} graph)
        {
            if(!graph.TryJunctionKnot(control.Knot,out var junction))
            { reason = $"authored point {control.Knot} has no current canonical Junction owner"; return false; }
            if(junction.Control.IsLocked(junction.Record)||!junction.Control.AllowManualControl)
            { reason = $"{network()!.JunctionLabel(vertex)} locked by a native junction permit or manual-control owner"; return false; }
        }
        if (sim is not null && sim.IsVertexLockedByCurrentMembers93(vertex))
        { reason = $"{network()!.JunctionLabel(vertex)} locked by a train (TrackCircuitBlock)"; return false; }
        reason = "";
        return true;
    }

    /// <summary>Validated compatibility for an incoming/exit request. An exit in the arrival's
    /// own group is illegal; a trailing request never fabricates a branch-to-branch route.</summary>
    public bool TryFittedRequest(int vertex, int incoming, int direction, TrainSim? sim, out string reason)
    {
        if (!TryGetPointControl(vertex, out var control, out string error)) return Refused(error, out reason);
        var track = network()!;
        if (!track.IncidentEdges(vertex).Contains(incoming))
            return Refused($"authored point {control.Knot} has no approach edge {incoming}", out reason);
        var branches = track.Branches(vertex, incoming);
        if (direction < 0 || direction >= branches.Count)
            return Refused($"authored point {control.Knot} has no fitted direction {direction}", out reason);
        var knot = route.Source.Knots[control.Knot];
        uint? from = MatchAuthoredPort(knot, vertex, track, incoming);
        uint? to = MatchAuthoredPort(knot, vertex, track, branches[direction]);
        if (from is null || to is null)
            return Refused($"authored point {control.Knot} cannot map approach {incoming} or commanded edge {branches[direction]}", out reason);
        var choices = control.Positions.Where(p => SelectExit(knot, p.State, from.Value) == to).ToList();
        if (choices.Count == 0)
            return Refused($"authored point {control.Knot} refuses an exit in the arrival port group", out reason);
        sbyte wanted = choices.Any(p => p.State == Branch(control.Knot)) ? Branch(control.Knot) : choices[0].State;
        return TrySet(vertex, wanted, sim, out reason);
    }

    public SnapshotNativeJunctionState CaptureState() => new()
    { Branches = records.Select(r => new SnapshotNativeJunctionBranch { Knot = r.Knot, Branch = Branch(r.Knot) }).ToList() };

    public static void ValidateSavedState(SnapshotNativeJunctionState? state, SceneAssets assets)
    {
        if (state is null) return; // additive field: legacy native/v1 saves remain readable
        if (state.Version != 1 || state.Branches is null || state.Branches.Any(row => row is null))
            throw new InvalidDataException("Unsupported saved junction state version/layout");
        var source = assets.AuthoredRoute ?? throw new InvalidDataException("Saved junctions have no authored route");
        var rows = NativeCompletionBindings93.JunctionSources(assets,source).Records;
        if (state.Branches.Count != rows.Count || state.Branches.Select(r => r.Knot).Distinct().Count() != rows.Count ||
            !state.Branches.Select(r => r.Knot).ToHashSet().SetEquals(rows.Select(r => r.Knot)))
            throw new InvalidDataException("Saved junction population/identity differs from the authored route");
        foreach (var row in state.Branches)
        {
            var knot = source.Knots[row.Knot];
            int count = Enumerable.Range(0, 4).Where(i => knot.Handles[i] != uint.MaxValue)
                .GroupBy(i => knot.Groups[i]).Max(g => g.Count());
            if (row.Branch < 0 || row.Branch >= count)
                throw new InvalidDataException($"Invalid saved position {row.Branch} for authored junction {row.Knot}");
        }
    }

    public void RestoreState(SnapshotNativeJunctionState state,bool synchroniseFitted=true)
    {
        if (_assets is null) throw new InvalidOperationException("Junction restore requires its owning scene");
        ValidateSavedState(state, _assets);
        foreach (var row in state.Branches) route.Catalog.PublishBranch(row.Knot, row.Branch);
        if(synchroniseFitted)SynchroniseCurrentState();
    }

    /// <summary>Migrate an old native/v1 save's explicit fitted rows as constraints on the
    /// native point byte. Trailing rows alone do not determine a point and keep its original
    /// seed; contradictory/illegal rows refuse before the live load commits.</summary>
    internal SnapshotNativeJunctionState RecoverLegacyState(IReadOnlyDictionary<(int Vertex, int Incoming), int> rows)
    {
        MapVertices();
        var state = new SnapshotNativeJunctionState();
        if (Mapped != records.Count || rows.Keys.Any(k => !byVertex.ContainsKey(k.Vertex)))
            throw new InvalidDataException("Legacy saved junctions cannot bind every authored point");
        foreach (var pair in byVertex)
        {
            if (!TryGetPointControl(pair.Key, out var control, out string error)) throw new InvalidDataException(error);
            var knot = Source.Knots[control.Knot];
            var possible = control.Positions.Select(p => p.State).ToHashSet();
            foreach (var saved in rows.Where(p => p.Key.Vertex == pair.Key))
            {
                var track = network()!;
                var branches = track.Branches(pair.Key, saved.Key.Incoming);
                if (saved.Value < 0 || saved.Value >= branches.Count) throw new InvalidDataException("Invalid legacy fitted junction direction");
                uint? from = MatchAuthoredPort(knot, pair.Key, track, saved.Key.Incoming);
                uint? to = MatchAuthoredPort(knot, pair.Key, track, branches[saved.Value]);
                possible.RemoveWhere(p => from is null || to is null || SelectExit(knot, p, from.Value) != to);
            }
            if (possible.Count == 0) throw new InvalidDataException($"Legacy saved junction {control.Knot} has contradictory/illegal fitted rows");
            sbyte initial = _initialBranches[control.Knot];
            state.Branches.Add(new() { Knot = control.Knot, Branch = possible.Contains(initial) ? initial : possible.First() });
        }
        return state;
    }
}
