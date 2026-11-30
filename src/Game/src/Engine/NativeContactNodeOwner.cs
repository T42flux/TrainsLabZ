namespace TrainzLab.Engine;

/// <summary>The contact node owner and lazy TrackGraphLine construction that the
/// contact production and both contact-side ObjectServices members need.
///
/// Why this exists: <see cref="NativeManagerContactProduction"/> names node lookup,
/// length acquisition and lazy TrackGraphLine construction as *services*, and
/// <see cref="NativeManagerTrackContacts"/> says a missing node is a no-op while line
/// creation is external. Nothing in src/ provided either, so `ObjectServices.ContactNode`
/// and `ObjectServices.EnsureLength` could not be bound. This class is that service.
///
/// What it does, and what each part is grounded in:
///
/// * **Lookup is per authored handle.** A coordinate whose `HasRegistry` is false, or
///   whose edge the route does not know, yields null - the decoded no-op. It never
///   invents a node for an unknown link.
/// * **Lines are created lazily and shared.** The first lookup of a handle creates one
///   `Track` for that link and one `Node` on it; subsequent lookups return the same
///   pair, so contacts on the same line key the same target. The line's identity is an
///   allocation from the decoded object identity pool - a TrackGraphLine is a runtime
///   object whose identity the contacts table keys on, the same mechanism placed track
///   objects use.
/// * **Length is acquired from the route, once.** `EnsureLength` stores the route's
///   traversal length on the node and sets flag bit 4, which is exactly the predicate
///   the decoded endpoint path tests before it computes a reversed distance. It refuses
///   a handle the route cannot measure instead of storing a plausible-looking zero.
///
/// Not modelled here: anything above the line (junction/branch state, permits). Those
/// remain other owners; this class only supplies the node table and its lengths.</summary>
public sealed class NativeContactNodeOwner
{
    private readonly Func<int, float?> tryLength;
    private readonly NativeObjectIdentityAllocator identities;
    private readonly NativeTrackGraphContext? graph;
    private readonly Dictionary<int, NativeManagerTrackContacts.Track> lines = new();
    private readonly Dictionary<int, NativeManagerContactProduction.Node> nodes = new();

    /// <param name="tryLength">The route's traversal length for an authored handle, or
    /// null when the route does not know it. This is the same answer
    /// `INativeTrackRoute.TryLength` gives; it is an interface here so the owner does
    /// not depend on which route domain supplies it.</param>
    /// <param name="identities">The decoded runtime identity pool; every lazily created
    /// line allocates one identity from it.</param>
    public NativeContactNodeOwner(Func<int, float?> tryLength,
        NativeObjectIdentityAllocator identities,NativeTrackGraphContext? graph=null)
    {
        this.tryLength = tryLength ?? throw new ArgumentNullException(nameof(tryLength));
        this.identities = identities ?? throw new ArgumentNullException(nameof(identities));
        this.graph=graph;
    }

    /// <summary>Lines created so far, keyed by authored handle.</summary>
    public IReadOnlyDictionary<int, NativeManagerTrackContacts.Track> Lines => lines;
    /// <summary>Nodes created so far, keyed by authored handle.</summary>
    public IReadOnlyDictionary<int, NativeManagerContactProduction.Node> Nodes => nodes;

    /// <summary>The node lookup the contact production consumes. Unknown or
    /// non-registry coordinates are a null result, never a fabricated node.</summary>
    public NativeManagerContactProduction.Node? Lookup(
        NativeManagerContactProduction.Coordinate coordinate)
    {
        if (!coordinate.HasRegistry) return null;
        return NodeFor(coordinate.Value.Edge);
    }

    private NativeManagerContactProduction.Node? NodeFor(int handle)
    {
        if (nodes.TryGetValue(handle, out var existing)) return existing;
        if (tryLength(handle) is null) return null;
        // Lazy TrackGraphLine creation: one line object per authored link, sharing the
        // identity pool with every other native runtime object.
        var group=graph?.Lookup(unchecked((uint)handle));
        var line = group?.Contact??new NativeManagerTrackContacts.Track { Identity = identities.Allocate() };
        lines[handle] = line;
        var node = new NativeManagerContactProduction.Node { Handle = handle, Track = line,
            Flags=group?.Definition.Items.Single(i=>i.Source.Handle==unchecked((uint)handle)).Direction??0 };
        nodes[handle] = node;
        return node;
    }

    /// <summary>The length receiver the contact production consumes: stores the route's
    /// traversal length and marks the node measured (flag bit 4).</summary>
    public void EnsureLength(NativeManagerContactProduction.Node node)
    {
        ArgumentNullException.ThrowIfNull(node);
        if (tryLength(node.Handle) is not { } length)
            throw new InvalidDataException(
                "Contact node " + node.Handle + " has no route length; the route does not "
                + "know that authored handle, so a zero length is refused.");
        node.Length = length;
        node.Flags |= 4;
    }
}
