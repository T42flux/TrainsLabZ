namespace TrainzLab.Engine;

/// <summary>The decoded manager script-owner registry behind Train.IsTrainBusy() (0x565b8c).
///
/// The query reads the manager's second embedded sub-object (manager+0x30, whose fields +0x38
/// container and +0x3c count hold the registered script owners), takes the last registered
/// owner slot, calls the sub-object's vtable+8 accessor and invokes the owner's IsTrainBusy()
/// through the script-method invoke (0x90f008); the query is true only when that invoke returns
/// a non-zero byte. Captured: the container count word is 0 and the query returned 0 for all 14
/// managers (direct calls and during the destroy tick).
///
/// The port owner is the registry itself: entries are actual script owners with a real
/// IsBusy() producer; an empty registry answers false (not busy), matching the capture.
/// </summary>
public sealed class NativeScriptOwnerRegistry
{
    public sealed class Entry
    {
        public required uint Identity { get; init; }
        public required Func<bool> IsBusy { get; init; }
        public int Queries { get; private set; }
        internal bool Query()
        {
            Queries++;
            return IsBusy();
        }
    }

    private readonly List<Entry> owners = [];
    public IReadOnlyList<Entry> Owners => owners;
    /// <summary>The +0x3c count word: registered script owners.</summary>
    public int Count => owners.Count;
    public int Queries { get; private set; }

    public Entry Register(uint identity, Func<bool> isBusy)
    {
        ArgumentNullException.ThrowIfNull(isBusy);
        var entry = new Entry { Identity = identity, IsBusy = isBusy };
        owners.Add(entry);
        return entry;
    }

    public bool Unregister(Entry entry) => owners.Remove(entry);

    /// <summary>Decoded 0x565b8c: no registered owner (or no container) answers not busy; the
    /// last registered owner's IsTrainBusy() decides otherwise.</summary>
    public bool IsTrainBusy()
    {
        Queries++;
        return owners.Count > 0 && owners[^1].Query();
    }
}
