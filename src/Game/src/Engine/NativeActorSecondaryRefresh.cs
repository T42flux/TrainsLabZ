namespace TrainzLab.Engine;

/// <summary>The observable contract of the secondary-control publication (decoded 0x896188 and
/// its receiver 0x51ebe0).
///
/// The computation in <see cref="NativeVehicleSecondaryControl"/> produces a binary32 value
/// from (body[0x10]+body[0x48])/header[0x10] and calls the header's virtual +0x34. That
/// receiver (native 0x51ebe0) decompiles to:
///
/// <code>
/// void FUN_0052ebe0(int vehicle) {           // NOTE: no value parameter
///   call(first: vehicle refresh hook);
///   for (i = 0; i &lt; vehicle[0x394]; i++) call(child[i * 0x1d4]);   // child update
/// }
/// </code>
///
/// So the computed secondary value is **discarded** by the receiver (the +0x34 call passes it,
/// but the receiver's own signature drops it). What the publication actually does is refresh
/// the actor and update each of its children (stride 0x1d4). This class models exactly that
/// observable contract: an optional refresh hook and an optional child list; publishing runs
/// the refresh then every child update, and never forwards the value.
///
/// With no actor owner bound (the port has no per-child visual actors yet) both are absent and
/// publishing is a no-op - the same shape as the captured null mask owners, not a substituted
/// callback.</summary>
public sealed class NativeActorSecondaryRefresh
{
    private Action? refresh;
    private readonly List<Action> children = new();

    /// <summary>The actor refresh hook (the receiver's first call), when an actor owner is
    /// bound.</summary>
    public Action? Refresh { get => refresh; set => refresh = value; }

    /// <summary>The actor's child updates, one per child in array order (native stride 0x1d4).
    /// The list is owned by the actor owner; publishing never invents children.</summary>
    public IReadOnlyList<Action> Children => children;

    /// <summary>Bind the actor's children (replaces the previous list).</summary>
    public void SetChildren(IEnumerable<Action> updates)
    {
        ArgumentNullException.ThrowIfNull(updates);
        children.Clear();
        children.AddRange(updates);
    }

    /// <summary>Publish a computed secondary value. The value is discarded, as in the decoded
    /// receiver: the effect is the refresh followed by every child update in order.</summary>
    public void Publish(float value)
    {
        _ = value;
        refresh?.Invoke();
        for (int i = 0; i < children.Count; i++)
            children[i]();
    }
}
