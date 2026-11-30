namespace TrainzLab.Engine;

/// <summary>Original 0x607c1c local object lookup. The registry supplies its
/// intrusive first/last/next/previous links and object coordinates. This
/// Inputs belong to one registry domain; handles are local to that domain. This
/// component owns selection, strict position tests and coordinate publication;
/// it does not create or sort registry membership.</summary>
public sealed class NativeTrackObjectLookup(INativeTrackRoute route,
    Func<int, NativeTrackObjectLookup.Node> nodeAt,
    Func<string, NativeTrackObjectLookup.Entry> entryAt)
{
    public NativeTrackObjectLookup(INativeTrackRoute route,
        IReadOnlyDictionary<int, Node> nodes,IReadOnlyDictionary<string, Entry> entries)
        :this(route,id=>nodes[id],id=>entries[id]) { }
    public readonly record struct Node(string? First, string? Last);
    public readonly record struct Entry(NativeTrackCoordinate Coordinate,
        bool HasRegistry, string? Next, string? Previous);
    public readonly record struct Result(string? ObjectId,
        NativeTrackCoordinate Coordinate, bool HasRegistry)
    {
        public bool Found => ObjectId is not null;
    }

    private float Position(NativeTrackCoordinate coordinate, bool hasRegistry)
    {
        if (!hasRegistry || !route.TryLength(coordinate.Edge, out float length)) return 0f;
        return coordinate.Flipped ? coordinate.Distance : length - coordinate.Distance;
    }

    public Result Next(int nodeId, NativeTrackCoordinate coordinate,
        bool hasRegistry, bool direction, string? previousObject)
    {
        var node = nodeAt(nodeId);
        string? candidate;
        if (previousObject is not null)
        {
            var previous = entryAt(previousObject);
            bool sameNode = previous.HasRegistry &&
                route.TryLength(previous.Coordinate.Edge, out _) &&
                previous.Coordinate.Edge == nodeId;
            candidate = sameNode ? (direction ? previous.Next : previous.Previous)
                : (direction ? node.First : node.Last);
        }
        else
        {
            float position = Position(coordinate, hasRegistry);
            candidate = direction ? node.First : node.Last;
            while (candidate is not null)
            {
                var entry = entryAt(candidate);
                float otherPosition = Position(entry.Coordinate, entry.HasRegistry);
                // Equality skips the object. Unordered comparisons do not skip.
                if (!(direction ? position >= otherPosition : position <= otherPosition)) break;
                candidate = direction ? entry.Next : entry.Previous;
            }
        }
        if (candidate is null) return new(null, coordinate, hasRegistry);
        var selected = entryAt(candidate);
        return new(candidate, selected.Coordinate, selected.HasRegistry);
    }
}
