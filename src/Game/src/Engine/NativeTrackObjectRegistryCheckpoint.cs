namespace TrainzLab.Engine;

/// <summary>Diagnostic component continuation. Production content identities,
/// listener subscriptions and normal session/save ownership are separate.</summary>
public sealed class NativeTrackObjectRegistryCheckpoint
{
    public int Version { get; set; } = 1;
    public List<Node> Nodes { get; set; } = [];
    public List<Entry> Entries { get; set; } = [];
    public sealed class Node
    {
        public int Id { get; set; }
        public string? First { get; set; }
        public string? Last { get; set; }
    }
    public sealed class Entry
    {
        public string Id { get; set; } = "";
        public int Edge { get; set; }
        public uint DistanceBits { get; set; }
        public bool Flipped { get; set; }
        public bool HasRegistry { get; set; }
        public string? Next { get; set; }
        public string? Previous { get; set; }
        public int? Owner { get; set; }
        public int? Registered { get; set; }
    }
    public static NativeTrackObjectRegistryCheckpoint Capture(NativeTrackObjectRegistry registry)
        => new() {
            Nodes = registry.Nodes.Select(p => new Node { Id = p.Key, First = p.Value.First, Last = p.Value.Last }).ToList(),
            Entries = registry.Entries.Select(p => new Entry { Id = p.Key, Edge = p.Value.Coordinate.Edge, DistanceBits = BitConverter.SingleToUInt32Bits(p.Value.Coordinate.Distance), Flipped = p.Value.Coordinate.Flipped, HasRegistry = p.Value.HasRegistry, Next = p.Value.Next, Previous = p.Value.Previous, Owner = p.Value.Owner, Registered = p.Value.Registered }).ToList()
        };

    public void Restore(NativeTrackObjectRegistry registry)
    {
        if (Version is not(1 or 2 or 3 or 4 or 5) || Nodes.Count != registry.Nodes.Count || Entries.Count != registry.Entries.Count ||
            Nodes.Select(n => n.Id).Distinct().Count() != Nodes.Count || Entries.Select(e => e.Id).Distinct(StringComparer.Ordinal).Count() != Entries.Count ||
            Nodes.Any(n => !registry.Nodes.ContainsKey(n.Id)) || Entries.Any(e => string.IsNullOrWhiteSpace(e.Id) || !registry.Entries.ContainsKey(e.Id)))
            throw new InvalidDataException("Invalid source registry checkpoint identity/layout.");
        var entries = Entries.ToDictionary(e => e.Id, StringComparer.Ordinal); var nodes = Nodes.ToDictionary(n => n.Id);
        bool Known(string? id) => id is null || entries.ContainsKey(id);
        foreach (var e in Entries)
            if (!Known(e.Next) || !Known(e.Previous) || e.Owner is { } owner && !nodes.ContainsKey(owner) || e.Registered is { } registered && !nodes.ContainsKey(registered))
                throw new InvalidDataException("Dangling source registry checkpoint reference.");
        var linked = new HashSet<string>(StringComparer.Ordinal);
        foreach (var node in Nodes)
        {
            if (!Known(node.First) || !Known(node.Last)) throw new InvalidDataException("Dangling registry root.");
            string? id = node.First, previous = null;
            while (id is not null)
            {
                if (!linked.Add(id)) throw new InvalidDataException("Cyclic or multiply-owned registry entry.");
                var entry = entries[id];
                if (entry.Previous != previous || entry.Owner != node.Id) throw new InvalidDataException("Inconsistent registry ownership/links.");
                previous = id; id = entry.Next;
            }
            if (previous != node.Last) throw new InvalidDataException("Inconsistent registry tail.");
        }
        if (Entries.Any(e => e.Owner.HasValue != linked.Contains(e.Id) || !e.Owner.HasValue && (e.Next is not null || e.Previous is not null)))
            throw new InvalidDataException("Unrooted registry entry.");
        // QuickDrive appends after static records. Candidate construction may
        // create all vehicles first; restore the actual owner's saved order,
        // retaining the dictionary and every Entry reference used by lookups.
        // A foreign read-only/sorted owner cannot promise insertion ordering.
        bool reorder=!registry.Entries.Keys.SequenceEqual(Entries.Select(e=>e.Id),StringComparer.Ordinal);
        var mutable=registry.Entries as Dictionary<string,NativeTrackObjectRegistry.Entry>;
        if(reorder&&mutable is null)
            throw new InvalidDataException("Source registry checkpoint order requires its mutable entry owner.");
        var ordered=Entries.Select(e=>new KeyValuePair<string,NativeTrackObjectRegistry.Entry>(e.Id,registry.Entries[e.Id])).ToArray();
        // All structure and identity checks precede changes to live receivers.
        foreach (var n in Nodes) { registry.Nodes[n.Id].First = n.First; registry.Nodes[n.Id].Last = n.Last; }
        foreach (var e in Entries)
        {
            var target = registry.Entries[e.Id]; target.Coordinate = new(e.Edge, BitConverter.UInt32BitsToSingle(e.DistanceBits), e.Flipped);
            target.HasRegistry = e.HasRegistry; target.Next = e.Next; target.Previous = e.Previous; target.Owner = e.Owner; target.Registered = e.Registered;
        }
        if(reorder)
        {
            mutable!.Clear();
            foreach(var entry in ordered)mutable.Add(entry.Key,entry.Value);
        }
    }
}
