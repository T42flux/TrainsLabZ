namespace TrainzLab.Engine;

/// <summary>The threshold message path (native 0x56c738 / 0x8f952c frame).
///
/// The chain-services decode verified: each threshold entry's message major is the
/// parameter name object (+0x10 refcount, inline name at +0x18), the minor is
/// "over-limit"/"under-limit", the destination is the receiver target's +0x20 word, and the
/// message is posted through the receiver target's own router (+0x10), not the manager's.
/// The captured threshold vector is empty on all 14 managers, so the port must model these
/// owners faithfully with no fabricated entries or values.</summary>
public sealed class NativeThresholdParameter
{
    public required string Name { get; init; }
    public int References { get; private set; } = 1; // native +0x10 count
    public void Retain() { checked { References++; } }
    public void Release() { if(References>0)References--; }
    public bool IsReleased => References<=0;
}

/// <summary>The threshold reference owner (native 0x8fa980): when an entry's receiver
/// reference count reaches zero the reference is deleted - its target link is cleared and
/// the owner records the deletion. The captured threshold vector is empty, so the port
/// keeps a real, observable registry rather than an empty callback.</summary>
public sealed class NativeThresholdReferenceRegistry
{
    public int Deleted { get; private set; }
    public void Delete(NativeManagerThresholds.Reference reference)
    {
        ArgumentNullException.ThrowIfNull(reference);
        reference.Target=null;
        reference.Count=0;
        Deleted++;
    }
}

/// <summary>The receiver target object a threshold entry points at: its router (+0x10) and
/// the destination identity (+0x20). The port has no target-command producer yet, so these
/// objects are only created by the owner that will add entries; the message path itself is
/// fully implemented.</summary>
public sealed class NativeThresholdReceiverTarget
{
    public required NativePostedMessages.Sender Sender { get; init; } // router at +0x10
    public required uint Destination { get; init; }                    // +0x20
}
