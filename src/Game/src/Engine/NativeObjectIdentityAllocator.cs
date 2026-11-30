namespace TrainzLab.Engine;

/// <summary>The runtime object-identity pool, decoded from the original's session
/// behavior.
///
/// The original assigns object identities at world registration from a growing pool:
/// the retained session profile.obs shows the ceiling rising across captures (958 by
/// one session, 13592 by another), and consist bodies carry no per-car ids, so the
/// cars' identities are allocations of this pool at world load. The port mirrors the
/// mechanism: allocation is monotone and never reuses an id, and the allocator seeds
/// itself above the session's existing id set so fresh ids cannot collide with ids the
/// scene already carries.
///
/// Persistence is identity-critical and refuses to lie: restoring a ceiling LOWER than
/// the current pool is a rewind and is thrown out, because rewinding would let later
/// allocations collide with ids the previous save already handed out. Restoring the
/// saved ceiling continues exactly - the same cars keep the same identities across a
/// fresh process, which is what identity refusal requires.</summary>
public sealed class NativeObjectIdentityAllocator
{
    private uint next;

    /// <summary>Create the pool seeded above a known session ceiling: the first
    /// allocation is `floor`. A floor of zero means an empty session.</summary>
    public NativeObjectIdentityAllocator(uint floor) => next = floor;

    /// <summary>Hand out the next identity.</summary>
    public uint Allocate()
    {
        if(next == uint.MaxValue)
            throw new InvalidOperationException("Object identity pool exhausted.");
        return next++;
    }

    /// <summary>The next identity the pool will hand out - the persisted ceiling.</summary>
    public uint Ceiling => next;

    /// <summary>Restore a saved pool ceiling. A ceiling below the live pool is a
    /// rewind and is refused: rolling back would reissue ids a previous save already
    /// assigned, so the refusal names both values.</summary>
    public void Restore(uint savedCeiling)
    {
        if(savedCeiling < next)
            throw new InvalidDataException(
                $"Saved identity ceiling {savedCeiling} is below the live pool {next}; "
                +"refusing to rewind the object identity pool.");
        next = savedCeiling;
    }
}
