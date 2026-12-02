using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>One authored junction from the scene's own trackside_scripts.json.
///
/// The junction rows are the join the port was missing: `host.knot` is the AUTHORED knot id
/// (the same key the authored route's selected-branch store uses), `host.junction_node` and
/// `host.incident_edges` identify the fitted switch, and `world_pos` is the authored world
/// position used to bind the two domains. The port previously dropped these records because
/// they carry no `source_handle`; they do carry the authored knot, so they are a real
/// producer, not an inference from a name.</summary>
public sealed record NativeJunctionRecord(string Id, int JunctionNode, uint Knot,
    int[] IncidentEdges, Vector3 WorldPosition);

public sealed record NativeJunctionSourceResult(
    IReadOnlyList<NativeJunctionRecord> Records,
    int Refused,
    IReadOnlyList<string> RefusalReasons);

public static class NativeJunctionSources
{
    public static NativeJunctionSourceResult Load(SceneAssets assets,AuthoredRouteData route)
    {
        if(assets.NativeRemainingPlan93 is null)return Load(NativeEffectiveMetadata93.DirectoryFor(assets),route);
        var plan = NativeEffectiveMetadata93.Require(assets);
        if (assets.NativeCompletion93 is null)
        {
            // The metadata-only Classic playtest already admitted the original
            // topology. Its route/session junction actors are unchanged.
            if (!ReferenceEquals(route, assets.AuthoredRoute) || !assets.HasVerifiedRouteOnlyPopulation98 ||
                new[] { "route/mapfile.trk", "session/profile.trk", "route/mapfile.obs", "session/profile.obs" }
                    .Any(member => plan.Source.OriginalHashes[member] != plan.Source.Hashes[member]))
                throw new InvalidDataException("The edited scene requires its completed junction topology.");
            return Load(NativeEffectiveMetadata93.DirectoryFor(assets), route);
        }
        var current = NativeCompletionBindings93.Require(assets);
        if(!ReferenceEquals(route,current.Geometry.Source))throw new InvalidDataException("Current junction metadata borrowed another allocated source topology.");
        // Current fitted/source topology already owns the exact knot mapping.
        // Do not reload original junction rows or perform a nearest-world join.
        return new(current.JunctionRecords,0,Array.Empty<string>());
    }
    /// <summary>Load the authored junction records for one map. A junction whose host.knot is
    /// not an authored route knot cannot be translated into an authored branch: it is refused
    /// by name (and counted), never mapped to a nearby knot. The remaining records are real.</summary>
    public static NativeJunctionSourceResult Load(string mapDirectory,
        AuthoredRouteData route)
    {
        ArgumentException.ThrowIfNullOrEmpty(mapDirectory);
        ArgumentNullException.ThrowIfNull(route);
        if (HighlandTrackTargets98.IsMap(mapDirectory)) return HighlandJunctionTopology98.Load(mapDirectory, route);
        string path = Path.Combine(mapDirectory, TracksideObjectSource.FileName);
        if (!File.Exists(path))
            throw new FileNotFoundException(
                "Map '" + mapDirectory + "' ships no " + TracksideObjectSource.FileName + ".", path);
        using var doc = JsonDocument.Parse(File.ReadAllBytes(path));
        var list = new List<NativeJunctionRecord>();
        var refused = new List<string>();
        var authoredJunctions = route.Knots.Values
            .Where(knot => knot.Handles.Count(handle => handle != uint.MaxValue) >= 3)
            .Select(knot => (knot.Id, Position: AuthoredWorldPoint(knot))).ToArray();
        foreach (JsonElement row in doc.RootElement.GetProperty("objects").EnumerateArray())
        {
            if (!row.TryGetProperty("kind", out var kind) || kind.GetString() != "junction")
                continue;
            string id = row.TryGetProperty("id", out var idRow) ? idRow.GetString() ?? "" : "";
            if (!row.TryGetProperty("host", out var host) || host.ValueKind != JsonValueKind.Object)
            {
                refused.Add("authored junction '" + id + "' has no host record (knot/node)");
                continue;
            }
            if (!host.TryGetProperty("knot", out var knotRow) ||
                knotRow.ValueKind != JsonValueKind.Number)
            {
                refused.Add("authored junction '" + id + "' has no authored knot id");
                continue;
            }
            uint knot = knotRow.GetUInt32();
            int node = host.TryGetProperty("junction_node", out var nodeRow) &&
                       nodeRow.ValueKind == JsonValueKind.Number
                ? nodeRow.GetInt32() : -1;
            var edges = new List<int>();
            if (host.TryGetProperty("incident_edges", out var edgeRows) &&
                edgeRows.ValueKind == JsonValueKind.Array)
                foreach (JsonElement edge in edgeRows.EnumerateArray())
                    if (edge.ValueKind == JsonValueKind.Number) edges.Add(edge.GetInt32());
            Vector3 position = default;
            if (row.TryGetProperty("world_pos", out var pos) && pos.ValueKind == JsonValueKind.Array)
                position = new Vector3(pos[0].GetSingle(), pos[1].GetSingle(), pos[2].GetSingle());
            // Older exports put the fitted vertex ID in host.knot. Those are
            // different identity domains, even when that integer exists in both.
            // Bind only an unambiguous original junction at the same serialized
            // position (1 cm permits the export's 3-decimal rounding). Never use
            // a broad nearest-knot guess. All 135 shipped records satisfy this.
            var matches = authoredJunctions.Where(knot => (knot.Position - position).Length <= .01f).ToList();
            if (matches.Count != 1)
            {
                refused.Add($"junction '{id}' fitted knot field {knot} has {matches.Count} authored junctions within 1 cm at {position}");
                continue;
            }
            knot = matches[0].Id;
            list.Add(new NativeJunctionRecord(id, node, knot, edges.ToArray(), position));
        }
        return new NativeJunctionSourceResult(list, refused.Count, refused);
    }

    private static Vector3 AuthoredWorldPoint(NativePortKnot knot) => new(
        knot.Point.Position.X + (short)knot.Point.Sector * 720f,
        knot.Point.Position.Z,
        -knot.Point.Position.Y - (short)(knot.Point.Sector >> 16) * 720f);
}

/// <summary>The authored junction refresh controller: the receiver
/// <see cref="NativeAuthoredRouteBinding.FromLiveScene"/> requires, bound as a real owner.
///
/// It does the decoded controller work with the owners the port has:
/// <list type="bullet">
/// <item>a branch change invalidates the incident authored links (0x603220's local
/// invalidation, with no subscriber observers bound) and republishes the sampling controls;</item>
/// <item>the fitted switch store the window HUD/overlay/VM read is synchronised to the authored
/// branch by matching directions at the mapped junction vertex (the junction record's
/// world position binds the authored knot to that vertex);</item>
/// <item>a fitted switch change (window/HUD/VM lever) publishes the matching authored branch, so
/// the native traversal follows the switch state the player actually commanded.</item>
/// </list>
/// A junction that cannot be bound or a direction that has no authored candidate is refused by
/// name and counted; nothing is guessed into a branch.
/// </summary>
public sealed partial class NativeJunctionController
{
    /// <summary>Serialized junction positions round to millimetres. Bind the exact colocated
    /// vertex within 1 cm; the broad display-name radius is not an identity join.</summary>
    public const float VertexMatchRadius = .01f;

    private readonly NativeAuthoredRouteBinding route;
    private readonly IReadOnlyList<NativeJunctionRecord> records;
    private readonly Func<TrackNetwork?> network;
    private AuthoredRouteData Source => _assets?.AuthoredRoute ?? route.Source;
    private readonly Dictionary<int, NativeJunctionRecord> byVertex = [];
    private readonly Dictionary<uint, NativeJunctionRecord> byKnot = [];
    private bool mapped;

    public int Mapped { get; private set; }
    public int Unmapped { get; private set; }
    public int BranchPublications { get; private set; }
    /// <summary>Incident authored links whose sampling controls the refresh invalidated.</summary>
    public int InvalidatedLinks { get; private set; }
    public int FittedSynchronisations { get; private set; }
    public int Refusals { get; private set; }
    public List<string> RefusalReasons { get; } = [];

    public NativeJunctionController(NativeAuthoredRouteBinding route,
        IReadOnlyList<NativeJunctionRecord> records, Func<TrackNetwork?> network,
        SceneAssets? assets = null)
    {
        this.route = route ?? throw new ArgumentNullException(nameof(route));
        this.records = records ?? throw new ArgumentNullException(nameof(records));
        this.network = network ?? throw new ArgumentNullException(nameof(network));
        _assets = assets;
        foreach (var record in records) byKnot[record.Knot] = record;
        _initialBranches = records.ToDictionary(r => r.Knot, r => route.Catalog.Branch(r.Knot));
    }

    public IReadOnlyList<NativeJunctionRecord> Records => records;
    public IEnumerable<int> MappedVertices { get { MapVertices(); return byVertex.Keys; } }

    /// <summary>The authored branch currently published for one knot.</summary>
    public sbyte Branch(uint knot) => route.Catalog.Branch(knot);

    /// <summary>Cycle the authored branch through the real owner (0x4e3b8c). The refresh
    /// receiver below is this controller, so the curve invalidation and the fitted switch
    /// synchronisation are part of the same operation.</summary>
    public sbyte Cycle(uint knot)
    {
        if (!route.Source.Knots.ContainsKey(knot))
            throw new InvalidDataException("Knot " + knot + " is not in the authored route.");
        if (route.Junctions is null)
            throw new InvalidOperationException("The authored junction owner is not bound.");
        return route.Junctions.CycleImmediate(knot);
    }

    private void MapVertices()
    {
        if (mapped) return;
        var track = network();
        if (track is null) return;
        mapped = true;
        if (TryMapNativeCompletion93(track) || TryMapSourceRailTopology98(track)) return;
        var points = new List<(int Vertex, Vector3 Position)>();
        for (int vertex = 0; vertex < track.VertexCount; vertex++)
        {
            if (!track.IsSwitch(vertex) || track.IsVertexAlias(vertex)) continue;
            int drivable = 0;
            foreach (int edge in track.IncidentEdges(vertex))
                if (track.IsDrivable(edge)) drivable++;
            if (drivable >= 3) points.Add((vertex, track.Vertex(vertex)));
        }
        foreach (var record in records)
        {
            int best = -1;
            float bestDistance = float.MaxValue;
            foreach (var point in points)
            {
                float distance = (point.Position - record.WorldPosition).Length;
                if (distance < bestDistance) { bestDistance = distance; best = point.Vertex; }
            }
            if (best < 0 || bestDistance > VertexMatchRadius)
            {
                Unmapped++;
                continue;
            }
            byVertex[best] = record;
            Mapped++;
        }
    }

    /// <summary>0x603220 local invalidation for the knot's incident authored links. The
    /// caller's ordered handle set is the authored knot's own port list; no observer is bound
    /// in normal play, so the invalidation publishes the sampling-control rebuild only.</summary>
    public int Refresh(uint knot, sbyte branch)
    {
        _ = branch;
        var design = route.Source.Knots[knot];
        var handles = design.Handles.Where(h => h != uint.MaxValue).ToList();
        int invalidated = 0;
        if (handles.Count > 0)
        {
            var results = route.Invalidate(handles, _ => Array.Empty<NativeCurveObserver>());
            invalidated = results.Count(value => value);
        }
        BranchPublications++;
        InvalidatedLinks += invalidated;
        SynchroniseFitted(knot);
        return invalidated;
    }

    /// <summary>Publish the authored branch to the fitted switch store the HUD/overlay/VM read.
    /// The mapping is by authored/fitted direction at the mapped vertex; a vertex without a
    /// record or a direction with no candidate is counted and named.</summary>
    private void SynchroniseFitted(uint knot)
    {
        var track = network();
        if (track is null) return;
        MapVertices();
        if (!byKnot.TryGetValue(knot, out var record)) return;
        int vertex = byVertex.Where(pair => ReferenceEquals(pair.Value, record))
            .Select(pair => pair.Key).DefaultIfEmpty(-1).First();
        if (vertex < 0 || !track.IsSwitch(vertex)) return;
        var knotPorts = route.Source.Knots[knot];
        sbyte branch = route.Catalog.Branch(knot);
        ReadOnlySpan<int> incident = track.IncidentEdges(vertex);
        foreach (int incoming in incident)
        {
            var branches = track.Branches(vertex, incoming);
            if (branches.Count == 0) continue;
            // The fitted incoming edge's direction away from the vertex must match the authored
            // port the train is arriving on; only then is the switch-row key the same approach.
            uint? authoredIncoming = MatchAuthoredPort(knotPorts, vertex, track, incoming);
            if (authoredIncoming is null) continue;
            var exit = SelectExit(knotPorts, branch, authoredIncoming.Value);
            if (exit is null) continue;
            int bestDirection = -1;
            for (int direction = 0; direction < branches.Count; direction++)
            {
                if (MatchAuthoredPort(knotPorts, vertex, track, branches[direction]) == exit)
                    bestDirection = direction;
            }
            if (bestDirection < 0) continue;
            track.SetSwitchDirection(vertex, incoming, bestDirection);
            FittedSynchronisations++;
        }
    }

    /// <summary>A fitted switch change becomes the authored branch the native traversal
    /// follows. Returns false (with a named refusal recorded) when the vertex has no authored
    /// junction, the approach has no authored port, or no branch value selects the commanded
    /// fitted exit.</summary>
    public bool FittedChanged(int vertex, int incomingEdge)
    {
        var track = network();
        if (track is null) return false;
        // Compatibility receiver for an old publisher that already changed a fitted row.
        // New production callers validate/commit without this pre-mutation. A refused old
        // publication must still restore the authoritative mirror rather than leave false green.
        bool accepted = TryFittedRequest(vertex, incomingEdge,
            track.GetSwitchDirection(vertex, incomingEdge), null, out _);
        if (!accepted && byVertex.TryGetValue(vertex, out var record)) SynchroniseFitted(record.Knot);
        return accepted;
    }

    private void Refuse(string reason)
    {
        Refusals++;
        RefusalReasons.Add(reason);
    }

    /// <summary>The authored port selected for a branch value, mirroring
    /// <see cref="NativePortCurveCatalog.Neighbour"/>'s group/remaining walk without a preferred
    /// handle set (normal sessions bind an empty preferred set).</summary>
    internal static uint? SelectExit(NativePortKnot knot, sbyte branch, uint currentHandle)
    {
        int ownSlot = -1;
        for (int i = 0; i < 4; i++)
            if (knot.Handles[i] == currentHandle) ownSlot = i;
        int remaining = branch;
        uint? last = null;
        for (int i = 0; i < 4; i++)
        {
            uint handle = knot.Handles[i];
            if (handle == uint.MaxValue) continue;
            if (currentHandle != uint.MaxValue && ownSlot >= 0 && knot.Groups[i] == knot.Groups[ownSlot])
                continue;
            last = handle;
            if (remaining == 0) return handle;
            remaining--;
        }
        return ownSlot < 0 && currentHandle != uint.MaxValue ? SelectExit(knot, branch, uint.MaxValue) : last;
    }

    private uint? MatchAuthoredPort(NativePortKnot knot, int vertex, TrackNetwork track, int edge)
    {
        if (_portMatches.TryGetValue((knot.Id, vertex, edge), out uint? cached)) return cached;
        var matches = new List<uint>();
        foreach (uint handle in knot.Handles)
        {
            if (handle == uint.MaxValue) continue;
            if (_assets is not null && _assets.SourceLinkPaths.ContainsKey(handle))
            {
                if (track.TryAuthoredIncidentEdge(_assets, handle, vertex, out int sourceEdge) &&
                    sourceEdge == edge) matches.Add(handle);
                continue;
            }
            if (!Source.Links.TryGetValue(handle, out var link)) continue;
            uint far = link.Start == knot.Id ? link.End : link.Start;
            if (!Source.Knots.TryGetValue(far, out var target)) continue;
            Vector3 endpoint = KnotWorld(target);
            int currentVertex = vertex, currentEdge = edge;
            var seen = new HashSet<int>();
            for (int guard = 0; guard < 4096 && seen.Add(currentEdge); guard++)
            {
                var info = track.Edge(currentEdge);
                int nextVertex = info.A == currentVertex ? info.B : info.A;
                if ((track.Vertex(nextVertex) - endpoint).Length <= .05f)
                {
                    matches.Add(handle);
                    break;
                }
                int nextEdge = -1, count = 0;
                foreach (int incident in track.IncidentEdges(nextVertex))
                    if (incident != currentEdge && track.IsDrivable(incident))
                    { nextEdge = incident; count++; }
                if (count != 1) break;
                currentVertex = nextVertex;
                currentEdge = nextEdge;
            }
        }
        uint? result = matches.Count == 1 ? matches[0] : null;
        _portMatches[(knot.Id, vertex, edge)] = result;
        return result;
    }

    private Vector3? AuthoredExitDirection(NativePortKnot knot, uint handle)
    {
        if (!route.Source.Links.TryGetValue(handle, out var link)) return null;
        uint far = link.Start == knot.Id ? link.End : link.Start;
        if (!route.Source.Knots.TryGetValue(far, out var farKnot)) return null;
        Vector3 delta = KnotWorld(farKnot) - KnotWorld(knot);
        return delta.LengthSquared > 1e-6f ? Vector3.Normalize(delta) : null;
    }

    private Vector3 KnotWorld(NativePortKnot knot)
    {
        float east = knot.Point.Position.X + (short)knot.Point.Sector * 720f;
        float north = knot.Point.Position.Y + (short)(knot.Point.Sector >> 16) * 720f;
        return new Vector3(east, knot.Point.Position.Z, -north);
    }

    private static Vector3? FittedEdgeDirection(TrackNetwork track, int vertex, int edge)
    {
        var info = track.Edge(edge);
        int far = info.A == vertex ? info.B : info.A;
        Vector3 delta = track.Vertex(far) - track.Vertex(vertex);
        return delta.LengthSquared > 1e-6f ? Vector3.Normalize(delta) : null;
    }
}
