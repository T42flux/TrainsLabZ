namespace TrainzLab.Engine;

/// <summary>Native identities for authored track objects.
///
/// The runtime identity pool is decoded to hand out ids at world registration, and the
/// retained sessions show its ceiling rising across captures. The port has so far spent
/// it on cars and per-manager ids only; but the receipt's first fresh id after a restore
/// is a saved <em>junction</em>, and a junction is a trackside route object, so route
/// objects take ids from this same pool. This class binds them.
///
/// Two properties matter and are enforced here rather than assumed:
///
/// * **Deterministic allocation order.** Ids are allocated for a sorted set of authored
///   ids, so rebuilding the world in a fresh process hands the same objects the same
///   numbers. An allocation order taken from dictionary enumeration or scene order would
///   make save continuation depend on iteration order, which is exactly the kind of
///   silent fork identity refusal exists to prevent.
/// * **No reissue.** An id already bound keeps its value; binding again allocates
///   nothing. A saved mapping can be restored only when it is internally consistent
///   (no two objects share an id) and the pool accepts the saved ceiling, whose own
///   rewind refusal is the final gate.
///
/// The identity is the object's native +0x3a4 value: the consumer reads a candidate's
/// identity from there and records it in the manager rows, so these ids are what the
/// manager state and the save both carry.</summary>
public sealed class NativeTrackObjectIdentities
{
    private readonly Dictionary<string, uint> identities = new(StringComparer.Ordinal);
    private readonly NativeObjectIdentityAllocator pool;

    public NativeTrackObjectIdentities(NativeObjectIdentityAllocator pool)
    {
        ArgumentNullException.ThrowIfNull(pool);
        this.pool = pool;
    }

    /// <summary>The bound authored id to native identity map.</summary>
    public IReadOnlyDictionary<string, uint> Identities => identities;
    /// <summary>How many authored objects have a native identity.</summary>
    public int Count => identities.Count;

    /// <summary>Bind identities for the given authored ids. Ids already bound are kept;
    /// the rest are allocated in ordinal order. Returns how many were newly allocated.</summary>
    public int Bind(IEnumerable<string> objectIds)
    {
        ArgumentNullException.ThrowIfNull(objectIds);
        var pending = new SortedSet<string>(StringComparer.Ordinal);
        foreach (string id in objectIds)
        {
            if (string.IsNullOrEmpty(id))
                throw new InvalidDataException("A track object has no authored id.");
            if (!identities.ContainsKey(id)) pending.Add(id);
        }
        foreach (string id in pending) identities[id] = pool.Allocate();
        return pending.Count;
    }

    /// <summary>The identity for one authored object, or false when it was never bound.</summary>
    public bool TryFor(string routeId, out uint identity)
    {
        ArgumentNullException.ThrowIfNull(routeId);
        return identities.TryGetValue(routeId, out identity);
    }

    /// <summary>The identity for one authored object. A missing object throws naming
    /// itself: returning 0 would be indistinguishable from a real allocation.</summary>
    public uint For(string routeId)
        => identities.TryGetValue(routeId, out uint identity)
            ? identity
            : throw new KeyNotFoundException(
                "No native identity is bound for authored object '" + routeId +
                "': it was never placed or registered.");

    /// <summary>Restore a saved id mapping and pool ceiling. Every identity value must be
    /// unique, and the pool's own restore refuses a ceiling that would rewind.</summary>
    public void Restore(IReadOnlyDictionary<string, uint> saved, uint ceiling)
    {
        ArgumentNullException.ThrowIfNull(saved);
        var values = new HashSet<uint>();
        foreach (var pair in saved)
        {
            if (string.IsNullOrEmpty(pair.Key))
                throw new InvalidDataException("A saved track-object identity has no authored id.");
            if (!values.Add(pair.Value))
                throw new InvalidDataException(
                    "Saved track-object identities are not unique: " + pair.Value +
                    " is assigned to more than one object.");
        }
        pool.Restore(ceiling);
        identities.Clear();
        foreach (var pair in saved) identities[pair.Key] = pair.Value;
    }
}
