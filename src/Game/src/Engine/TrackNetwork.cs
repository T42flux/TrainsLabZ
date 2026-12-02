using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>
/// Pose on the track network (report 21): edge index, arc length from the
/// edge's stored A endpoint, and the direction the pose's forward (the
/// consist's data direction, +spine) means along that edge (+1 = A to B,
/// -1 = B to A). <see cref="TrackNetwork.PositionAt"/> and
/// <see cref="TrackNetwork.DirectionAt"/> resolve it to the world curve.
/// </summary>
public struct TrackPose
{
    public int Edge;
    public float S;
    public sbyte Dir;

    public override string ToString() => $"e{Edge}@{S:F2}{(Dir > 0 ? "+" : "-")}";
}

/// <summary>Record63 F01 prototype: routing decision a turntable takes at a
/// vertex it owns. Pass = the ordinary graph rule applies; Blocked = dead end
/// (gate); Forced = the turntable supplies the connection.</summary>
public enum TurntableRouting
{
    Pass = 0,
    Blocked = 1,
    Forced = 2,
}

/// <summary>Record63 F01 prototype hook: dynamic deck geometry, dynamic
/// connections and entry poses for turntables. Implemented by
/// <c>TurntableNetwork</c>; null leaves the network byte-identical.</summary>
public interface ITurntableNetwork
{
    bool IsDeckEdge(int edge);
    bool SampleDeck(int edge, float s, out Vector3 position, out Vector3 tangent);
    bool ProjectDeck(int edge, Vector3 point, out float distance, out float s);
    TurntableRouting RouteAt(int vertex, int incomingEdge,
        out int nextEdge, out sbyte nextDir, out string reason);
    bool TryEnterEdge(int nextEdge, int vertex, bool movingForwardSpine,
        out TrackPose pose);
}

/// <summary>
/// The native track graph of a TLTR v4 class (report 21): adjacency, degree,
/// per-edge length, 3D sampling and junction switching.
///
/// The TLTR vertices are the Catmull-Rom tessellation produced by
/// `ja-lab/scripts/build19_splines.py` (chains -> Hermite/CR -> 5 m weld), so a
/// pose is sampled by linear interpolation between the two vertices of its
/// edge. That is exactly the sampling in <see cref="SplineBuilder"/> (track
/// repetitions: `a + (b-a)*t`) and in the consist export
/// (`fix_consists_v5.py: point_and_dir`), which is why the sim and the rendered
/// scene agree to float precision. Arc lengths are full 3D segment lengths,
/// matching the export (`np.linalg.norm` on the GL 3-vectors), not 2D.
///
/// Gameplay "junctions" are vertices with degree &gt;= 3 (a branch exists
/// there). The TLTR junction table is the builder-defined node list; the
/// struct21 map has 15 vertices with degree &gt;= 3 and a 15-entry table (15
/// switch records match, 0 pass-through, 0 switch vertices outside the
/// builder list). The network therefore uses degree for switching and keeps
/// the table for labelling/contract checks.
///
/// report 28: the game's TrackVertex knots join TrackStretch links of every
/// style class (a rail line may continue over a 10 m road- or fence-styled
/// link, and the per-class bins fracture the drivable graph). A simulation
/// network welds every class into one graph (0.05 m position weld) but marks
/// rail edges, so binding only ever lands on rail while movement follows the
/// game's true link topology - straightest continuation through any shared
/// knot, not only the builder's junction list. Junction defaults also run a
/// short forward lookahead so a 15 m siding stub cannot masquerade as the
/// through route.
/// </summary>
public sealed partial class TrackNetwork
{
    public AuthoredRouteData? AuthoredRoute { get; private set; }
    public AuthoredTerrainData? AuthoredTerrain { get; private set; }
    public readonly struct EdgeInfo
    {
        public int A { get; init; }
        public int B { get; init; }
        public float Length { get; init; }
        /// <summary>0 = rail (track.bin), 1 = road, 2 = fence, 3 = wire,
        /// 4 = trees (union sim networks only; a rail-only network is all 0).</summary>
        public byte Class { get; init; }
    }

    private readonly TrackData _track;
    private readonly Vector3[] _vertices;
    private readonly int[] _primaryVertexCanonical;
    public bool IsVertexAlias(int vertex) => vertex < _primaryVertexCanonical.Length &&
        _primaryVertexCanonical[vertex] != vertex;
    public int CanonicalTrackVertex(int vertex) => vertex>=0 && vertex<_primaryVertexCanonical.Length
        ? _primaryVertexCanonical[vertex] : vertex;
    private readonly EdgeInfo[] _edges;
    private bool[]? _silentRail;
    public bool IsSilentRail(TrackPose pose) => _silentRail is not null &&
        pose.Edge>=0 && pose.Edge<_silentRail.Length && _silentRail[pose.Edge];
    private readonly int[][] _incident;
    private readonly int[] _degree;
    private readonly Dictionary<int, int> _junctionNumber;

    /// <summary>Union sim networks only (report 29): per-edge drivable flag.
    /// Rail edges are always drivable; union connector edges carry the game's
    /// rail line across a short road/fence/tree-styled link. A rail-only
    /// network is all-drivable and leaves this null.</summary>
    private readonly bool[]? _drivable;
    private int[][]? _drivableIncident;

    /// <summary>report 42: union edges a route "keep" verdict blocked from the
    /// automatic connector rule (keyed by raw handle; never drivable).</summary>
    private bool[]? _connectorBlocked;
    /// <summary>report 51: union edges of "drive" verdicts. Drivable but drawn
    /// with their authored source mesh (a road level-crossing panel or a
    /// road that continues the alignment: the vanilla renderer draws the
    /// source style, so TrainzLab must not dress it as rail).</summary>
    private bool[]? _driveOnly;

    /// <summary>report 42: automatic connector candidates that have no
    /// explicit linkVerdict, collected (not made drivable) when the route
    /// opts into the explicit connector policy.</summary>
    private List<int>? _unreviewedConnectors;

    /// <summary>report 42: raw-handle verdict bindings resolved against the
    /// source bins at load (handle + kuid + endpoints, never vertex offsets).</summary>
    private List<LinkBinding> _linkBindings = new();
    private bool _explicitConnectorPolicy;

    /// <summary>report 32: the shared smooth centerline (Catmull-Rom through
    /// the chain knots, 1 m arc-length resample). Both this network's sampling
    /// and the renderer's track repetition use it, so render and sim agree on
    /// position/tangent everywhere. Null only if the graph has no edges.</summary>
    private SmoothRailPath? _smooth;
    private readonly bool _smoothSampling = true;

    /// <summary>Switch state per (junction vertex, incoming edge): index into
    /// the straightest-first branch list (<see cref="Branches"/>). Missing =
    /// the auto through-route (<see cref="GetAutoDirection"/>).</summary>
    private readonly Dictionary<long, int> _switchDirection = new();
    /// <summary>The authoritative authored point-state owner for a normal native session.
    /// Unbound fixture/legacy networks retain their fitted switch implementation.</summary>
    public NativeJunctionController? JunctionController { get; internal set; }
    private readonly Dictionary<(byte Class, int Source), int> _sourceEdgeUnion = new();
    /// <summary>Retained constructor identity. Source vertex/edge indices are
    /// local to their spline class and cannot be interpreted as rail indices.</summary>
    internal bool TrySourceUnionEdge(byte sourceClass,int sourceEdge,out int unionEdge)
        => _sourceEdgeUnion.TryGetValue((sourceClass,sourceEdge),out unionEdge);
    private readonly Dictionary<byte, Dictionary<(int, int), int>> _sourceEdgePairs = new();
    internal IReadOnlyDictionary<long,int> ExplicitSwitchDirections => _switchDirection;
    /// <summary>Invalidates rendered rail contact caches on every routing-store mutation.</summary>
    public long RoutingRevision83 { get; private set; }
    internal void RestoreDetachedSwitchState86(IReadOnlyDictionary<long,int> previous,long revision,NativeJunctionController? controller)
    {
        _switchDirection.Clear();foreach(var row in previous)_switchDirection.Add(row.Key,row.Value);
        RoutingRevision83=revision;JunctionController=controller;
    }
    internal void ClearSwitchDirections() { _switchDirection.Clear(); RoutingRevision83++; }
    internal void RestoreSwitchRows(int vertex, IReadOnlyDictionary<int, int> rows)
    {
        foreach (long key in _switchDirection.Keys.Where(k => (int)(k >> 32) == vertex).ToArray())
            _switchDirection.Remove(key);
        foreach (var row in rows) _switchDirection[((long)vertex << 32) | (uint)row.Key] = row.Value;
        RoutingRevision83++;
    }
    internal bool ValidSwitchDirection(int vertex, int direction)
        => direction>=0 && direction<BranchCount(vertex);
    private readonly Dictionary<long, int> _autoDirection = new();

    /// <summary>Record63 F01 prototype: live turntable hook. Null (live v31
    /// default) makes every hook below a no-op.</summary>
    public ITurntableNetwork? Turntables { get; set; }

    /// <summary>Record63 F01 prototype: reason of the last turntable block at a
    /// gate (HUD/log evidence). Null when the last routing decision was not a
    /// turntable block.</summary>
    public string? LastTurntableReason { get; private set; }

    /// <summary>Lookahead window for the automatic junction direction: a
    /// branch that dead-ends within this distance is not a through route.</summary>
    public const float AutoLookaheadMeters = 60f;

    /// <summary>Minimum dot product between the incoming and the outgoing
    /// tangent for a branch to count as forward (0 = the whole forward
    /// hemisphere; backward branches are never taken automatically).</summary>
    public const float MinForwardDot = 0f;

    /// <summary>report 29: a non-rail link chain only joins the drivable union
    /// when it carries the rail line across to another rail edge within this
    /// many metres (evidence: the 10.00 m road links and the 14.24 m trees
    /// link the game's own rail route runs over).</summary>
    public const float MaxConnectorMeters = 16f;

    /// <summary>Connector chain steps must continue the rail direction
    /// (dot >= this) - a fence crossing the line or a road spur is not a
    /// connector; only a link that carries the line on counts.</summary>
    public const float MinConnectorDot = 0.9f;

    /// <summary>report 55: branch direction is measured over up to this many
    /// metres of degree-2 chain. The report-53 turnout export gives every
    /// branch a shared ~1 m heading stub, so the immediate-chord dot ties at
    /// a junction; the chain chord recovers the authored route direction.</summary>
    public const float BranchHeadingMeters = 20f;

    /// <summary>report 55: immediate-chord straightness values within this
    /// band count as tied and are ordered by the chain heading instead. Kept
    /// small so only stub-induced ties (float-noise differences) regroup.</summary>
    public const float BranchTieBand = 1e-4f;

    public TrackNetwork(TrackData track, bool smoothSampling = true)
        : this(track, smoothSampling, null, false) { }

    private TrackNetwork(TrackData track, bool smoothSampling, SceneAssets? sourceAssets, bool preparingUnion)
    {
        _smoothSampling = smoothSampling;
        _track = track;
        _vertices = new Vector3[track.VertexCount];
        for (int v = 0; v < _vertices.Length; v++)
            _vertices[v] = track.Vertex(v);
        _primaryVertexCanonical = new int[track.VertexCount];
        // Native style boundaries duplicate the exact same float position.
        // A 5 cm spatial weld also merged distinct 1 m turnout samples when
        // two branches start with a common tangent, inventing extra switches.
        if (SourceRailCanonicalVertices98(track, sourceAssets) is { } exactOwners)
            _primaryVertexCanonical = exactOwners;
        else
        {
            var knots = new Dictionary<Vector3, int>();
            for (int v = 0; v < _vertices.Length; v++)
            {
                var key = _vertices[v];
                if (!knots.TryGetValue(key, out int canonical))
                    knots[key] = canonical = v;
                _primaryVertexCanonical[v] = canonical;
            }
        }
        _edges = new EdgeInfo[track.EdgeCount];

        for (int e = 0; e < track.EdgeCount; e++)
        {
            int a = _primaryVertexCanonical[(int)track.Edges[e * 2]];
            int b = _primaryVertexCanonical[(int)track.Edges[e * 2 + 1]];
            float length = (_vertices[a] - _vertices[b]).Length;
            _edges[e] = new EdgeInfo { A = a, B = b, Length = length, Class = 0 };
            _sourceEdgeUnion[(0, e)] = e;
        }
        if (preparingUnion) { _incident = []; _degree = []; }
        else _incident = BuildIncidence(track.VertexCount, _edges, out _degree);

        _junctionNumber = new Dictionary<int, int>();
        for (int i = 0; i < track.Junctions.Length; i++)
            _junctionNumber.TryAdd(_primaryVertexCanonical[(int)track.Junctions[i]], i + 1);

        if (!preparingUnion) ApplySmoothPath(sourceAssets);
    }

    private static int[][] BuildIncidence(int vertices, EdgeInfo[] edges, out int[] degree)
    {
        degree = new int[vertices];
        foreach (var edge in edges) { degree[edge.A]++; degree[edge.B]++; }
        var incidence = new int[vertices][];
        for (int vertex = 0; vertex < vertices; vertex++)
            incidence[vertex] = degree[vertex] == 0 ? Array.Empty<int>() : new int[degree[vertex]];
        var cursor = new int[vertices];
        for (int i = 0; i < edges.Length; i++)
        {
            var edge = edges[i];
            incidence[edge.A][cursor[edge.A]++] = i;
            incidence[edge.B][cursor[edge.B]++] = i;
        }
        return incidence;
    }

    /// <summary>Build the smooth centerline over the current arrays and adopt
    /// its per-edge arc lengths (report 32). EdgeInfo.Length was the chord
    /// length; the sim moves by the smooth curve the renderer draws, so the
    /// arc length must match. Junction/degree math still uses the raw vertices
    /// (branch ranking compares incoming/outgoing chords, unchanged).</summary>
    private void ApplySmoothPath(SceneAssets? sourceAssets = null)
    {
        if (_edges.Length == 0 || !_smoothSampling)
            return;
        var pairs = EdgePairs();
        _smooth = sourceAssets is null ? null : SmoothRailPath.ReadPrepared97f11(sourceAssets, pairs);
        if (_smooth is null)
        {
            _smooth = SmoothRailPath.Build(_vertices, pairs, sourceAssets is null ? null :
                NativeSourceSplineGeometry.EdgeSampler(sourceAssets), _incident);
            if (sourceAssets is not null) _smooth.ExportPrepared97f11(sourceAssets);
        }
        for (int e = 0; e < _edges.Length; e++)
        {
            EdgeInfo edge = _edges[e];
            _edges[e] = new EdgeInfo
            {
                A = edge.A,
                B = edge.B,
                Length = _smooth.EdgeLength(e),
                Class = edge.Class,
            };
        }
    }

    private uint[] EdgePairs()
    {
        var pairs = new uint[_edges.Length * 2];
        for (int e = 0; e < _edges.Length; e++)
        {
            pairs[e * 2] = (uint)_edges[e].A;
            pairs[e * 2 + 1] = (uint)_edges[e].B;
        }
        return pairs;
    }

    /// <summary>The shared smooth centerline (report 32), for the renderer.</summary>
    public SmoothRailPath? Smooth => _smooth;

    /// <summary>
    /// Union simulation network (report 28): the primary rail graph plus the
    /// other spline classes welded in by position (0.05 m). Edge indices
    /// 0..primary.EdgeCount-1 are the rail edges; extra edges carry their
    /// class and are used for continuation only (never for binding).
    /// </summary>
    public TrackNetwork(TrackData primary, IReadOnlyList<TrackData> others,
        IReadOnlyList<byte> otherClasses, bool smoothSampling = true,
        IReadOnlyDictionary<byte, HashSet<int>>? forcedSourceEdges = null,
        IReadOnlyDictionary<byte, HashSet<int>>? blockedSourceEdges = null,
        bool explicitConnectorPolicy = false,
        IReadOnlyList<LinkBinding>? linkBindings = null,
        IReadOnlyDictionary<byte, HashSet<int>>? driveOnlySourceEdges = null)
        : this(primary, others, otherClasses, smoothSampling, forcedSourceEdges, blockedSourceEdges,
            explicitConnectorPolicy, linkBindings, driveOnlySourceEdges, null) { }

    private TrackNetwork(TrackData primary, IReadOnlyList<TrackData> others,
        IReadOnlyList<byte> otherClasses, bool smoothSampling,
        IReadOnlyDictionary<byte, HashSet<int>>? forcedSourceEdges,
        IReadOnlyDictionary<byte, HashSet<int>>? blockedSourceEdges,
        bool explicitConnectorPolicy, IReadOnlyList<LinkBinding>? linkBindings,
        IReadOnlyDictionary<byte, HashSet<int>>? driveOnlySourceEdges, SceneAssets? sourceAssets)
        : this(primary, smoothSampling, sourceAssets, true)
    {
        _smoothSampling = smoothSampling;
        _explicitConnectorPolicy = explicitConnectorPolicy;
        // Rebuild with the union: primary vertices keep their indices, extra
        // vertices are welded onto them (or appended) by rounded position.
        var vertices = new List<Vector3>(_vertices);
        var vkey = new Dictionary<(int, int, int), int>(_vertices.Length * 2);
        for (int v = 0; v < _vertices.Length; v++)
            vkey.TryAdd(Key(_vertices[v]), v);

        int Weld(Vector3 p)
        {
            (int, int, int) key = Key(p);
            if (vkey.TryGetValue(key, out int existing))
                return existing;
            vkey[key] = vertices.Count;
            vertices.Add(p);
            return vertices.Count - 1;
        }

        var edges = new List<EdgeInfo>(_edges);
        var forcedUnionEdges = new List<int>();
        var blockedUnionEdges = new List<int>();
        var driveOnlyUnionEdges = new List<int>();
        var bindingUnionEdges = new Dictionary<(byte Class, int Edge), int>();
        var bindingEdgeSets = new Dictionary<byte, HashSet<int>>();
        if (linkBindings is not null)
            foreach (LinkBinding b in linkBindings)
            {
                byte cls = TrackClass(b.Class);
                if (!bindingEdgeSets.TryGetValue(cls, out HashSet<int>? set))
                    bindingEdgeSets[cls] = set = new HashSet<int>();
                foreach (int se in b.SourceEdges)
                    set.Add(se);
            }
        for (int c = 0; c < others.Count; c++)
        {
            TrackData data = others[c];
            byte cls = otherClasses[c];
            for (int e = 0; e < data.EdgeCount; e++)
            {
                Vector3 pa = data.Vertex((int)data.Edges[e * 2]);
                Vector3 pb = data.Vertex((int)data.Edges[e * 2 + 1]);
                if ((pa - pb).LengthSquared < 1e-8f)
                    continue;
                int a = Weld(pa);
                int b = Weld(pb);
                if (a == b)
                    continue;
                if (forcedSourceEdges is not null &&
                    forcedSourceEdges.TryGetValue(cls, out HashSet<int>? forced) &&
                    forced.Contains(e))
                    forcedUnionEdges.Add(edges.Count);
                if (blockedSourceEdges is not null &&
                    blockedSourceEdges.TryGetValue(cls, out HashSet<int>? blocked) &&
                    blocked.Contains(e))
                    blockedUnionEdges.Add(edges.Count);
                if (driveOnlySourceEdges is not null &&
                    driveOnlySourceEdges.TryGetValue(cls, out HashSet<int>? drive) &&
                    drive.Contains(e))
                    driveOnlyUnionEdges.Add(edges.Count);
                if (bindingEdgeSets.TryGetValue(cls, out HashSet<int>? wanted) &&
                    wanted.Contains(e))
                    bindingUnionEdges[(cls, e)] = edges.Count;
                _sourceEdgeUnion[(cls, e)] = edges.Count;
                edges.Add(new EdgeInfo
                {
                    A = a,
                    B = b,
                    Length = (pa - pb).Length,
                    Class = cls,
                });
            }
        }

        _vertices = vertices.ToArray();
        _edges = edges.ToArray();
        _incident = BuildIncidence(_vertices.Length, _edges, out _degree);

        _connectorBlocked = new bool[_edges.Length];
        foreach (int edge in blockedUnionEdges)
            _connectorBlocked[edge] = true;
        _driveOnly = new bool[_edges.Length];
        foreach (int edge in driveOnlyUnionEdges)
            _driveOnly[edge] = true;

        // report 42: expose each verdict's union edge set for the audit and
        // the targeted traversal checks (source edges that welded away are
        // absent here; the resolver rejects those at bind time).
        if (linkBindings is not null)
        {
            _linkBindings = new List<LinkBinding>(linkBindings.Count);
            foreach (LinkBinding b in linkBindings)
            {
                byte cls = TrackClass(b.Class);
                var union = new List<int>();
                foreach (int se in b.SourceEdges)
                    if (bindingUnionEdges.TryGetValue((cls, se), out int ue))
                        union.Add(ue);
                if (union.Count != b.SourceEdges.Length)
                    throw new InvalidDataException(
                        $"link {b.Handle}: {b.SourceEdges.Length - union.Count} " +
                        "resolved source edges collapsed in the union weld");
                b.UnionEdges = union.ToArray();
                _linkBindings.Add(b);
            }
        }

        // report 29: compute the drivable sub-network (rail + evidence-backed
        // connectors) and the filtered incidence used by movement.
        _drivable = ComputeDrivable(forcedUnionEdges);
        BuildDrivableIncidence();

        // report 32: smooth the union graph too; rail edge indices are
        // unchanged (0..rail.EdgeCount-1), so the renderer and the sim share
        // the exact same centerline for every rail edge.
        ApplySmoothPath(sourceAssets);
    }

    /// <summary>report 42: one raw-handle verdict bound to its source-bin
    /// edges at load. UnionEdges is filled by the union constructor.</summary>
    public sealed class LinkBinding
    {
        public required uint Handle { get; init; }
        public required string Class { get; init; }
        public required string Kuid { get; init; }
        /// <summary>"rail" | "keep" | "drive". "rail" forces the link drivable
        /// and dresses it with the rail style; "drive" forces it drivable but
        /// keeps the authored source mesh; "keep" blocks it.</summary>
        public required string Verdict { get; init; }
        public required int[] SourceEdges { get; init; }
        public int[] UnionEdges { get; set; } = Array.Empty<int>();
    }

    private static byte TrackClass(string cls) => cls switch
    {
        "road" => 1,
        "fence" => 2,
        "wire" => 3,
        "trees" => 4,
        _ => throw new InvalidDataException($"unknown link class '{cls}'"),
    };

    private bool IsConnectorBlocked(int edge) =>
        _connectorBlocked is not null && _connectorBlocked[edge];

    /// <summary>report 51: true for a "drive" verdict's union edges. The link is
    /// drivable but the authored source mesh stays visible (no rail dressing).</summary>
    public bool IsDriveOnly(int edge) =>
        _driveOnly is not null && _driveOnly[edge];

    /// <summary>report 42: true when this edge would have joined the automatic
    /// connector set but has no explicit route verdict (explicit policy only).</summary>
    public IReadOnlyList<int> UnreviewedConnectors
    {
        get
        {
            if (_unreviewedConnectors is null)
                return Array.Empty<int>();
            var seen = new HashSet<int>();
            var result = new List<int>();
            foreach (int e in _unreviewedConnectors)
                if (seen.Add(e))
                    result.Add(e);
            return result;
        }
    }

    /// <summary>report 42: resolved raw-handle verdicts (audit/traversal).</summary>
    public IReadOnlyList<LinkBinding> LinkBindings => _linkBindings;

    /// <summary>Exact authored path identity at a fitted junction. Use the source path's
    /// first/last real edge, not a walk that stops at an incidental weld junction.
    /// This preserves raw source edge identity through the union constructor.</summary>
    internal bool TryAuthoredIncidentEdge(SceneAssets assets, uint handle, int vertex, out int edge)
    {
        edge = -1;
        if (!assets.SourceLinkPaths.TryGetValue(handle, out int[]? path) || path.Length < 2)
            return false;
        var record = assets.LinkHandles.FirstOrDefault(r => r.Handle == handle);
        if (record is null) return false;
        byte cls = record.Class switch { "rail" => 0, "road" => 1, "fence" => 2,
            "wire" => 3, "trees" => 4, _ => byte.MaxValue };
        TrackData? source = cls switch { 0 => assets.Track, 1 => assets.Roads,
            2 => assets.Fences, 3 => assets.Wires, 4 => assets.Trees, _ => null };
        if (source is null || path.Any(v => v < 0 || v >= source.VertexCount)) return false;
        if (!_sourceEdgePairs.TryGetValue(cls, out var pairs))
        {
            pairs = new();
            for (int e = 0; e < source.EdgeCount; e++)
            {
                int a = (int)source.Edges[2 * e], b = (int)source.Edges[2 * e + 1];
                pairs[(Math.Min(a, b), Math.Max(a, b))] = e;
            }
            _sourceEdgePairs[cls] = pairs;
        }
        var ends = new HashSet<int>();
        foreach (bool reverse in new[] { false, true })
            for (int n = 1; n < path.Length; n++)
            {
                int a = reverse ? path[^n] : path[n - 1];
                int b = reverse ? path[^(n + 1)] : path[n];
                if ((source.Vertex(a) - source.Vertex(b)).LengthSquared < 1e-8f) continue;
                if (pairs.TryGetValue((Math.Min(a, b), Math.Max(a, b)), out int se) &&
                    _sourceEdgeUnion.TryGetValue((cls, se), out int ue) &&
                    (_edges[ue].A == vertex || _edges[ue].B == vertex)) ends.Add(ue);
                break;
            }
        if (ends.Count != 1) return false;
        edge = ends.Single();
        return IsDrivable(edge);
    }

    /// <summary>Drivable-edge flags: rail edges plus the non-rail chains that
    /// carry the rail line across to another rail edge within
    /// <see cref="MaxConnectorMeters"/> (collinear, <see cref="MinConnectorDot"/>).
    /// Every other class edge is invisible to movement (only bind projection
    /// and the selftest see it). report 42: on a route with an explicit
    /// connector policy the geometric rule only <em>detects</em> candidates -
    /// they are recorded as unreviewed and stay non-drivable; only
    /// linkVerdicts ("rail") join the drivable graph. A "keep" verdict blocks
    /// its edges from every connector path.</summary>
    private bool[] ComputeDrivable(IReadOnlyCollection<int> forced)
    {
        var drivable = new bool[_edges.Length];
        for (int e = 0; e < _edges.Length; e++)
            if (_edges[e].Class == 0)
                drivable[e] = true;
        foreach (int edge in forced)
            drivable[edge] = true;
        for (int e = 0; e < _edges.Length; e++)
        {
            if (_edges[e].Class == 0 || drivable[e] || IsConnectorBlocked(e))
                continue;
            if (!TryConnectorPath(e, _edges[e].A, out List<int>? path) &&
                !TryConnectorPath(e, _edges[e].B, out path))
                continue;
            if (_explicitConnectorPolicy)
            {
                _unreviewedConnectors ??= new List<int>();
                foreach (int p in path!)
                    _unreviewedConnectors.Add(p);
                continue;
            }
            foreach (int p in path!)
                drivable[p] = true;
        }
        return drivable;
    }

    /// <summary>Walk one candidate connector chain from <paramref name="start"/>
    /// (the end of <paramref name="first"/> attached to a rail edge), stepping
    /// along collinear non-rail links. True when another rail edge is reached
    /// within <see cref="MaxConnectorMeters"/>; <paramref name="path"/> then
    /// lists every non-rail edge of the chain (including the first). Blocked
    /// ("keep" verdict) edges are never entered.</summary>
    private bool TryConnectorPath(int first, int start, out List<int>? path)
    {
        path = null;
        if (!RailAt(start) || IsConnectorBlocked(first))
            return false;
        Vector3 entry = OutDir(first, start);
        if (!RailArrivesAt(start, entry))
            return false;

        path = new List<int> { first };
        float total = _edges[first].Length;
        int cur = first, vertex = start;
        for (int guard = 0; guard < 64 && total <= MaxConnectorMeters; guard++)
        {
            Vector3 travel = OutDir(cur, vertex);
            int far = Other(cur, vertex);
            if (RailAt(far) && RailContinues(far, travel))
                return true;
            int best = -1;
            float bestDot = MinConnectorDot;
            foreach (int x in _incident[far])
            {
                if (x == cur || _edges[x].Class == 0 || IsConnectorBlocked(x))
                    continue;
                float dot = Vector3.Dot(OutDir(x, far), travel);
                if (dot > bestDot)
                {
                    best = x;
                    bestDot = dot;
                }
            }
            if (best < 0)
                return false;
            path.Add(best);
            total += _edges[best].Length;
            vertex = far;
            cur = best;
        }
        return false;
    }

    private int Other(int edge, int vertex)
    {
        EdgeInfo e = _edges[edge];
        return e.A == vertex ? e.B : e.A;
    }

    /// <summary>Unit direction leaving <paramref name="vertex"/> along an edge.</summary>
    private Vector3 OutDir(int edge, int vertex)
    {
        int far = Other(edge, vertex);
        Vector3 d = _vertices[far] - _vertices[vertex];
        return d.LengthSquared > 1e-12f ? Vector3.Normalize(d) : Vector3.UnitZ;
    }

    private bool RailAt(int vertex)
    {
        foreach (int e in _incident[vertex])
            if (_edges[e].Class == 0)
                return true;
        return false;
    }

    /// <summary>Some rail edge at <paramref name="vertex"/> leaves along
    /// <paramref name="travel"/> (the connector continues the line).</summary>
    private bool RailContinues(int vertex, Vector3 travel)
    {
        foreach (int e in _incident[vertex])
            if (_edges[e].Class == 0 &&
                Vector3.Dot(OutDir(e, vertex), travel) >= MinConnectorDot)
                return true;
        return false;
    }

    /// <summary>Some rail edge at <paramref name="vertex"/> arrives against
    /// <paramref name="outgoing"/> (the line enters the connector here).</summary>
    private bool RailArrivesAt(int vertex, Vector3 outgoing)
    {
        foreach (int e in _incident[vertex])
            if (_edges[e].Class == 0 &&
                Vector3.Dot(OutDir(e, vertex), outgoing) <= -MinConnectorDot)
                return true;
        return false;
    }

    private void BuildDrivableIncidence()
    {
        _drivableIncident = new int[_vertices.Length][];
        var list = new List<int>(4);
        for (int v = 0; v < _vertices.Length; v++)
        {
            var incident = _incident[v];
            list.Clear();
            foreach (int e in incident)
                if (_drivable is null || _drivable[e])
                    list.Add(e);
            // Both lists are read-only topology snapshots. Most vertices
            // have no filtered edge and can use their existing ordered array.
            _drivableIncident[v] = list.Count == incident.Length ? incident : list.ToArray();
        }
    }

    /// <summary>True when movement may enter this edge: every edge of a
    /// rail-only network, and rail + connector edges of the union network.</summary>
    public bool IsDrivable(int edge) => _drivable is null || _drivable[edge];

    /// <summary>Union networks: connector edges (non-rail, drivable).</summary>
    public int ConnectorEdgeCount
    {
        get
        {
            if (_drivable is null)
                return 0;
            int n = 0;
            foreach (bool d in _drivable)
                n += d ? 1 : 0;
            return n - _track.EdgeCount;
        }
    }

    private static (int, int, int) Key(Vector3 p) =>
        ((int)MathF.Round(p.X / 0.05f), (int)MathF.Round(p.Y / 0.05f),
         (int)MathF.Round(p.Z / 0.05f));

    /// <summary>Simulation network for a loaded map: the rail graph plus every
    /// other spline class welded in (report 28). Rendering still uses the
    /// per-class bins; this only widens the drivable/continuation graph to the
    /// game's real knot topology, where a rail line can continue over a
    /// road-/fence-/tree-styled link.
    ///
    /// report 42: corrections are keyed by the raw mapfile.trk handle plus the
    /// expected class/KUID and endpoint guard from link_handles.json (TLTR
    /// vertex offsets are never trusted as identity). "rail" verdicts force
    /// the resolved source edges into the drivable graph; "keep" verdicts
    /// block them from every connector path. On a route with an explicit
    /// connector policy, non-rail links without a verdict never become
    /// drivable - the geometric 16 m rule is only a detector.</summary>
    public static TrackNetwork CreateSimNetwork(SceneAssets assets,
        bool smoothSampling = true)
    {
        if(assets.NativeCompletion93 is not null)return CreateNativeCompletion93(assets,smoothSampling);
        NativeSourceSplineGeometry.Prepare(assets);
        if (TryPreparedNetwork97f11(assets, smoothSampling) is { } prepared)
            return FinishSimNetwork97f11(assets, prepared);
        (byte Class, TrackData? Data, List<SplineStyleRun> Styles) SourceOf(
            string cls) => cls switch
            {
                "road" => ((byte)1, assets.Roads, assets.RoadStyles),
                "fence" => ((byte)2, assets.Fences, assets.FenceStyles),
                "wire" => ((byte)3, assets.Wires, assets.WireStyles),
                "trees" => ((byte)4, assets.Trees, assets.TreeStyles),
                _ => throw new InvalidDataException(
                    $"link class '{cls}' is unknown"),
            };

        var forced = new Dictionary<byte, HashSet<int>>();
        var blocked = new Dictionary<byte, HashSet<int>>();
        var driveOnly = new Dictionary<byte, HashSet<int>>();
        var bindings = new List<LinkBinding>();
        var seenHandles = new HashSet<uint>();

        // Legacy vertex-keyed overrides (report 39 manifest form) stay
        // supported for other routes; British Midlands migrated to verdicts.
        foreach (RailLinkOverride link in assets.RailLinkOverrides)
        {
            (byte cls, TrackData? source, List<SplineStyleRun> styles) =
                SourceOf(link.Class);
            if (source is null || link.StartXz.Length != 2 ||
                link.EndXz.Length != 2 || link.VertexCount < 2 ||
                link.VertexStart < 0 ||
                link.VertexStart + link.VertexCount > source.VertexCount ||
                !styles.Any(r => r.Kuid == link.Kuid &&
                    r.VertexStart == link.VertexStart &&
                    r.VertexCount == link.VertexCount))
                throw new InvalidDataException(
                    $"rail override {link.Kuid}: source style run changed");
            Vector3 start = source.Vertex(link.VertexStart);
            Vector3 end = source.Vertex(link.VertexStart + link.VertexCount - 1);
            float d0 = MathF.Sqrt(MathF.Pow(start.X - link.StartXz[0], 2) +
                                  MathF.Pow(start.Z - link.StartXz[1], 2));
            float d1 = MathF.Sqrt(MathF.Pow(end.X - link.EndXz[0], 2) +
                                  MathF.Pow(end.Z - link.EndXz[1], 2));
            if (d0 > 0.25f || d1 > 0.25f)
                throw new InvalidDataException(
                    $"rail override {link.Kuid}: source endpoints changed");
            if (!forced.TryGetValue(cls, out HashSet<int>? selected))
                forced[cls] = selected = new HashSet<int>();
            int count = 0;
            for (int e = 0; e < source.EdgeCount; e++)
            {
                int a = (int)source.Edges[e * 2];
                int b = (int)source.Edges[e * 2 + 1];
                if (a >= link.VertexStart && b >= link.VertexStart &&
                    a < link.VertexStart + link.VertexCount &&
                    b < link.VertexStart + link.VertexCount)
                {
                    selected.Add(e);
                    count++;
                }
            }
            if (count != link.VertexCount - 1)
                throw new InvalidDataException(
                    $"rail override {link.Kuid}: expected " +
                    $"{link.VertexCount - 1} edges, found {count}");
        }

        foreach (LinkVerdict verdict in assets.LinkVerdicts)
        {
            if (!seenHandles.Add(verdict.Handle))
                throw new InvalidDataException(
                    $"linkVerdicts: handle {verdict.Handle} appears twice");
            LinkHandle? handle = null;
            foreach (LinkHandle h in assets.LinkHandles)
                if (h.Handle == verdict.Handle)
                {
                    handle = h;
                    break;
                }
            if (handle is null)
                throw new InvalidDataException(
                    $"linkVerdicts {verdict.Handle}: no such raw handle in " +
                    "link_handles.json");
            string verdictKind = verdict.Verdict.ToLowerInvariant();
            if (verdictKind is not ("rail" or "keep" or "drive"))
                throw new InvalidDataException(
                    $"linkVerdicts {verdict.Handle}: verdict '{verdict.Verdict}' " +
                    "is not rail, keep or drive");
            if (handle.Class != verdict.Class || handle.Kuid != verdict.Kuid)
                throw new InvalidDataException(
                    $"linkVerdicts {verdict.Handle}: authored identity changed " +
                    $"(raw {handle.Class} {handle.Kuid}, verdict " +
                    $"{verdict.Class} {verdict.Kuid})");
            EndpointGuard(verdict.Handle, "endA", verdict.EndA, handle.A);
            EndpointGuard(verdict.Handle, "endB", verdict.EndB, handle.B);
            (byte cls, TrackData? source, List<SplineStyleRun> styles) =
                SourceOf(verdict.Class);
            if (source is null)
                throw new InvalidDataException(
                    $"linkVerdicts {verdict.Handle}: class {verdict.Class} has " +
                    "no source bin in this map");
            int[] edges = ResolveLinkSourceEdges(verdict.Handle, source, styles,
                handle);
            var binding = new LinkBinding
            {
                Handle = verdict.Handle,
                Class = verdict.Class,
                Kuid = verdict.Kuid,
                Verdict = verdictKind,
                SourceEdges = edges,
            };
            Dictionary<byte, HashSet<int>> target =
                verdictKind == "keep" ? blocked : forced;
            if (!target.TryGetValue(cls, out HashSet<int>? set))
                target[cls] = set = new HashSet<int>();
            foreach (int e in edges)
                set.Add(e);
            // report 51: "drive" is drivable but keeps its authored mesh; the
            // union edge set is marked so the renderer leaves the source run
            // visible instead of dressing it as rail (vanilla renders the
            // link's own style KUID - report 41).
            if (verdictKind == "drive")
            {
                if (!driveOnly.TryGetValue(cls, out HashSet<int>? drive))
                    driveOnly[cls] = drive = new HashSet<int>();
                foreach (int e in edges)
                    drive.Add(e);
            }
            bindings.Add(binding);
        }
        // Explicit with no overrides is valid: corrected native records may
        // already contain the complete railway. Non-rail edges remain blocked.

        var data = new List<TrackData>();
        var classes = new List<byte>();
        void Add(TrackData? extra, byte cls)
        {
            if (extra is { VertexCount: > 0, EdgeCount: > 0 })
            {
                data.Add(extra);
                classes.Add(cls);
            }
        }
        Add(assets.Roads, 1);
        Add(assets.Fences, 2);
        Add(assets.Wires, 3);
        Add(assets.Trees, 4);
        var network = data.Count == 0
            ? new TrackNetwork(assets.Track, smoothSampling, assets, false)
            : new TrackNetwork(assets.Track, data, classes, smoothSampling,
                forced, blocked, assets.ExplicitConnectorPolicy, bindings,
                driveOnly, assets);
        return FinishSimNetwork97f11(assets, network);
    }

    private static TrackNetwork FinishSimNetwork97f11(SceneAssets assets, TrackNetwork network)
    {
        network._silentRail=new bool[network.EdgeCount];
        var silentVertices=new bool[assets.Track.VertexCount];
        foreach(var run in assets.TrackStyles)
            if(assets.SplineAssets.TryGetValue(run.Kuid,out var profile) && profile.Silent)
                Array.Fill(silentVertices,true,run.VertexStart,run.VertexCount);
        for(int edge=0;edge<assets.Track.EdgeCount;edge++)
            network._silentRail[edge]=silentVertices[assets.Track.Edges[edge*2]];
        network.AuthoredRoute=assets.AuthoredRoute;
        network.AuthoredTerrain=assets.AuthoredTerrain;
        network.BindDriverMapVisibility98(assets);
        NativeSourceSplineGeometry.BindNetwork(assets, network);
        return network;
    }

    private static void EndpointGuard(uint handle, string which, float[] expected,
        float[] actual)
    {
        if (expected.Length != 3 || actual.Length != 3)
            throw new InvalidDataException(
                $"linkVerdicts {handle}: {which} is not a 3-vector");
        float d = MathF.Sqrt(MathF.Pow(expected[0] - actual[0], 2) +
                             MathF.Pow(expected[1] - actual[1], 2) +
                             MathF.Pow(expected[2] - actual[2], 2));
        if (d > 0.25f)
            throw new InvalidDataException(
                $"linkVerdicts {handle}: {which} moved {d:F3} m from the " +
                "authored record (endpoint guard)");
    }

    /// <summary>report 42: resolve a raw handle to its source-bin edges using
    /// the record's own class (rail -> track.bin). Public for the link audit
    /// and the targeted passage checks; the caller gets the raw record back
    /// for its endpoint guards.</summary>
    public static int[] ResolveHandleSourceEdges(SceneAssets assets, uint handle,
        out LinkHandle record) => ResolveHandleSourceEdges(assets,handle,out record,null);

    internal static string ImportedSplineBaseStyle98(string wire)
    {
        int separator = wire.IndexOf(':');
        if (separator <= 0 || !int.TryParse(wire.AsSpan(0, separator),
            System.Globalization.NumberStyles.AllowLeadingSign,
            System.Globalization.CultureInfo.InvariantCulture, out int packedUser))
            return wire;
        var key = new Surveyor.Native.SurveyorNativeKuid(0, unchecked((uint)packedUser));
        return FormattableString.Invariant($"{key.User}{wire[separator..]}");
    }

    public static int[] ResolveHandleSourceEdges(SceneAssets assets, uint handle,
        out LinkHandle record, SourceLinkEdgeIndex88? index88)
    {
        record = index88?.Find(assets,handle)!;
        if(index88 is null)
            foreach (LinkHandle h in assets.LinkHandles)
                if (h.Handle == handle)
                {
                    record = h;
                    break;
                }
        if (record is null)
            throw new InvalidDataException(
                $"handle {handle}: not in link_handles.json");
        if(assets.SourceLinkPaths.TryGetValue(handle,out int[]? authored))
        {
            var source=record.Class switch {"rail"=>assets.Track,"road"=>assets.Roads,"fence"=>assets.Fences,"wire"=>assets.Wires,"trees"=>assets.Trees,_=>null};
            if(source is null||authored.Length<2||authored.Any(v=>v<0||v>=source.VertexCount))
                throw new InvalidDataException($"handle {handle}: invalid authored source path");
            Vector3 a=new(record.A[0],record.A[1],record.A[2]),b=new(record.B[0],record.B[1],record.B[2]);
            bool forward=(source.Vertex(authored[0])-a).Length<.01f && (source.Vertex(authored[^1])-b).Length<.01f;
            bool reverse=(source.Vertex(authored[0])-b).Length<.01f && (source.Vertex(authored[^1])-a).Length<.01f;
            if(!forward&&!reverse)throw new InvalidDataException($"handle {handle}: authored path endpoint mismatch");
            var styles=record.Class switch {"rail"=>assets.TrackStyles,"road"=>assets.RoadStyles,"fence"=>assets.FenceStyles,"wire"=>assets.WireStyles,"trees"=>assets.TreeStyles,_=>new List<SplineStyleRun>()};
            Dictionary<(int,int),int> pairs;
            string?[] styleAt;
            if(index88 is not null)(pairs,styleAt)=index88.For(source,styles);
            else
            {
                pairs=new();styleAt=new string?[source.VertexCount];
                foreach(var run in styles)
                    for(int v=run.VertexStart;v<run.VertexStart+run.VertexCount;v++)styleAt[v]=run.Kuid;
                for(int e=0;e<source.EdgeCount;e++){int x=(int)source.Edges[2*e],y=(int)source.Edges[2*e+1];pairs[(Math.Min(x,y),Math.Max(x,y))]=e;}
            }
            // Portable style runs contain only the two base KUID words. The
            // admitted asset still has to match the exact saved revision.
            string exactStyle = record.Kuid, sourceStyle = exactStyle;
            if (assets.SplineAssets.TryGetValue(exactStyle, out var imported) &&
                imported.UsesImportedSplineRoles98 && imported.Class == record.Class &&
                imported.Kuid == exactStyle)
                sourceStyle = ImportedSplineBaseStyle98(exactStyle);
            bool MatchesSourceStyle(string? style) => style == exactStyle || style == sourceStyle;
            var resolved=new List<int>();float length=0;
            for(int i=1;i<authored.Length;i++)
            {
                int x=authored[i-1],y=authored[i];float segment=(source.Vertex(x)-source.Vertex(y)).Length;
                if(segment<1e-5f)continue;
                if(!MatchesSourceStyle(styleAt[x])||!MatchesSourceStyle(styleAt[y]))
                    throw new InvalidDataException($"handle {handle}: authored path style mismatch");
                if(!pairs.TryGetValue((Math.Min(x,y),Math.Max(x,y)),out int edge))
                    throw new InvalidDataException($"handle {handle}: authored path has no source edge {x}/{y}");
                resolved.Add(edge);length+=segment;
            }
            // An exact collapsed source link owns socket IDs but no edges.
            // Rail admission is supplied by the authenticated carried curve.
            if (record.LengthM == 0 && (record.Class == "road" || record.IsCollapsedRailConnector98))
            {
                if(resolved.Count==0 && a==b &&
                    authored.All(v=>source.Vertex(v)==a && MatchesSourceStyle(styleAt[v])))
                    return Array.Empty<int>();
                throw new InvalidDataException($"handle {handle}: zero-length source path is not exactly collapsed");
            }
            if(resolved.Count==0 || MathF.Abs(length-record.LengthM)>MathF.Max(1f,record.LengthM*.1f))
                throw new InvalidDataException($"handle {handle}: authored path length mismatch");
            return resolved.ToArray();
        }
        return record.Class switch
        {
            "rail" => ResolveLinkSourceEdges(handle, assets.Track,
                assets.TrackStyles, record),
            "road" => ResolveLinkSourceEdges(handle, assets.Roads!,
                assets.RoadStyles, record),
            "fence" => ResolveLinkSourceEdges(handle, assets.Fences!,
                assets.FenceStyles, record),
            "wire" => ResolveLinkSourceEdges(handle, assets.Wires!,
                assets.WireStyles, record),
            "trees" => ResolveLinkSourceEdges(handle, assets.Trees!,
                assets.TreeStyles, record),
            _ => throw new InvalidDataException(
                $"handle {handle}: class '{record.Class}' is unknown"),
        };
    }

    /// <summary>
    /// report 42: bind a raw handle to its source-bin edges. The endpoints are
    /// located by world position (0.75 m), then the link path is the BFS chain
    /// between them over edges whose style run carries the record's KUID. The
    /// found path length must match the authored link length, so a shortcut
    /// through a neighbouring same-KUID link fails loud. TLTR vertex offsets
    /// are never used as identity.</summary>
    private static int[] ResolveLinkSourceEdges(uint handle, TrackData source,
        List<SplineStyleRun> styles, LinkHandle record)
    {
        int[] runAt = new int[source.VertexCount];
        int run = 0;
        for (int v = 0; v < source.VertexCount; v++)
        {
            while (run < styles.Count &&
                   v >= styles[run].VertexStart + styles[run].VertexCount)
                run++;
            runAt[v] = run;
        }
        int[] nearA = NearbyVertices(source, record.A, 0.75f);
        int[] nearB = NearbyVertices(source, record.B, 0.75f);
        if (nearA.Length == 0 || nearB.Length == 0)
            throw new InvalidDataException(
                $"linkVerdicts {handle}: no source vertex at " +
                $"{record.A[0]:F2},{record.A[1]:F2},{record.A[2]:F2} or " +
                $"{record.B[0]:F2},{record.B[1]:F2},{record.B[2]:F2} " +
                $"({record.Class} {record.Kuid})");
        bool Eligible(int e)
        {
            int a = (int)source.Edges[e * 2];
            int b = (int)source.Edges[e * 2 + 1];
            return runAt[a] < styles.Count && runAt[b] < styles.Count &&
                   styles[runAt[a]].Kuid == record.Kuid &&
                   styles[runAt[b]].Kuid == record.Kuid;
        }
        var adj = new List<int>[source.VertexCount];
        for (int v = 0; v < adj.Length; v++)
            adj[v] = new List<int>(2);
        for (int e = 0; e < source.EdgeCount; e++)
            if (Eligible(e))
            {
                adj[(int)source.Edges[e * 2]].Add(e);
                adj[(int)source.Edges[e * 2 + 1]].Add(e);
            }
        // Several styles duplicate the same authored knot in separate TLTR
        // runs. A globally nearest vertex can belong to the neighbouring
        // style, so seed/finish only on vertices with this link's KUID edges.
        int[] starts = nearA.Where(v => adj[v].Count > 0).ToArray();
        var targets = nearB.Where(v => adj[v].Count > 0).ToHashSet();
        float NearestEligible(float[] point) => Enumerable.Range(0, source.VertexCount)
            .Where(v => adj[v].Count > 0)
            .Select(v => Vector3.Distance(source.Vertex(v),
                new Vector3(point[0], point[1], point[2])))
            .DefaultIfEmpty(float.PositiveInfinity).Min();
        if (starts.Length == 0 || targets.Count == 0)
            throw new InvalidDataException(
                $"linkVerdicts {handle}: no same-KUID source edge at an authored endpoint ({record.Kuid}); " +
                $"A={starts.Length}/{nearA.Length} nearest {NearestEligible(record.A):F2}m, " +
                $"B={targets.Count}/{nearB.Length} nearest {NearestEligible(record.B):F2}m");
        var prevEdge = new int[source.VertexCount];
        Array.Fill(prevEdge, -2);
        var queue = new Queue<int>();
        foreach (int start in starts)
        {
            queue.Enqueue(start);
            prevEdge[start] = -1;
        }
        int vb = -1;
        while (queue.Count > 0 && vb < 0)
        {
            int v = queue.Dequeue();
            if (targets.Contains(v))
            {
                vb = v;
                break;
            }
            foreach (int e in adj[v])
            {
                int far = (int)source.Edges[e * 2] == v
                    ? (int)source.Edges[e * 2 + 1]
                    : (int)source.Edges[e * 2];
                if (prevEdge[far] != -2)
                    continue;
                prevEdge[far] = e;
                queue.Enqueue(far);
            }
        }
        if (vb < 0)
            throw new InvalidDataException(
                $"linkVerdicts {handle}: no same-KUID path between the " +
                $"authored endpoints ({record.Kuid})");
        var path = new List<int>();
        int seed = vb;
        for (int v = vb; prevEdge[v] != -1;)
        {
            int e = prevEdge[v];
            path.Add(e);
            int a = (int)source.Edges[e * 2];
            int b = (int)source.Edges[e * 2 + 1];
            v = a == v ? b : a;
            seed = v;
        }
        path.Reverse();
        // report 45: a junction pass-through knot can sit one short edge
        // (0.36-0.57 m) from its adjacent tessellation vertex, and the
        // multi-source BFS then seeds/targets one edge inside the authored
        // endpoint. Walk each end back while an eligible edge moves strictly
        // closer to the endpoint and stays inside the 0.75 m snap, so the
        // resolved path spans the full link and shares union vertices with
        // the neighbouring links (selftest passage + --passage-test walk).
        void SnapAt(int vertex, float[] target, bool prepend)
        {
            var t = new Vector3(target[0], target[1], target[2]);
            while (Vector3.Distance(source.Vertex(vertex), t) > 0.05f)
            {
                int best = -1, bestFar = -1;
                float bestD = Vector3.Distance(source.Vertex(vertex), t);
                foreach (int e in adj[vertex])
                {
                    int far = (int)source.Edges[e * 2] == vertex
                        ? (int)source.Edges[e * 2 + 1]
                        : (int)source.Edges[e * 2];
                    float d = Vector3.Distance(source.Vertex(far), t);
                    if (d < bestD && d < 0.75f)
                    {
                        best = e;
                        bestD = d;
                        bestFar = far;
                    }
                }
                if (best < 0)
                    return;
                if (prepend)
                    path.Insert(0, best);
                else
                    path.Add(best);
                vertex = bestFar;
            }
        }
        SnapAt(seed, record.A, prepend: true);
        SnapAt(vb, record.B, prepend: false);
        float length = 0f;
        foreach (int e in path)
        {
            int a = (int)source.Edges[e * 2];
            int b = (int)source.Edges[e * 2 + 1];
            length += (source.Vertex(a) - source.Vertex(b)).Length;
        }
        float tolerance = MathF.Max(1f, record.LengthM * 0.1f);
        if (MathF.Abs(length - record.LengthM) > tolerance)
            throw new InvalidDataException(
                $"linkVerdicts {handle}: resolved source path {length:F2} m " +
                $"deviates from the authored {record.LengthM:F2} m " +
                "(same-KUID shortcut guard)");
        return path.ToArray();
    }

    private static int[] NearbyVertices(TrackData data, float[] p, float maxDistance)
    {
        var found = new List<int>();
        for (int v = 0; v < data.VertexCount; v++)
        {
            Vector3 q = data.Vertex(v);
            float d = MathF.Sqrt(MathF.Pow(q.X - p[0], 2) +
                                 MathF.Pow(q.Y - p[1], 2) +
                                 MathF.Pow(q.Z - p[2], 2));
            if (d < maxDistance)
                found.Add(v);
        }
        return found.ToArray();
    }

    public TrackData Track => _track;
    public int VertexCount => _vertices.Length;
    public int EdgeCount => _edges.Length;
    public EdgeInfo Edge(int edge) => _edges[edge];
    public int Degree(int vertex) => _degree[vertex];
    public ReadOnlySpan<int> IncidentEdges(int vertex) => _incident[vertex];
    public Vector3 Vertex(int vertex) => _vertices[vertex];

    /// <summary>True for a track.bin edge (rail/bridge-styled links); false for
    /// the union connector edges of the other spline classes.</summary>
    public bool IsRailEdge(int edge) => _edges[edge].Class == 0;

    /// <summary>A branch point: degree &gt;= 3, i.e. a real switch.</summary>
    public bool IsSwitch(int vertex) => _degree[vertex] >= 3;
    public bool IsBuilderJunction(int vertex) => _junctionNumber.ContainsKey(vertex);

    /// <summary>Display label: J&lt;n&gt; for builder junctions, v&lt;index&gt; otherwise.</summary>
    public string JunctionLabel(int vertex) =>
        _junctionNumber.TryGetValue(vertex, out int n) ? $"J{n}" : $"v{vertex}";

    /// <summary>
    /// Chord interpolation between two TLTR vertices (kept for the exporter
    /// contract and diagnostics; report 32 moved position/tangent sampling to
    /// the shared smooth centerline).
    /// </summary>
    public static Vector3 LerpSegment(Vector3 a, Vector3 b, float t) => a + (b - a) * t;

    // ------------------------------------------------------------------ sample

    public Vector3 PositionAt(TrackPose pose)
    {
        if (Turntables is { } tt && tt.IsDeckEdge(pose.Edge) &&
            tt.SampleDeck(pose.Edge, pose.S, out Vector3 deckPos, out _))
            return deckPos;
        EdgeInfo e = _edges[pose.Edge];
        if (_smooth is not null)
            return _smooth.PositionAt(pose.Edge, pose.S);
        float t = e.Length > 1e-6f ? Math.Clamp(pose.S / e.Length, 0f, 1f) : 0f;
        return LerpSegment(Vertex(e.A), Vertex(e.B), t);
    }

    /// <summary>Position at arc s along one edge (s measured from A).</summary>
    public Vector3 PositionAt(int edge, float s) =>
        PositionAt(new TrackPose { Edge = edge, S = s, Dir = 1 });

    /// <summary>Unit tangent at arc s along one edge, pointing A to B.</summary>
    public Vector3 TangentAt(int edge, float s) =>
        DirectionAt(new TrackPose { Edge = edge, S = s, Dir = 1 });

    /// <summary>Track yaw (export convention) at arc s along one edge.</summary>
    public float YawDegAt(int edge, float s) => YawDeg(TangentAt(edge, s));

    /// <summary>Pitch (renderer convention, -asin(dy)) at arc s along one edge.</summary>
    public float PitchDegAt(int edge, float s) =>
        PitchDeg(TangentAt(edge, s));

    public static float PitchDeg(Vector3 dir) =>
        MathHelper.RadiansToDegrees(-MathF.Asin(Math.Clamp(dir.Y, -1f, 1f)));

    /// <summary>Unit tangent in the pose's forward (+spine) direction: the
    /// smooth CR tangent at the pose's arc position (report 32), so a moving
    /// train's yaw/pitch are continuous across knot crossings.</summary>
    public Vector3 DirectionAt(TrackPose pose)
    {
        if (Turntables is { } tt && tt.IsDeckEdge(pose.Edge) &&
            tt.SampleDeck(pose.Edge, pose.S, out _, out Vector3 deckTangent))
            return pose.Dir > 0 ? deckTangent : -deckTangent;
        Vector3 d;
        if (_smooth is not null)
            d = _smooth.TangentAt(pose.Edge, pose.S);
        else
        {
            EdgeInfo e = _edges[pose.Edge];
            d = Vertex(e.B) - Vertex(e.A);
            d = d.LengthSquared < 1e-12f ? Vector3.UnitZ : Vector3.Normalize(d);
        }
        return pose.Dir > 0 ? d : -d;
    }

    public float YawDegAt(TrackPose pose) => YawDeg(DirectionAt(pose));

    /// <summary>Consist/track yaw convention from the export: atan2(x, -z) in GL.
    /// For vehicles this is the front-to-back direction (yaw 0 = -Z, +90 = +X);
    /// the renderer maps it onto the +Z-forward consist meshes via
    /// ConsistLayout.RenderYawDeg (the nose points opposite this yaw).</summary>
    public static float YawDeg(Vector3 dir) =>
        MathHelper.RadiansToDegrees(MathF.Atan2(dir.X, -dir.Z));

    // --------------------------------------------------------------- traversal

    /// <summary>Pose at the start of <paramref name="next"/> when entering it
    /// from <paramref name="vertex"/>, with the +spine convention preserved:
    /// moving +spine enters with +spine pointing away from the vertex, moving
    /// -spine (backing) enters with +spine pointing back through the vertex.</summary>
    private TrackPose EnterEdge(int next, int vertex, bool movingForwardSpine)
    {
        if (Turntables is { } tt &&
            tt.TryEnterEdge(next, vertex, movingForwardSpine, out TrackPose deckPose))
            return deckPose;
        EdgeInfo e = _edges[next];
        bool dirPositive = movingForwardSpine ? e.A == vertex : e.B == vertex;
        return new TrackPose
        {
            Edge = next,
            Dir = dirPositive ? (sbyte)1 : (sbyte)-1,
            S = dirPositive
                ? (movingForwardSpine ? 0f : e.Length)
                : (movingForwardSpine ? e.Length : 0f),
        };
    }

    /// <summary>
    /// Advance a pose by <paramref name="ds"/> metres along its +spine
    /// direction (negative = backing), crossing edge ends through junction
    /// branches (switch state) or degree-2 continuations. At a dead end the
    /// pose stops at the end vertex and the leftover distance is dropped
    /// (buffer stop).
    /// </summary>
    public TrackPose Advance(TrackPose pose, float ds)
    {
        float remaining = ds;
        for (int guard = 0; MathF.Abs(remaining) > 1e-6f && guard < 4096; guard++)
        {
            EdgeInfo e = _edges[pose.Edge];
            float edgeDs = remaining * pose.Dir; // signed metres toward B
            float limit = edgeDs >= 0 ? e.Length - pose.S : pose.S;
            // Landing exactly on the end vertex stays on the current edge (the
            // pose representation must not hop onto the next edge, or an
            // occupancy hold at the entry would appear crossed).
            if (MathF.Abs(edgeDs) <= limit + 1e-5f)
            {
                pose.S = Math.Clamp(pose.S + edgeDs, 0f, e.Length);
                return pose;
            }

            int vertex = edgeDs >= 0 ? e.B : e.A;
            bool movingForwardSpine = remaining > 0f;
            remaining -= (edgeDs >= 0 ? 1f : -1f) * limit * pose.Dir;
            if (!TryChooseNext(vertex, pose.Edge, out int next, out _))
            {
                pose.S = edgeDs >= 0 ? e.Length : 0f;
                return pose;
            }
            pose = EnterEdge(next, vertex, movingForwardSpine);
        }
        return pose;
    }

    /// <summary>Advance from (edge, s) travelling A to B by ds metres.</summary>
    public TrackPose Advance(int edge, float s, float ds) =>
        Advance(new TrackPose { Edge = edge, S = s, Dir = 1 }, ds);

    /// <summary>
    /// Largest part of a requested signed advance that is not blocked:
    /// simulates <see cref="Advance"/> and stops at the first edge entry whose
    /// edge satisfies <paramref name="blocked"/> (or a dead end). Used as the
    /// TrackCircuitBlock gate; the returned value keeps the sign of
    /// <paramref name="ds"/> and never exceeds its magnitude.
    /// </summary>
    public float LimitAdvance(TrackPose pose, float ds, Predicate<int> blocked)
        => LimitAdvance(pose, ds, blocked, out _);

    /// <summary>The explicit gate result distinguishes a permitted tiny
    /// distance from a partial advance ending at a closed route. Reconstructing
    /// a coupler pose can retain a positive sub-micrometre distance to that end.</summary>
    public float LimitAdvance(TrackPose pose, float ds, Predicate<int> blocked, out bool held)
    {
        held = false;
        float allowed = 0f;
        float remaining = ds;
        for (int guard = 0; MathF.Abs(remaining) > 1e-6f && guard < 4096; guard++)
        {
            EdgeInfo e = _edges[pose.Edge];
            float edgeDs = remaining * pose.Dir;
            float limit = edgeDs >= 0 ? e.Length - pose.S : pose.S;
            if (MathF.Abs(edgeDs) < limit - 1e-5f)
            {
                allowed += remaining;
                break;
            }

            int vertex = edgeDs >= 0 ? e.B : e.A;
            bool movingForwardSpine = remaining > 0f;
            float consumed = (edgeDs >= 0 ? 1f : -1f) * limit * pose.Dir;
            allowed += consumed;
            remaining -= consumed;
            if (!TryChooseNext(vertex, pose.Edge, out int next, out _))
            { held = true; break; }
            if (blocked(next))
            { held = true; break; }
            pose = EnterEdge(next, vertex, movingForwardSpine);
        }
        return Math.Clamp(allowed, MathF.Min(0f, ds), MathF.Max(0f, ds));
    }

    /// <summary>Continuation edge at a vertex from an incoming edge, honouring
    /// the junction's switch state (explicit toggle, else the automatic
    /// through-route with the dead-end-stub lookahead). False at a dead end or
    /// when every branch runs backward. Only drivable edges are considered:
    /// fence/tree/wire chains never take a train (report 29).</summary>
    public bool TryChooseNext(int vertex, int incomingEdge, out int nextEdge,
        out sbyte nextDir)
    {
        if (Turntables is { } tt)
        {
            TurntableRouting routing = tt.RouteAt(vertex, incomingEdge,
                out int turntableNext, out sbyte turntableDir, out string reason);
            if (routing == TurntableRouting.Blocked)
            {
                LastTurntableReason = reason;
                nextEdge = -1;
                nextDir = 0;
                return false;
            }
            if (routing == TurntableRouting.Forced)
            {
                LastTurntableReason = null;
                nextEdge = turntableNext;
                nextDir = turntableDir;
                return true;
            }
        }
        ReadOnlySpan<int> inc = _drivableIncident is null
            ? _incident[vertex] : _drivableIncident[vertex];
        nextEdge = -1;
        nextDir = 0;
        if (inc.Length <= 1)
            return false;
        if (inc.Length == 2)
        {
            int only = inc[0] == incomingEdge ? inc[1] : inc[0];
            if (only == incomingEdge)
                return false;
            nextEdge = only;
            nextDir = _edges[only].A == vertex ? (sbyte)1 : (sbyte)-1;
            return true;
        }

        List<int> branches = RankedBranches(vertex, incomingEdge);
        int direction = _switchDirection.TryGetValue(SwitchKey(vertex, incomingEdge),
            out int explicitDirection)
            ? explicitDirection % branches.Count
            : GetAutoDirection(vertex, incomingEdge);
        if (direction < 0)
            return false;
        nextEdge = branches[direction];
        nextDir = _edges[nextEdge].A == vertex ? (sbyte)1 : (sbyte)-1;
        return true;
    }

    /// <summary>Straightest continuation ignoring switch state (export walk
    /// semantics: `directed_path` in fix_consists_v5.py). report 28: at a
    /// junction this is the same auto rule as movement, so an export spine and
    /// the bound rake agree.</summary>
    public bool TryChooseStraightest(int vertex, int incomingEdge, out int nextEdge,
        out sbyte nextDir)
        => TryChooseNext(vertex, incomingEdge, out nextEdge, out nextDir);

    /// <summary>
    /// Automatic junction direction: the straightest branch whose forward
    /// probe does not dead-end inside <see cref="AutoLookaheadMeters"/>; the
    /// straightest forward branch when none survives; -1 (stop) when every
    /// branch runs backward. Backward branches (dot &lt;
    /// <see cref="MinForwardDot"/>) are never taken automatically.
    /// </summary>
    public int GetAutoDirection(int vertex, int incomingEdge)
    {
        long key = SwitchKey(vertex, incomingEdge);
        if (_autoDirection.TryGetValue(key, out int cached))
            return cached;

        List<int> branches = RankedBranches(vertex, incomingEdge);
        int chosen = -1;
        int fallback = -1;
        for (int i = 0; i < branches.Count; i++)
        {
            if (BranchDot(vertex, incomingEdge, branches[i]) < MinForwardDot)
                continue;
            if (fallback < 0)
                fallback = i;
            if (ProbeThrough(vertex, branches[i]))
            {
                chosen = i;
                break;
            }
        }
        if (chosen < 0)
            chosen = fallback;
        _autoDirection[key] = chosen;
        return chosen;
    }

    /// <summary>Dot product between the incoming tangent and a branch's
    /// outgoing tangent at <paramref name="vertex"/>.</summary>
    public float BranchDot(int vertex, int incomingEdge, int branchEdge)
    {
        EdgeInfo incoming = _edges[incomingEdge];
        int other = incoming.A == vertex ? incoming.B : incoming.A;
        Vector3 inDir = Vertex(vertex) - Vertex(other);
        if (inDir.LengthSquared > 1e-12f)
            inDir = Vector3.Normalize(inDir);
        EdgeInfo candidate = _edges[branchEdge];
        int far = candidate.A == vertex ? candidate.B : candidate.A;
        Vector3 outDir = Vertex(far) - Vertex(vertex);
        if (outDir.LengthSquared > 1e-12f)
            outDir = Vector3.Normalize(outDir);
        return Vector3.Dot(inDir, outDir);
    }

    /// <summary>Forward-only straight walk from a branch: true when the route
    /// continues at least <see cref="AutoLookaheadMeters"/> metres without a
    /// dead end or a backward turn.</summary>
    private bool ProbeThrough(int vertex, int firstEdge)
    {
        int prev = vertex;
        int edge = firstEdge;
        float travelled = 0f;
        for (int guard = 0; guard < 64; guard++)
        {
            travelled += _edges[edge].Length;
            if (travelled >= AutoLookaheadMeters)
                return true;
            int far = _edges[edge].A == prev ? _edges[edge].B : _edges[edge].A;
            ReadOnlySpan<int> inc = _drivableIncident is null
                ? _incident[far] : _drivableIncident[far];
            if (inc.Length <= 1)
                return false;
            if (inc.Length == 2)
            {
                int only = inc[0] == edge ? inc[1] : inc[0];
                if (only == edge)
                    return false;
                prev = far;
                edge = only;
                continue;
            }
            List<int> branches = RankedBranches(far, edge);
            int next = -1;
            foreach (int candidate in branches)
                if (BranchDot(far, edge, candidate) >= MinForwardDot)
                {
                    next = candidate;
                    break;
                }
            if (next < 0)
                return false;
            prev = far;
            edge = next;
        }
        return true;
    }

    /// <summary>
    /// Candidate continuations at a vertex for a train arriving on
    /// <paramref name="incomingEdge"/>, ordered straightest-first (smallest
    /// turn). The switch direction indexes this list; 0 = straight on.
    /// </summary>
    public List<int> Branches(int vertex, int incomingEdge) =>
        RankedBranches(vertex, incomingEdge);

    private List<int> RankedBranches(int vertex, int incomingEdge)
    {
        EdgeInfo incoming = _edges[incomingEdge];
        int other = incoming.A == vertex ? incoming.B : incoming.A;
        Vector3 inDir = Vertex(vertex) - Vertex(other);
        if (inDir.LengthSquared > 1e-12f)
            inDir = Vector3.Normalize(inDir);
        // ChainHeading walks away from the vertex; the arrival direction the
        // branch dot uses is its negation.
        Vector3 inHeading = -ChainHeading(vertex, incomingEdge);

        var ranked = new List<(float Straightness, float Heading, int Edge)>();
        ReadOnlySpan<int> inc = _drivableIncident is null
            ? _incident[vertex] : _drivableIncident[vertex];
        foreach (int e in inc)
        {
            if (e == incomingEdge)
                continue;
            EdgeInfo candidate = _edges[e];
            int far = candidate.A == vertex ? candidate.B : candidate.A;
            Vector3 outDir = Vertex(far) - Vertex(vertex);
            if (outDir.LengthSquared > 1e-12f)
                outDir = Vector3.Normalize(outDir);
            ranked.Add((Vector3.Dot(inDir, outDir),
                Vector3.Dot(inHeading, ChainHeading(vertex, e)), e));
        }
        ranked.Sort((x, y) =>
        {
            // report 55: shared turnout stubs make the immediate chord tie;
            // only than band counts as tied, then the longer chain heading
            // decides, so a real branch is never lost to an edge-id tiebreak.
            int bandX = (int)MathF.Round(x.Straightness / BranchTieBand);
            int bandY = (int)MathF.Round(y.Straightness / BranchTieBand);
            if (bandX != bandY)
                return bandY.CompareTo(bandX);
            int byHeading = y.Heading.CompareTo(x.Heading);
            return byHeading != 0 ? byHeading : x.Edge.CompareTo(y.Edge);
        });
        var result = new List<int>(ranked.Count);
        foreach ((float _, float _, int e) in ranked)
            result.Add(e);
        return result;
    }

    /// <summary>Direction of the continuation chain leaving
    /// <paramref name="vertex"/> through <paramref name="edge"/>, measured as
    /// the chord from the vertex to the point reached after walking up to
    /// <see cref="BranchHeadingMeters"/> through degree-2 vertices. Stops at
    /// the first junction, dead end or repeated edge, so it never recurses
    /// into branch ranking.</summary>
    private Vector3 ChainHeading(int vertex, int edge)
    {
        Vector3 origin = Vertex(vertex);
        int prev = vertex;
        int cur = edge;
        float travelled = 0f;
        Span<int> seen=stackalloc int[64];
        int seenCount=0;
        for (int guard = 0; guard < 64; guard++)
        {
            if(seen[..seenCount].Contains(cur))break;
            seen[seenCount++]=cur;
            EdgeInfo info = _edges[cur];
            int far = info.A == prev ? info.B : info.A;
            travelled += (Vertex(far) - Vertex(prev)).Length;
            if (travelled >= BranchHeadingMeters)
                return DirectionOrZ(Vertex(far) - origin);
            ReadOnlySpan<int> inc = _drivableIncident is null
                ? _incident[far] : _drivableIncident[far];
            if (inc.Length != 2)
                return DirectionOrZ(Vertex(far) - origin);
            int only = inc[0] == cur ? inc[1] : inc[0];
            if (only == cur)
                return DirectionOrZ(Vertex(far) - origin);
            prev = far;
            cur = only;
        }
        return DirectionOrZ(Vertex(prev) - origin);
    }

    private static Vector3 DirectionOrZ(Vector3 d) =>
        d.LengthSquared > 1e-12f ? Vector3.Normalize(d) : Vector3.UnitZ;

    private long SwitchKey(int vertex, int incomingEdge) =>
        ((long)vertex << 32) | (uint)incomingEdge;

    /// <summary>Live switch direction: the explicit toggle when one was made,
    /// else the automatic through-route (straightest branch that does not
    /// dead-end within the lookahead; -1 = no forward branch).</summary>
    public int GetSwitchDirection(int vertex, int incomingEdge) =>
        _switchDirection.TryGetValue(SwitchKey(vertex, incomingEdge), out int d)
            ? d
            : GetAutoDirection(vertex, incomingEdge);

    public void SetSwitchDirection(int vertex, int incomingEdge, int direction)
    {
        int count = BranchCount(vertex);
        if (count < 1)
            return;
        _switchDirection[SwitchKey(vertex, incomingEdge)] =
            ((direction % count) + count) % count;
        RoutingRevision83++;
    }

    /// <summary>ToggleJunction analogue: cycle to the next branch. Returns the
    /// new direction index, or -1 at a vertex without branches.</summary>
    public int ToggleJunction(int vertex, int incomingEdge)
    {
        int count = BranchCount(vertex);
        if (count < 1)
            return -1;
        int next = ((GetSwitchDirection(vertex, incomingEdge) + 1) % count + count) % count;
        _switchDirection[SwitchKey(vertex, incomingEdge)] = next;
        RoutingRevision83++;
        return next;
    }

    /// <summary>JunctionBase.SwitchForTrain analogue: point the junction at the
    /// branch a train will take; the state then persists for every follower.</summary>
    public void SwitchForTrain(int vertex, int incomingEdge, int branchIndex) =>
        SetSwitchDirection(vertex, incomingEdge, branchIndex);

    /// <summary>State label for the HUD: "straight" for branch 0, else "branch k/n".</summary>
    public string SwitchLabel(int vertex, int incomingEdge)
    {
        int count = Math.Max(1, BranchCount(vertex));
        int d = GetSwitchDirection(vertex, incomingEdge);
        return d == 0 ? "straight" : $"branch {d}/{count}";
    }

    /// <summary>Drivable continuations at a vertex (incoming edge excluded).
    /// The switch direction indexes this count.</summary>
    private int BranchCount(int vertex)
    {
        ReadOnlySpan<int> inc = _drivableIncident is null
            ? _incident[vertex] : _drivableIncident[vertex];
        return inc.Length - 1;
    }

    /// <summary>
    /// Distance from a pose to the next branch vertex ahead in the given travel
    /// direction (+1/-1 in spine terms), walking the same continuations the
    /// train will take, with the edge that arrives at the branch. Returns +inf
    /// when no branch lies ahead; the reached vertex is exposed at a dead end.
    /// </summary>
    public float DistanceToNextSwitch(TrackPose pose, int travelSign,
        out int junctionVertex, out int incomingEdge)
    {
        TrackPose p = pose;
        float distance = 0f;
        junctionVertex = -1;
        incomingEdge = -1;
        for (int guard = 0; guard < 4096; guard++)
        {
            EdgeInfo e = _edges[p.Edge];
            bool forwardEdge = travelSign * p.Dir > 0;
            float toEnd = forwardEdge ? e.Length - p.S : p.S;
            int vertex = forwardEdge ? e.B : e.A;
            distance += toEnd;
            if (IsSwitch(vertex))
            {
                junctionVertex = vertex;
                incomingEdge = p.Edge;
                return distance;
            }
            if (!TryChooseNext(vertex, p.Edge, out int next, out _))
            {
                junctionVertex = vertex;
                incomingEdge = p.Edge;
                return float.PositiveInfinity;
            }
            p = EnterEdge(next, vertex, travelSign > 0);
        }
        return float.PositiveInfinity;
    }

    // -------------------------------------------------------------- projection

    /// <summary>Nearest edge (over the whole network, or rail edges only) to a
    /// world point.</summary>
    public (float Distance, TrackPose Pose) Project(Vector3 point,
        bool railOnly = false)
    {
        float bestDistance = float.MaxValue;
        TrackPose best = default;
        for (int e = 0; e < _edges.Length; e++)
        {
            if (railOnly && _edges[e].Class != 0)
                continue;
            (float distance, float s) = ProjectOnEdge(e, point);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = new TrackPose
                {
                    Edge = e,
                    S = s,
                    Dir = 1, // caller orients the pose from a reference direction
                };
            }
        }
        return (bestDistance, best);
    }

    /// <summary>Perpendicular projection of a world point onto one edge (the
    /// smooth curve, report 32: positions must project onto what is drawn).</summary>
    public (float Distance, float S) ProjectOnEdge(int edge, Vector3 point)
    {
        if (Turntables is { } tt && tt.IsDeckEdge(edge) &&
            tt.ProjectDeck(edge, point, out float deckDistance, out float deckS))
            return (deckDistance, deckS);
        if (_smooth is not null)
            return _smooth.Project(edge, point);
        Vector3 a = Vertex(_edges[edge].A);
        Vector3 b = Vertex(_edges[edge].B);
        Vector3 ab = b - a;
        float lengthSq = ab.LengthSquared;
        float t = lengthSq > 1e-9f
            ? Math.Clamp(Vector3.Dot(point - a, ab) / lengthSq, 0f, 1f)
            : 0f;
        Vector3 projection = LerpSegment(a, b, t);
        return ((point - projection).Length, t * _edges[edge].Length);
    }
}
