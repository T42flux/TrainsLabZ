namespace TrainzLab.Engine;

/// <summary>Local intrusive membership in original 0x60079c/0x607ef0 and
/// registration order in 0x4b9cfc. One registry domain owns these identities.
/// Context and listener work is requested through explicit owning services.</summary>
public sealed class NativeTrackObjectRegistry(INativeTrackRoute route,
    IReadOnlyDictionary<int, NativeTrackObjectRegistry.Node> nodes,
    IReadOnlyDictionary<string, NativeTrackObjectRegistry.Entry> entries)
{
    private readonly NativeTrackObjectLookup _lookup = new(route,NodeReader(nodes),EntryReader(entries));

    private static Func<int,NativeTrackObjectLookup.Node> NodeReader(IReadOnlyDictionary<int,Node> source)
    {
        // Production owns ordinary dictionaries of sealed rows. No callbacks
        // occur between these field reads, so resolve the row once per lookup.
        // Custom dictionaries/comparers retain their original access contract.
        if(source is Dictionary<int,Node> dictionary&&dictionary.GetType()==typeof(Dictionary<int,Node>)&&
            ReferenceEquals(dictionary.Comparer,EqualityComparer<int>.Default))
            return id=>
            {
                var value=dictionary[id];
                return new(value.First,value.Last);
            };
        return id=>new(source[id].First,source[id].Last);
    }

    private static Func<string,NativeTrackObjectLookup.Entry> EntryReader(IReadOnlyDictionary<string,Entry> source)
    {
        if(source is Dictionary<string,Entry> dictionary&&dictionary.GetType()==typeof(Dictionary<string,Entry>)&&
            (ReferenceEquals(dictionary.Comparer,EqualityComparer<string>.Default)||
             ReferenceEquals(dictionary.Comparer,StringComparer.Ordinal)))
            return id=>
            {
                var value=dictionary[id];
                return new(value.Coordinate,value.HasRegistry,value.Next,value.Previous);
            };
        return id=>new(source[id].Coordinate,source[id].HasRegistry,source[id].Next,source[id].Previous);
    }
    public IReadOnlyDictionary<int,Node> Nodes => nodes;
    public IReadOnlyDictionary<string,Entry> Entries => entries;
    public sealed class Node
    {
        public string? First { get; set; }
        public string? Last { get; set; }
        public bool HasContext { get; init; }
    }
    public sealed class Entry
    {
        public required NativeTrackCoordinate Coordinate { get; set; }
        public bool HasRegistry { get; set; }
        public string? Next { get; set; }
        public string? Previous { get; set; }
        public int? Owner { get; set; }
        public int? Registered { get; set; }
    }

    /// <summary>Query the current mutable links, including preceding publications.
    /// The lookup's records are a call-local view, never a retained stale graph.</summary>
    public NativeTrackObjectLookup.Result Lookup(int nodeId, NativeTrackCoordinate coordinate,
        bool hasRegistry, bool direction, string? previousObject)
        => _lookup.Next(nodeId, coordinate, hasRegistry, direction, previousObject);

    private float Position(Entry entry)
    {
        if (!entry.HasRegistry || !route.TryLength(entry.Coordinate.Edge, out float length)) return 0f;
        return entry.Coordinate.Flipped ? entry.Coordinate.Distance : length - entry.Coordinate.Distance;
    }

    public void Remove(int nodeId, string objectId, Action<int, bool> context)
    {
        var node = nodes[nodeId]; var entry = entries[objectId];
        if (entry.Owner == nodeId)
        {
            if (entry.Previous is { } previous) entries[previous].Next = entry.Next;
            else node.First = entry.Next;
            if (entry.Next is { } next) entries[next].Previous = entry.Previous;
            else node.Last = entry.Previous;
            entry.Owner = null; entry.Previous = null; entry.Next = null;
        }
        // The original calls this service even when the owner did not match.
        if (node.HasContext) context(nodeId, false);
    }

    public void Insert(int nodeId, string objectId, Action<int, bool> context)
    {
        var node = nodes[nodeId]; var entry = entries[objectId];
        float position = Position(entry);
        if (node.HasContext) context(nodeId, true);
        string? candidate = node.First;
        while (candidate is not null)
        {
            // ARM BLS admits <= but not unordered; NaN walks to the end.
            if (position <= Position(entries[candidate])) break;
            candidate = entries[candidate].Next;
        }
        if (candidate is not null)
        {
            var following = entries[candidate];
            entry.Next = candidate; entry.Previous = following.Previous;
            following.Previous = objectId;
            if (entry.Previous is { } previous) entries[previous].Next = objectId;
            else node.First = objectId;
        }
        else
        {
            entry.Previous = node.Last;
            if (node.Last is { } previous) entries[previous].Next = objectId;
            node.Last = objectId;
            if (node.First is null) node.First = objectId;
        }
        entry.Owner = nodeId;
    }

    public void Publish(string objectId, bool normalize,
        Action<string> phase, Action<int, bool> context, Action<string> notify)
    {
        var entry = entries[objectId];
        if (normalize && entry.HasRegistry && route.TryLength(entry.Coordinate.Edge, out float length))
        {
            float distance = entry.Coordinate.Distance;
            if (distance < 0f) entry.Coordinate = entry.Coordinate with { Distance = 0f };
            else if (!(length <= 0f) && distance > length)
                entry.Coordinate = entry.Coordinate with { Distance = length };
        }
        int? nodeId = entry.HasRegistry && nodes.ContainsKey(entry.Coordinate.Edge)
            ? entry.Coordinate.Edge : null;
        if (entry.Registered is { } previous)
        {
            phase("remove"); Remove(previous, objectId, context);
        }
        entry.Registered = nodeId;
        if (nodeId is { } current)
        {
            phase("insert"); Insert(current, objectId, context);
        }
        phase("notify"); notify(objectId);
    }
}
