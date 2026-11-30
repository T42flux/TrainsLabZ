namespace TrainzLab.Engine;

/// <summary>One element of the world+0xcc0 <c>std::set&lt;Vehicle*&gt;</c>.
///
/// The native lifecycle is decoded: the per-vehicle deferral 0x5467f0 stores +0xb30 = 1 and
/// sets +0x22c bit 0 before inserting the owner; the world tick's retire pass 0x51fadc ages
/// the CAR's +0xb30 word by one per frame and, above 0x10, sets +0x22c bit 30 and dispatches
/// the owner endpoint 0x3a0038(owner+0x218); the vehicle destructor's erase 0x410bbc removes
/// the element; the world destroy drain 0x42aa24 invokes each element's vtable+4 destructor,
/// which erases itself. The set never removes an element on the retire pass.
///
/// The record is therefore a view over the real car stores, not a parallel age flag: <see
/// cref="Age"/> reads the car's +0xb30 word and <see cref="Flags"/> reads the car's +0x22c
/// word. Fixture records without an owner keep the same fields locally so the queue owner can
/// be exercised without inventing a vehicle.</summary>
public sealed class NativeDeferredOwnerRecord
{
    /// <summary>Native +0xb30 retire threshold: ages 2..16 are silent, 17 sets bit 30.</summary>
    public const int RetireThreshold = 0x10;
    /// <summary>+0x22c bit 30, set by the retire pass at expiry.</summary>
    public const uint RetiredFlag = 0x40000000u;
    /// <summary>+0x22c bit 0, set by the deferral (0x5467f0).</summary>
    public const uint DeferredFlag = 1u;

    /// <summary>vehicle+0x10: the durable owner identity used by the world-list unregister.</summary>
    public required uint Identity { get; init; }
    /// <summary>The deferred Vehicle* (the native set's node value at node+0x10).</summary>
    public TrainVehicle? Owner { get; init; }

    private int fixtureAge;
    private uint fixtureFlags;

    /// <summary>vehicle+0xb30 word. Read from the car when an owner is bound; a fixture
    /// record carries the same word locally.</summary>
    public int Age => Owner?.SourceGeometry?.Motion?.MotionBlockerWord ?? fixtureAge;

    /// <summary>vehicle+0x22c word (mirror of the car's object flags).</summary>
    public uint Flags => Owner?.ObjectFlags.Value ?? fixtureFlags;

    public bool Expired { get; private set; }
    public int DestructorCalls { get; private set; }
    /// <summary>True once the queue erased this element (the destructor's 0x410bbc path).</summary>
    public bool Erased { get; private set; }
    internal void MarkErased() => Erased=true;

    /// <summary>0x3a0038(owner+0x218) and the deferral's member endpoint dispatch are the same
    /// per-owner notification endpoint; the port counts the dispatch because the exact message
    /// content is not recovered.</summary>
    public Action<NativeDeferredOwnerRecord>? Dispatch { get; set; }

    /// <summary>The element's vtable+4 destructor, invoked by the decoded set drain 0x42aa24.
    /// The port's destructor owner (0x410bbc) must erase the element from the queue.</summary>
    public Action<NativeDeferredOwnerRecord>? Destroy { get; set; }

    /// <summary>0x51fadc: age one frame. The CAR's +0xb30 word is the store that advances;
    /// above the threshold this sets +0x22c bit 30 and dispatches the owner endpoint. The
    /// retire pass never removes the element.</summary>
    public void Retire()
    {
        var motion=Owner?.SourceGeometry?.Motion;
        int next=(motion?.MotionBlockerWord ?? fixtureAge)+1;
        if(motion is not null) motion.MotionBlockerWord=next;
        else fixtureAge=next;
        if(next<=RetireThreshold) return;
        Expired=true;
        if(Owner is { } owner)
            owner.ObjectFlags.Receiver(owner.ObjectFlags.SetBits(RetiredFlag));
        else fixtureFlags|=RetiredFlag;
        Dispatch?.Invoke(this);
    }

    /// <summary>Invoke the element destructor. A genuine destructor owner is required: the
    /// decoded drain names no silent clear, so an unbound destructor is refused by name.</summary>
    public void Destroyed()
    {
        DestructorCalls++;
        var destroy=Destroy??throw new NotSupportedException(
            "No destructor owner bound for the world+0xcc0 element at owner+0x10="+
            Identity+". Native 0x42aa24 invokes the element's vtable+4 destructor, which "+
            "must erase it through 0x410bbc; refusing to clear the set without that owner.");
        destroy(this);
    }
}

/// <summary>The world+0xcc0 deferred-owner set (<c>std::set&lt;Vehicle*&gt;</c>).
///
/// Header model (captured empty state): +0xcc0 colour 0, +0xcc4 root 0, +0xcc8/+0xccc both
/// point at the header itself, +0xcd0 count 0. Insertions are unique by owner identity
/// (std::set ordering by pointer; the port keeps insertion order because no gameplay effect
/// depends on the native address order). Erase is the 0x410bbc destructor path; Drain is the
/// 0x42aa24 world-release path that invokes every remaining element's destructor, and the
/// destructor erases the element itself.</summary>
public sealed class NativeDeferredOwnerQueue
{
    /// <summary>Captured header self address (world+0xcc0 = 0x1570c8c0 in the live capture).</summary>
    public const uint HeaderSelf = 0x1570C8C0;

    private readonly List<NativeDeferredOwnerRecord> records=[];
    public IReadOnlyList<NativeDeferredOwnerRecord> Records => records;

    /// <summary>+0xcd0 element count.</summary>
    public int Count => records.Count;
    /// <summary>+0xcc0 header colour (0 for an empty tree; the port keeps it 0).</summary>
    public uint Colour { get; private set; }
    /// <summary>+0xcc4 root node value identity (0 when empty).</summary>
    public uint Root { get; private set; }
    /// <summary>+0xcc8 header left pointer: the header itself when empty.</summary>
    public uint Left { get; private set; } = HeaderSelf;
    /// <summary>+0xccc header right pointer: the header itself when empty.</summary>
    public uint Right { get; private set; } = HeaderSelf;

    /// <summary>The captured empty header: count 0, root 0, left=right=header, colour 0.</summary>
    public bool HeaderRestored => Count==0&&Colour==0&&Root==0&&
        Left==HeaderSelf&&Right==HeaderSelf;

    /// <summary>Accepted insertions (std::set_M_insert_unique).</summary>
    public int Inserts { get; private set; }
    /// <summary>Erasures through 0x410bbc.</summary>
    public int Erases { get; private set; }

    public NativeDeferredOwnerRecord? Find(uint identity)
    {
        foreach(var record in records)
            if(record.Identity==identity)return record;
        return null;
    }

    public bool Contains(uint identity) => Find(identity) is not null;

    /// <summary>Insert one owner. The std::set key is unique, so a duplicate identity is
    /// refused rather than silently kept twice.</summary>
    public NativeDeferredOwnerRecord Insert(NativeDeferredOwnerRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        if(Contains(record.Identity))
            throw new InvalidOperationException(
                "The world+0xcc0 set already contains an owner at +0x10="+record.Identity+
                "; _Rb_tree insert is unique and returns the existing element.");
        records.Add(record);
        Inserts++;
        UpdateHeader();
        return record;
    }

    /// <summary>Compatibility alias for the pre-card insertion surface.</summary>
    public NativeDeferredOwnerRecord Add(NativeDeferredOwnerRecord record) => Insert(record);

    /// <summary>0x410bbc: erase the element and restore the captured empty header when it was
    /// the last one. Returns false when the record is not in this set.</summary>
    public bool Erase(NativeDeferredOwnerRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        if(!records.Remove(record))return false;
        record.MarkErased();
        Erases++;
        UpdateHeader();
        return true;
    }

    public bool Erase(uint identity)
    {
        var record=Find(identity);
        return record is not null&&Erase(record);
    }

    private void UpdateHeader()
    {
        if(records.Count==0)
        {
            Colour=0;Root=0;Left=HeaderSelf;Right=HeaderSelf;
            return;
        }
        // The native tree is ordered by pointer; the port records the first/last element
        // identity as the begin/end stand-in and documents that limit.
        Colour=0;
        Root=records[0].Identity;
        Left=records[0].Identity;
        Right=records[^1].Identity;
    }

    /// <summary>0x413b1c retire pass: age every element; never removes.</summary>
    public int Retire()
    {
        foreach(var record in records) record.Retire();
        return records.Count;
    }

    /// <summary>0x42aa24 world-release drain: every remaining element's destructor is invoked
    /// and erases itself (0x410bbc), so the count reaches zero and the header is restored.</summary>
    public int Drain()
    {
        int count=records.Count;
        foreach(var record in records.ToArray())
        {
            record.Destroyed();
            if(records.Contains(record))
                throw new InvalidOperationException(
                    "The world+0xcc0 drain invoked the destructor for owner+0x10="+
                    record.Identity+" but the element did not erase itself (0x410bbc); "+
                    "the native count would never reach zero.");
        }
        if(!HeaderRestored)
            throw new InvalidOperationException(
                "The world+0xcc0 drain emptied the set but the header was not restored.");
        return count;
    }
}

/// <summary>The native driver's per-frame count (global 0xf12f74, incremented by 0x360190
/// once per completed frame; captured 68181). Kept as its own owner, separate from the
/// host-owned frame stamp counter at 0xf26458.</summary>
public sealed class NativeFrameCount
{
    public uint Value { get; private set; }
    public NativeFrameCount(uint seed) => Value = seed;
    public uint Advance() => ++Value;
    /// <summary>I4 continuation restore of the decoded frame count (a validated saved word).</summary>
    internal void Set(uint value) => Value = value;
}
