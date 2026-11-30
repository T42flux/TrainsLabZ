namespace TrainzLab.Engine;

/// <summary>Original 0x121794 and its four-entry boundary queue. Object type
/// flags and boundary-owner identities are registry inputs, not query results.
/// Context acquisition/listener implementations remain explicit services.</summary>
public sealed class NativeTrackObjectIterator(INativeTrackRoute route,
    Func<int, NativeTrackCoordinate, bool, bool, string?, NativeTrackObjectLookup.Result> lookup,
    IReadOnlyDictionary<string, ulong> classifications,
    IReadOnlyDictionary<int, NativeTrackObjectIterator.Node> nodes,
    IReadOnlyDictionary<uint, NativeTrackObjectIterator.Boundary> boundaries)
{
    public readonly record struct Node(uint Start, uint End, string? Context);
    public readonly record struct Boundary(string? ObjectId, string? First, string? Second);
    public sealed class State
    {
        public bool Done, Initial = true, HasRegistry = true, Direction;
        public NativeTrackCoordinate Coordinate;
        public float Distance, Maximum;
        public string? Current, Selected;
        public int? NodeId;
        public uint Visits, Repeats;
        private List<string>? queue;
        public List<string> Queue => queue??=[];
        internal List<string>? ExistingQueue => queue;
    }

    // Original +0x34 observer requests. Request order is owned here; the
    // observer's actual subscribe/invalidation implementation is a service.
    public Action<string, string>? Observe { get; init; }
    // A signal query resolves the original Stretch+80 owner at the point the
    // native iterator reads it. Other callers retain their existing nodes.
    public Func<int,string?>? ContextOwner { get; init; }
    private string? Context(int edge)=>ContextOwner is{} owner?owner(edge):nodes[edge].Context;
    private ulong Flags(string id) => classifications[id];
    private void Notify(string id)
    {
        ulong flags = Flags(id);
        if ((flags & 1) != 0) Observe?.Invoke("vehicle", id);
        else if ((flags & 0x100000) != 0) Observe?.Invoke("classified", id);
    }
    private void Push(State s, string? id)
    {
        if(id is null)return;
        var queue=s.Queue;
        if(queue.Count>3||(queue.Count!=0&&queue[0]==id))return;
        Notify(id);queue.Add(id);
    }
    private bool Pending(State s)
    {
        var queue=s.ExistingQueue;
        if(queue is null)return false;
        while(queue.Count!=0&&queue[0]==s.Current)queue.RemoveAt(0);
        return queue.Count!=0;
    }
    private string? Pop(State s)
    {
        var queue=s.ExistingQueue;
        if(queue is null)return null;
        while (queue.Count != 0)
        {
            string id = queue[0]; queue.RemoveAt(0);
            if (id == s.Current) continue;
            s.Current = id; Notify(id); return id;
        }
        return null;
    }
    private float Position(NativeTrackCoordinate c, bool hasRegistry)
        => hasRegistry && route.TryLength(c.Edge, out float length)
            ? (c.Flipped ? c.Distance : length - c.Distance) : 0f;
    private Boundary At(uint id) => boundaries.GetValueOrDefault(id);
    private void Enqueue(State s, Boundary b) { Push(s, b.First); Push(s, b.Second); }

    public string? Next(State s)
    {
        if (Pending(s)) return Pop(s);
        if (s.Done || !s.HasRegistry || !route.TryLength(s.Coordinate.Edge, out float entryLength)) return null;
        float entryDistance = s.Coordinate.Distance;
        // 0x5eeb64 validity precedes the visit increment. Its BMI/GT/LE
        // branches admit unordered distance, unlike an ordered <= predicate.
        if (entryDistance < -1000f || entryDistance > 100000f ||
            (entryDistance > 1000f && entryDistance > entryLength + 1000f)) return null;
        uint previousVisits = s.Visits; s.Visits = unchecked(s.Visits + 1);
        if (unchecked((int)previousVisits) > 500) { s.Selected = null; return null; }
        int edge = s.Coordinate.Edge;
        if (!nodes.ContainsKey(edge)) { s.NodeId = null; return null; }
        s.NodeId = edge;
        if (s.Distance >= s.Maximum) { s.Selected = null; return null; }
        if (s.Initial)
        {
            s.Initial = false;
            if (Context(edge) is { } context) Observe?.Invoke("context", context);
        }
        while (true)
        {
            var old = s.Coordinate; bool oldRegistry = s.HasRegistry;
            string? previous = s.Current is { } id && (Flags(id) & 1) != 0 ? id : null;
            SignalWalkRecorder97f5.Current?.Node(edge); // build97-fix5
            while (true)
            {
                var selected = lookup(edge, s.Coordinate, s.HasRegistry, s.Direction, previous);
                if (!selected.Found) break;
                s.Coordinate = selected.Coordinate; s.HasRegistry = selected.HasRegistry;
                string candidate = selected.ObjectId!;
                ulong flags = Flags(candidate);
                if ((flags & 0x20000) == 0)
                {
                    if (s.Current != candidate) s.Repeats = 0;
                    else
                    {
                        uint repeats = s.Repeats; s.Repeats = unchecked(repeats + 1);
                        if (unchecked((int)repeats) > 1) { s.Selected = null; return null; }
                    }
                }
                if ((flags & 0x20000) == 0)
                    s.Distance += MathF.Abs(Position(old, oldRegistry) - Position(s.Coordinate, s.HasRegistry));
                if ((flags & 0x20000) == 0 && (flags & 1) != 0)
                {
                    s.Current = candidate; s.Selected = null;
                    Observe?.Invoke("vehicle", candidate); return candidate;
                }
                // The original performs a second distance getter/add for these
                // classifications. Do not collapse it into a single update.
                s.Distance += MathF.Abs(Position(old, oldRegistry) - Position(s.Coordinate, s.HasRegistry));
                previous = candidate;
            }
            route.TryLength(edge, out float length);
            float position = Position(s.Coordinate, s.HasRegistry);
            s.Distance += s.Direction ? length - position : position;
            var node = nodes[edge];
            bool continued97f5 = route.TryContinue(new(edge, 0f, true), s.Direction, out int next, out bool flipped);
            SignalWalkRecorder97f5.Current?.Continues.Add((edge, s.Direction, continued97f5, next, flipped)); // build97-fix5
            if (!continued97f5)
                return Finish(s, edge, node);
            bool nextDirection = s.Direction == flipped;
            // 0x602c80/0x602d28 require a reciprocal selected connection.
            bool back97f5 = route.TryContinue(new(next, 0f, true), !nextDirection, out int back, out bool backFlipped97f5);
            SignalWalkRecorder97f5.Current?.Continues.Add((next, !nextDirection, back97f5, back, backFlipped97f5)); // build97-fix5
            if (!back97f5 || back != edge)
                return Finish(s, edge, node);
            s.Direction = nextDirection;
            // 0x605140 publishes canonical facing=true in both branches;
            // its boolean selects end distance versus zero, not facing.
            route.TryLength(next, out float nextLength);
            s.Coordinate = new(next, s.Direction ? 0f : nextLength, true); s.HasRegistry = true;
            if (s.Distance >= s.Maximum) { s.Selected = null; return null; }
            s.NodeId = edge;
            var nextNode = nodes[next];
            var boundary = At(s.Direction ? nextNode.Start : nextNode.End);
            Enqueue(s, boundary); s.Selected = boundary.ObjectId;
            if (Context(next) is { } context && context != Context(edge)) Observe?.Invoke("context", context);
            if (Pending(s)) return Pop(s);
            edge = next;
        }
    }
    private string? Finish(State s, int edge, Node node)
    {
        s.Done = true;
        var boundary = At(s.Direction ? node.End : node.Start);
        Enqueue(s, boundary); s.Selected = boundary.ObjectId; s.NodeId = edge;
        return Pop(s);
    }
}
