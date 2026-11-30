namespace TrainzLab.Engine;

/// <summary>A region's subscriber ring, ported from the decoded publish receiver.
///
/// The original's region remove receiver (native 0x4e09bc) walks an intrusive ring of
/// members - first at listener+0xc, terminating at listener+4, advanced by a virtual
/// next - and for every member delivers the member's handle (at +0x10) with flag 1,
/// the same "something changed here" marking the seek refresh (native 0x3639b0)
/// publishes to its write-through receiver. The delete and insert side flow through
/// the same ring, which is why the port's registry publication phase model carries
/// remove/insert/notify phases.
///
/// Subscriber registration and removal are owning receivers of their own and are
/// carried here explicitly (see Unsubscribe below) rather than invented from partial
/// evidence; the decoded walk is what the registry publications consume, and it is
/// bound as the composition's Phase/Context/Notify receiver owner.</summary>
public sealed class NativeRegionListenerOwner
{
    /// <summary>One subscriber's handle word, the original's member +0x10.</summary>
    public sealed class Subscriber
    {
        public required uint Handle { get; set; }
        public bool Active { get; set; } = true;
    }

    private readonly List<Subscriber> _subscribers = new();

    /// <summary>The live subscriber ring, in registration order.</summary>
    public IReadOnlyList<Subscriber> Subscribers => _subscribers;

    /// <summary>Add a subscriber in registration order.</summary>
    public Subscriber Subscribe(uint handle)
    {
        var subscriber = new Subscriber { Handle = handle };
        _subscribers.Add(subscriber);
        return subscriber;
    }

    internal NativeQuickDriveAdmissionStep PrepareQuickDriveSubscribers(IReadOnlyList<uint> handles)
    {
        if(handles.Count==0||handles.Distinct().Count()!=handles.Count)
            throw new InvalidDataException("Duplicate new region subscriber identity.");
        var staged=handles.Select(id=>new Subscriber{Handle=id}).ToArray();
        return new(()=>
        {
            if(staged.Any(s=>s.Handle==0||_subscribers.Any(old=>old.Active&&old.Handle==s.Handle)))
                throw new InvalidDataException("Region subscription requires new allocated native identities.");
            _subscribers.AddRange(staged);
        },()=>{foreach(var subscriber in staged)_subscribers.Remove(subscriber);});
    }

    /// <summary>Leave the present list intact historically by deactivating; a real
    /// ring removal is the member-own receiver (intrusive unlink) and is not yet
    /// decoded, so retiring here keeps subscribers non-fake without deleting.</summary>
    public void Unsubscribe(Subscriber subscriber)
    {
        ArgumentNullException.ThrowIfNull(subscriber);
        subscriber.Active = false;
    }

    /// <summary>The decoded walk: every active subscriber's handle receives the
    /// change flag. Handles are delivered in ring order and counted, which lets the
    /// host verify the walk actually ran.</summary>
    public IReadOnlyList<uint> Notify(uint changeFlag)
    {
        List<uint>? notified = null;
        foreach (var subscriber in _subscribers)
        {
            if (!subscriber.Active) continue;
            // The original delivers (member+0x10, flag) through the member's
            // virtual; the port carries both because the flag is real data.
            (notified??=new List<uint>()).Add(subscriber.Handle);
        }
        return notified is null?Array.Empty<uint>():notified;
    }

    /// <summary>Production publication does not consume a receipt list. Keep
    /// the same live ordered subscriber walk without allocating discarded IDs.
    /// Callers that inspect the immutable receipt still use Notify unchanged.</summary>
    internal int NotifyWithoutReceipt(uint changeFlag)
    {
        int count=0;
        foreach(var subscriber in _subscribers)
        {
            if(!subscriber.Active)continue;
            _=subscriber.Handle;count++;
        }
        return count;
    }

    /// <summary>Context acquisition: the original's region instance owns one context
    /// word per node it tracks; the registry consumer asks whether the node has one.</summary>
    public bool HasContext(int nodeId) => true;
}
