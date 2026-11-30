namespace TrainzLab.Engine;

/// <summary>The decoded WorldList registration owner (native 0x842598, the split publisher).
///
/// The split publisher resolves the child world from the peer's world link (0x4feab0 over
/// peer+0x8c), computes the registration kind from the captured spawn counter global
/// byte[0xc71b79] (= 63 in the captured image) against the clone's +0x208 marker (a real
/// manager clone copies 0x80, so kind = 63 &lt; 0x80 ? 1 : 0 = 1), and registers the clone with the
/// world+0x38 WorldList. The list owner records the registration order and kind; the clone
/// object itself is the named producer (manager clone 0x56e0e8 is still a boundary).
/// </summary>
public sealed class NativeWorldRegistrationList
{
    /// <summary>The captured byte[0xc71b79] spawn counter used by the kind rule.</summary>
    public const byte CapturedSpawnCounter = 63;

    public sealed class Entry
    {
        public required uint CloneIdentity { get; init; }
        public required byte CloneMarker { get; init; }
        public required int Kind { get; init; }
        public required int Order { get; init; }
        public required int Slot { get; init; }
        public required int CursorBefore { get; init; }
        public required int CursorAfter { get; init; }
    }

    private readonly List<Entry> entries = [];
    private readonly HashSet<int> usedSlots = [];
    private readonly HashSet<uint> ownerSlots = [];
    // Roll back a synchronous, unpublished split attempt, including its registration
    // history. This is deliberately separate from fresh-process save restoration.
    internal Action CaptureTransaction()
    {
        var savedEntries=entries.ToArray();var savedUsed=usedSlots.ToArray();
        int saved0=Kind0Cursor,saved1=Kind1Cursor;
        return ()=>
        {
            entries.Clear();entries.AddRange(savedEntries);
            usedSlots.Clear();foreach(int slot in savedUsed)usedSlots.Add(slot);
            Kind0Cursor=saved0;Kind1Cursor=saved1;
        };
    }

    /// <summary>Kind-0 allocation cursor (world block +0x34; captured 0).</summary>
    public int Kind0Cursor { get; private set; }
    /// <summary>Kind-1 allocation cursor (world block +0x38; captured 1).</summary>
    public int Kind1Cursor { get; private set; } = 1;
    public IReadOnlyCollection<int> UsedSlots => usedSlots;
    public IReadOnlyList<Entry> Entries => entries;
    public int Registrations => entries.Count;

    /// <summary>Decoded 0x8438dc WorldList::Unregister owner-slot publishes (fixture/producers).</summary>
    public int OwnerRegistrations { get; private set; }
    /// <summary>0x8438dc invocations (the call is unconditional; it clears whatever is there).</summary>
    public int OwnerUnregistrations { get; private set; }
    public uint LastUnregisteredOwner { get; private set; }

    /// <summary>Whether the owner+0x10 identity currently occupies a world-list slot.</summary>
    public bool OwnerRegistered(uint ownerIdentity) => ownerSlots.Contains(ownerIdentity);

    /// <summary>Register a vehicle owner slot. The decoded unregister helper indexes the slot
    /// array with the owner's +0x10 identity word, so the identity IS the slot key; the port
    /// keeps the same key instead of allocating a separate slot number.</summary>
    public int RegisterOwner(NativeVehicleWorldListLink link, uint ownerIdentity)
    {
        ArgumentNullException.ThrowIfNull(link);
        if (ownerIdentity == 0)
            throw new ArgumentOutOfRangeException(nameof(ownerIdentity),
                "A world-list slot is indexed by the owner's allocated +0x10 identity; zero is not an owner.");
        if (!ownerSlots.Add(ownerIdentity)) return -1;
        OwnerRegistrations++;
        link.Attach(this, unchecked((int)ownerIdentity));
        return link.Slot;
    }

    /// <summary>0x8438dc WorldList::Unregister(owner): clear the slot indexed by owner+0x10,
    /// call the owner's vtable+0x34 and clear owner+0xc. The port's owner+0xc link is
    /// <see cref="NativeVehicleWorldListLink"/>; the detach call is counted unconditionally
    /// because the native helper runs for every deferred owner, registered or not.</summary>
    public bool UnregisterOwner(NativeVehicleWorldListLink link, uint ownerIdentity)
    {
        ArgumentNullException.ThrowIfNull(link);
        bool occupied = ownerSlots.Remove(ownerIdentity);
        OwnerUnregistrations++;
        LastUnregisteredOwner = ownerIdentity;
        link.Clear();
        return occupied;
    }

    /// <summary>I4 continuation restore of the WorldList slot cursors and occupied slots. The
    /// registration entries themselves are produced by the split publisher; a restored save
    /// with active clones is a named unsupported branch, so this restores only the slot state
    /// the publisher would have produced before the split (cursors + used index tree).</summary>
    internal void RestoreCursors(int kind0, int kind1, IReadOnlyCollection<int> usedSlots)
    {
        ArgumentNullException.ThrowIfNull(usedSlots);
        if (kind0 < 0 || kind1 < 0 || usedSlots.Any(slot => slot < 0))
            throw new InvalidDataException("Invalid saved WorldList slot cursors");
        Kind0Cursor = kind0;
        Kind1Cursor = kind1;
        this.usedSlots.Clear();
        foreach (int slot in usedSlots) this.usedSlots.Add(slot);
    }

    /// <summary>Mark a world block slot as occupied (the captured used-index tree input).</summary>
    public void AddUsedSlot(int slot)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(slot);
        usedSlots.Add(slot);
    }

    /// <summary>Decoded 0x842598: register the clone in the world list with the kind rule and
    /// the first free slot on the kind's parity (step 2; the block grows by 2).</summary>
    public Entry Publish(uint cloneIdentity, byte cloneMarker)
    {
        int kind = CapturedSpawnCounter < cloneMarker ? 1 : 0;
        int cursorBefore = kind == 0 ? Kind0Cursor : Kind1Cursor;
        int cursor = cursorBefore;
        while (usedSlots.Contains(cursor)) cursor += 2;
        usedSlots.Add(cursor);
        int cursorAfter = cursor + 2;
        if (kind == 0) Kind0Cursor = cursorAfter; else Kind1Cursor = cursorAfter;
        var entry = new Entry { CloneIdentity = cloneIdentity, CloneMarker = cloneMarker,
            Kind = kind, Order = entries.Count, Slot = cursor,
            CursorBefore = cursorBefore, CursorAfter = cursorAfter };
        entries.Add(entry);
        return entry;
    }

    /// <summary>The manager world-list link (manager+0xc = WorldList, +0x10 = slot). The native
    /// publish returns -1 when the link is already set and otherwise stores the list and slot.</summary>
    public int Attach(NativeManagerWorldListLink link, uint cloneIdentity, byte cloneMarker)
    {
        ArgumentNullException.ThrowIfNull(link);
        if(link.WorldList is not null) return -1;
        var entry = Publish(cloneIdentity, cloneMarker);
        link.WorldList = this;
        link.Slot = entry.Slot;
        return entry.Slot;
    }

    /// <summary>Continuation restore of one WorldList registration (0x842598) that the split
    /// publisher produced before the save. The slot index tree was already restored from the
    /// saved used-slot set, so this re-attaches the manager link to the SAME slot instead of
    /// allocating a new one, and rebuilds the registration entry with the saved identity,
    /// marker and slot. A slot the saved used-slot set does not contain is refused: the native
    /// list cannot hold two registrations in one slot.</summary>
    internal Entry AttachRestored(NativeManagerWorldListLink link, uint cloneIdentity,
        byte cloneMarker, int slot, int order = -1)
    {
        ArgumentNullException.ThrowIfNull(link);
        if(cloneIdentity == 0)
            throw new InvalidDataException("A WorldList registration needs a nonzero owner identity.");
        if(slot < 0 || !usedSlots.Contains(slot))
            throw new InvalidDataException(
                "Saved WorldList slot " + slot + " is not in the restored used-slot set.");
        if(entries.Any(entry => entry.Slot == slot))
            throw new InvalidDataException(
                "Saved WorldList slot " + slot + " is already attached in the restored list.");
        if(link.WorldList is not null)
            throw new InvalidDataException("The restored manager already owns a WorldList link.");
        int kind = CapturedSpawnCounter < cloneMarker ? 1 : 0;
        if((slot & 1) != kind)
            throw new InvalidDataException(
                "Saved WorldList slot " + slot + " has the wrong parity for kind " + kind + ".");
        var restored = new Entry
        {
            CloneIdentity = cloneIdentity,
            CloneMarker = cloneMarker,
            Kind = kind,
            Order = order >= 0 ? order : entries.Count,
            Slot = slot,
            CursorBefore = slot,
            CursorAfter = slot + 2,
        };
        entries.Add(restored);
        link.WorldList = this;
        link.Slot = slot;
        return restored;
    }
}

/// <summary>Native manager world-list link words (manager+0xc and +0x10).</summary>
public sealed class NativeManagerWorldListLink
{
    public NativeWorldRegistrationList? WorldList { get; internal set; }
    /// <summary>manager+0x10: the allocated WorldList slot (initial -1).</summary>
    public int Slot { get; internal set; } = -1;
}

/// <summary>vehicle+0xc: the vehicle's own world-list slot link. The decoded unregister
/// 0x8438dc clears it (and calls the owner's vtable+0x34) after clearing the slot indexed by
/// owner+0x10. A vehicle registration producer is not recovered in this card; the deferred
/// contract consumes whatever registration is present.</summary>
public sealed class NativeVehicleWorldListLink
{
    public NativeWorldRegistrationList? WorldList { get; private set; }
    /// <summary>The slot key: the owner's +0x10 identity word.</summary>
    public int Slot { get; private set; } = -1;
    /// <summary>Owner vtable+0x34 detach invocations.</summary>
    public int DetachCalls { get; private set; }

    internal void Attach(NativeWorldRegistrationList list, int slot)
    {
        WorldList = list;
        Slot = slot;
    }

    internal void Clear()
    {
        WorldList = null;
        Slot = -1;
        DetachCalls++;
    }
}
