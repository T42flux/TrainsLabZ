namespace TrainzLab.Engine;

/// <summary>The production producer for <c>ObjectServices.Facing</c> (native 0x5ff854).
///
/// That function is decoded as: given the iterator's current node and direction, and the
/// candidate object's own node and direction, the object faces the iterator when
/// <list type="bullet">
/// <item>both nodes are the same and the two raw directions are equal; or</item>
/// <item>the nodes are distinct, they share an authored knot, and the candidate object is
/// one of that knot's boundary members.</item>
/// </list>
/// The executed fixture (artifacts/native-geometry/track-object-facing-*) shows exactly
/// those two arms, plus the not-found arm returning false; a direction of 255 is the
/// "no direction" sentinel and never matches.
///
/// Everything below is the loaded source route, never an inferred name or a fitted pose:
/// <list type="bullet">
/// <item>nodes are the authored links, keyed by their own handle, with the authored
/// Start/End knot ids (the same keys the native query iterator walks);</item>
/// <item>boundaries are the authored knots, with the handles incident to the knot and the
/// placed objects whose authored coordinate sits at that knot end (distance from the
/// knot is within <see cref="BoundaryTolerance"/>); an object at the far end of a link is
/// not a member of the other knot;</item>
/// <item>an object's raw direction is the authored placement direction: the trackside
/// export's <c>host.facing</c> sign for signals/tracksides, the 2Ost record's saved
/// <c>forward</c> bit for speedboards, and the current authored coordinate's direction bit
/// for vehicles (the same bit the seed/continuation stores).</item>
/// </list>
/// A placed object whose authored coordinate is not a live registry entry answers
/// not-found, which is the fixture's false arm; no fitted nearest object is substituted.</summary>
public sealed class NativeAuthoredFacing
{
    /// <summary>Distance from an authored knot end (metres) at which a placed object is a
    /// boundary member of that knot. This is the authored placement tolerance, not a
    /// classification guess: a signal 25 m along a link is not at the knot.</summary>
    public const float BoundaryTolerance = 0.75f;

    private readonly IReadOnlyDictionary<uint, (uint Start, uint End)> nodes;
    private readonly IReadOnlyDictionary<uint, IReadOnlyList<string>> members;
    private readonly IReadOnlyDictionary<string, (uint Edge, byte Direction)> placed;
    private readonly Func<string, NativeTrackCoordinate?> coordinateOf;

    /// <summary>Boundary members derived from the authored knot ends. The dictionary is
    /// keyed by authored knot id; a knot with no placed object at it is absent rather than
    /// present-empty, so a caller can report the coverage.</summary>
    public IReadOnlyDictionary<uint, IReadOnlyList<string>> BoundaryMembers => members;
    /// <summary>Authored links with their authored knot pair.</summary>
    public IReadOnlyDictionary<uint, (uint Start, uint End)> Nodes => nodes;
    /// <summary>Placed object directions (raw byte), for the receipt.</summary>
    public IReadOnlyDictionary<string, (uint Edge, byte Direction)> Placed => placed;
    internal NativeTrackCoordinate? CoordinateForMap98(string id) => coordinateOf(id);
    /// <summary>Facing queries answered true, for acceptance evidence.</summary>
    public long FacingTrue { get; private set; }
    /// <summary>Facing queries answered false (including not-found).</summary>
    public long FacingFalse { get; private set; }

    public NativeAuthoredFacing(
        IReadOnlyDictionary<uint, (uint Start, uint End)> nodes,
        IReadOnlyDictionary<string, (uint Edge, byte Direction)> placed,
        IReadOnlyDictionary<uint, IReadOnlyList<string>> members,
        Func<string, NativeTrackCoordinate?> coordinateOf)
    {
        this.nodes = nodes ?? throw new ArgumentNullException(nameof(nodes));
        this.placed = placed ?? throw new ArgumentNullException(nameof(placed));
        this.members = members ?? throw new ArgumentNullException(nameof(members));
        this.coordinateOf = coordinateOf ?? throw new ArgumentNullException(nameof(coordinateOf));
    }

    /// <summary>Load the producer from the bound authored route and the objects this
    /// session places into the native registry.
    ///
    /// The route supplies the link/knot topology; <paramref name="placements"/> supplies each
    /// placed object's authored coordinate and raw direction. A placement whose link is not
    /// in the route is refused by name instead of being given a fitted coordinate.</summary>
    public static NativeAuthoredFacing FromRoute(NativeAuthoredRouteBinding route,
        IReadOnlyList<NativeAuthoredPlacement> placements,
        Func<string, NativeTrackCoordinate?> coordinateOf)
    {
        ArgumentNullException.ThrowIfNull(route);
        ArgumentNullException.ThrowIfNull(placements);
        ArgumentNullException.ThrowIfNull(coordinateOf);
        var nodes = new Dictionary<uint, (uint Start, uint End)>();
        foreach (var link in route.Source.Links.Values)
            nodes[link.Id] = (link.Start, link.End);
        // Knot ends: every incident link's authored length comes from the native authored
        // route length owner, not a tessellated length.
        var endDistance = new Dictionary<uint, float>();
        foreach (uint link in nodes.Keys)
            if (route.Route.TryLength((int)link, out float length))
                endDistance[link] = length;
        var placed = new Dictionary<string, (uint Edge, byte Direction)>(StringComparer.Ordinal);
        var members = new Dictionary<uint, List<string>>();
        void Add(uint knot, string id)
        {
            if (!members.TryGetValue(knot, out var list))
            {
                list = new List<string>();
                members[knot] = list;
            }
            if (!list.Contains(id, StringComparer.Ordinal)) list.Add(id);
        }
        foreach (var placement in placements
                     .OrderBy(p => p.Id, StringComparer.Ordinal))
        {
            if (string.IsNullOrEmpty(placement.Id))
                throw new InvalidDataException("An authored track object has no id for facing.");
            NativeTrackCoordinate coordinate = placement.Coordinate;
            if (coordinate.Edge < 0 || !route.Source.Links.ContainsKey((uint)coordinate.Edge))
                throw new InvalidDataException(
                    "Authored object '" + placement.Id + "' sits on link " +
                    coordinate.Edge + ", which is not in the authored route; " +
                    "facing cannot be resolved from a fitted coordinate.");
            if (!float.IsFinite(coordinate.Distance) || coordinate.Distance < 0f)
                throw new InvalidDataException(
                    "Authored object '" + placement.Id + "' has an invalid authored distance.");
            if (placed.ContainsKey(placement.Id))
                throw new InvalidDataException(
                    "Duplicate authored track object id '" + placement.Id + "' for facing.");
            placed[placement.Id] = ((uint)coordinate.Edge, placement.Direction);
            if (!nodes.TryGetValue((uint)coordinate.Edge, out var node)) continue;
            if (!endDistance.TryGetValue((uint)coordinate.Edge, out float linkLength)) continue;
            float fromStart = coordinate.Flipped
                ? coordinate.Distance : linkLength - coordinate.Distance;
            float fromEnd = linkLength - fromStart;
            if (MathF.Abs(fromStart) <= BoundaryTolerance) Add(node.Start, placement.Id);
            if (MathF.Abs(fromEnd) <= BoundaryTolerance) Add(node.End, placement.Id);
        }
        var frozen = members.ToDictionary(p => p.Key,
            p => (IReadOnlyList<string>)p.Value.ToArray());
        return new NativeAuthoredFacing(nodes, placed, frozen, coordinateOf);
    }

    /// <summary>The decoded 0x5ff854 test. <paramref name="state"/> is the live query
    /// iterator state: its coordinate edge is the node being walked and its direction is the
    /// raw walking direction. The candidate's coordinate and direction come from the same
    /// owners the registry publishes.</summary>
    public bool Facing(NativeTrackObjectIterator.State state, string objectId)
    {
        bool result = FacingCore(state, objectId);
        if (result) FacingTrue++; else FacingFalse++;
        return result;
    }

    private bool FacingCore(NativeTrackObjectIterator.State state, string objectId)
    {
        if (state is null || string.IsNullOrEmpty(objectId)) return false;
        int iteratorEdge = state.Coordinate.Edge;
        if (iteratorEdge < 0 || !nodes.ContainsKey((uint)iteratorEdge)) return false;
        if (coordinateOf(objectId) is not { } objectCoordinate) return false;
        if (objectCoordinate.Edge < 0 || !nodes.ContainsKey((uint)objectCoordinate.Edge)) return false;
        byte iteratorDirection = state.Direction ? (byte)1 : (byte)0;
        if (!TryDirection(objectId, objectCoordinate, out byte objectDirection)) return false;
        if (objectDirection == byte.MaxValue) return false;
        if ((uint)iteratorEdge == (uint)objectCoordinate.Edge)
            return iteratorDirection == objectDirection;
        // Distinct nodes: the two authored links must share a knot and the candidate must be
        // one of that knot's registered boundary members.
        var iteratorNode = nodes[(uint)iteratorEdge];
        var objectNode = nodes[(uint)objectCoordinate.Edge];
        uint common = uint.MaxValue;
        if (iteratorNode.Start == objectNode.Start || iteratorNode.Start == objectNode.End)
            common = iteratorNode.Start;
        else if (iteratorNode.End == objectNode.Start || iteratorNode.End == objectNode.End)
            common = iteratorNode.End;
        if (common == uint.MaxValue) return false;
        if (!members.TryGetValue(common, out var boundary)) return false;
        foreach (string member in boundary)
            if (string.Equals(member, objectId, StringComparison.Ordinal)) return true;
        return false;
    }

    private bool TryDirection(string objectId, NativeTrackCoordinate coordinate,
        out byte direction)
    {
        if (placed.TryGetValue(objectId, out var placement))
        {
            direction = placement.Direction;
            return true;
        }
        // A vehicle registry entry: the current authored coordinate's direction bit is the
        // stored travel direction (the same bit the seed/continuation carries).
        direction = coordinate.Flipped ? (byte)1 : (byte)0;
        return true;
    }

    /// <summary>The derived boundary member list for one knot, or empty when the knot has
    /// none. Used by the acceptance report; never invents a member.</summary>
    public IReadOnlyList<string> MembersOf(uint knot)
        => members.TryGetValue(knot, out var list) ? list : Array.Empty<string>();
}

/// <summary>One authored object placed into the native registry: its own authored
/// coordinate (link + distance + direction bit) and classification word. Built from the
/// loaded scene sources; a placement without an authored coordinate is not one of these.</summary>
public sealed record NativeAuthoredPlacement(string Id, NativeTrackCoordinate Coordinate,
    ulong Classification, byte Direction, float? SpeedMps);
