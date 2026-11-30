namespace TrainzLab.Engine;

/// <summary>The one membership serial counter behind manager +0x20c.
///
/// Verified as a single shared global rather than one counter per function: 0x5759f8
/// remove and 0x56f668 add load different pool literals and add different offsets, but
/// both resolve to the same address (Ghidra 0x00f24f18). Two counters would produce
/// different serials for the same operation sequence, so this is deliberately one
/// static.</summary>
public static class NativeMembershipSerial
{
    private static int next = 1;
    private static readonly object serialGate = new();
    [ThreadStatic] private static Transaction? provisional;
    /// <summary>Post-increment: the returned value is stored, the counter advances.
    /// A synchronous split reserves provisional serials and publishes the cursor on commit.</summary>
    public static int Next()
    {
        if(provisional is { } transaction)return transaction.Take();
        lock(serialGate)return next++;
    }
    public static int Peek
    {
        get
        {
            if(provisional is { } transaction)return transaction.Cursor;
            lock(serialGate)return next;
        }
    }

    /// <summary>Reserve this thread's synchronous membership writes without changing the
    /// process-global cursor. A refused split discards its reservation; no global counter is
    /// rewound. A concurrent writer makes commit refuse rather than reissue its serials.</summary>
    internal static Transaction BeginTransaction()
    {
        if(provisional is not null)
            throw new InvalidOperationException("A native membership transaction is already active.");
        lock(serialGate)return provisional=new Transaction(next);
    }
    internal sealed class Transaction : IDisposable
    {
        private readonly int start;
        internal int Cursor { get; private set; }
        private bool finished;
        internal Transaction(int start){this.start=start;Cursor=start;}
        internal int Take()
        {
            if(finished)throw new InvalidOperationException("The native membership reservation is closed.");
            return Cursor++;
        }
        internal void Commit()
        {
            if(finished || !ReferenceEquals(provisional,this))
                throw new InvalidOperationException("The native membership reservation is not active.");
            lock(serialGate)
            {
                if(next!=start)
                    throw new InvalidOperationException("Another native membership writer changed the reserved serial cursor.");
                next=Cursor;
                finished=true;
                provisional=null;
            }
        }
        public void Dispose()
        {
            if(ReferenceEquals(provisional,this))provisional=null;
            finished=true;
        }
    }

    /// <summary>Tests and validated fresh-process restoration. Never rewinds a live reservation.</summary>
    public static void Reset(int value=1)
    {
        if(provisional is not null)
            throw new InvalidOperationException("Cannot replace a reserved native membership serial cursor.");
        lock(serialGate)next=value;
    }
}

/// <summary>Ordered member collection at manager +0x1d0 for one manager.
///
/// The native container is a deque, but its placement decision is not a deque detail:
/// 0x56f668 places a new member using endpoint identity. The comparison helper
/// 0x51d8c0 returns 1 when the new vehicle's front endpoint (+0x488) is the existing
/// member object, 2 when its rear endpoint (+0x4b8) is, and 0 otherwise; the deque
/// fullness test (begin == lastNode + count*4 + 8) is true exactly when the collection
/// holds one element, which is the branch that compares the new vehicle against that
/// single member's endpoints. Members are therefore ordered by coupling adjacency,
/// not by arrival.</summary>
public sealed class NativeManagerMembers<TVehicle> where TVehicle:class
{
    private static long mutationVersion931;
    internal static long MutationVersion931=>System.Threading.Volatile.Read(ref mutationVersion931);
    private static void Changed931()=>System.Threading.Interlocked.Increment(ref mutationVersion931);
    private readonly List<TVehicle> ordered=new();
    /// <summary>+0xe8: cleared when it refers to the member being removed.</summary>
    public TVehicle? ClearedMember { get; set; }
    public IReadOnlyList<TVehicle> Ordered => ordered;
    public int Count => ordered.Count;
    public TVehicle? First => ordered.Count==0?null:ordered[0];
    public TVehicle? Last => ordered.Count==0?null:ordered[^1];
    public bool Contains(TVehicle member) => ordered.Contains(member);

    /// <summary>Compatibility collection-only insertion. Callers with a native
    /// manager-link owner use the complete endpoint/byte overload below.</summary>
    public void Insert(TVehicle member,Func<TVehicle,TVehicle?> frontOf,Func<TVehicle,byte> linkFlagOf)
        =>InsertNative(ordered,member,frontOf,_=>null,linkFlagOf,null);

    /// <summary>Original 0x56f668: empty preserves the incoming link byte;
    /// singleton reads rear then front and the existing byte; longer chains use
    /// 0x51d8c0(new,first). A nonempty insertion derives and writes the new link
    /// byte through 0x51d834(new,end) before mutating the ordered collection.</summary>
    public void Insert(TVehicle member,Func<TVehicle,TVehicle?> frontOf,
        Func<TVehicle,TVehicle?> rearOf,Func<TVehicle,NativeMemberManagerLink?> linkOf)
        =>InsertNative(ordered,member,frontOf,rearOf,linkOf);

    internal static void InsertNative(List<TVehicle> members,TVehicle member,
        Func<TVehicle,TVehicle?> frontOf,Func<TVehicle,TVehicle?> rearOf,
        Func<TVehicle,NativeMemberManagerLink?> linkOf)
        =>InsertNative(members,member,frontOf,rearOf,car=>linkOf(car)?.ByteC??0,
            car=>{var link=linkOf(car);return link is null?null:value=>link.ByteC=value;});

    internal static void InsertNative(List<TVehicle> members,TVehicle member,
        Func<TVehicle,TVehicle?> frontOf,Func<TVehicle,TVehicle?> rearOf,
        Func<TVehicle,byte> linkFlagOf,Func<TVehicle,Action<byte>?>? acquireLinkFlagWriter)
    {
        // Preserve the existing port duplicate guard; native callers admit a
        // member only once through their manager rebind owner.
        if(members.Contains(member))return;
        if(members.Count==0){members.Add(member);Changed931();return;}
        var first=members[0];bool prepend;
        if(members.Count==1)
        {
            // 56f998 rear arm precedes 56f9c0 front arm. Do not collapse
            // this into an OR: even both-endpoint input has ordered semantics.
            if(ReferenceEquals(rearOf(first),member))prepend=linkFlagOf(first)!=0;
            else if(ReferenceEquals(frontOf(first),member))prepend=linkFlagOf(first)==0;
            else prepend=false;
        }
        else prepend=ReferenceEquals(frontOf(member),first)||ReferenceEquals(rearOf(member),first);
        var end=prepend?members[0]:members[^1];
        // Native retains NEW.link before calling the relation helper. Capture
        // its writer now, so an accessor cannot silently redirect the store.
        var writeLink=acquireLinkFlagWriter?.Invoke(member);
        byte relation;
        // Original 51d834 endpoint reads and short-circuit order.
        if(ReferenceEquals(frontOf(member),end))relation=ReferenceEquals(frontOf(end),member)?(byte)0:(byte)1;
        else if(!ReferenceEquals(rearOf(member),end))relation=1;
        else if(ReferenceEquals(frontOf(end),member))relation=1;
        else relation=ReferenceEquals(rearOf(end),member)?(byte)0:(byte)1;
        byte direction=linkFlagOf(end)==relation?(byte)1:(byte)0;
        writeLink?.Invoke(direction);
        if(prepend)members.Insert(0,member);else members.Add(member);
        Changed931();
    }

    public bool Remove(TVehicle member)
    {if(!ordered.Remove(member))return false;Changed931();return true;}
    public void Clear(){if(ordered.Count==0)return;ordered.Clear();Changed931();}

    /// <summary>I4 continuation: install the SAVED native order after the collection was
    /// rebuilt from the physical peers. The insert rule above reproduces the adjacency of a
    /// stable consist, but a split/rejoin leaves the manager collection in the order the
    /// rejoin produced, which is not always the roster/adjacency order; storing that order
    /// and restoring it is what makes the manager's lead/rear reads continue. The input must
    /// be exactly the current member set (no loss, no duplication).</summary>
    public void RestoreOrder(IReadOnlyList<TVehicle> order)
    {
        ArgumentNullException.ThrowIfNull(order);
        if(order.Count!=ordered.Count||order.Distinct().Count()!=order.Count||
            !order.ToHashSet().SetEquals(ordered))
            throw new InvalidDataException("Saved native manager member order is not a permutation of its members.");
        ordered.Clear();
        ordered.AddRange(order);
        Changed931();
    }
}

/// <summary>Positive effects of 0x5759f8 remove and 0x56f668 add against retained
/// manager/member state.
///
/// Only effects that are readable in the original are performed. The permission
/// predicate is the same object for both functions - manager +0x1bc dereferenced to
/// +0xbc0 - and is deliberately not the rebind receiver's guard, which reads car
/// +0x2a4 instead; the decompiled add and remove bodies both reduce to the same
/// admission test, which Is Admitted below reproduces exactly.
///
/// The four reset stores are one zero word each. Both functions load that word from
/// their own pool entry and both entries read 0x00000000, so the stores are zeros and
/// not a copied value.</summary>
public static class NativeManagerLifecycle<TVehicle,TManager>
    where TVehicle:class where TManager:class
{
    public sealed class Services
    {
        public required NativeManagerMembers<TVehicle> Members { get; init; }
        public required NativeManagerState State { get; init; }
        /// <summary>manager +0x1bc dereferenced to +0xbc0.</summary>
        public required Func<TManager,NativeManagerRebind.Permission?> Permission { get; init; }
        /// <summary>vehicle +0xc24: the specification frame with +0x34 and +0x2cc.</summary>
        public required Func<TVehicle,NativeSpecificationFrame?> Specification { get; init; }
        /// <summary>vehicle +0x40c, whose +8 word is bound on attach and cleared on removal.</summary>
        public required Func<TVehicle,NativeMemberManagerLink?> ManagerLink { get; init; }
        /// <summary>The manager's allocated native identity used as the link token
        /// (native stores the biased TrainControls pointer; the port stores the identity).</summary>
        public required Func<TManager,uint> ManagerIdentity { get; init; }
        /// <summary>vehicle +0x408. Adding a member does NOT store the mode at +0x408:
        /// it calls a helper with (vehicle+0x408, manager+0xd8), and that helper writes
        /// the mode to the holder's own +0xc after an equality guard, so the mode field
        /// is at vehicle +0x414 and a second call with the same mode writes nothing.
        /// Confirmed by disassembling both 0x56f668 and the helper it reaches.</summary>
        public required Action<TVehicle,uint> SetConnectedMode { get; init; }
        /// <summary>Native +0x488 peer. Which physical side this is remains unverified;
        /// see the note on Insert.</summary>
        public required Func<TVehicle,TVehicle?> FrontEndpoint { get; init; } // +0x488
        /// <summary>Native +0x4b8 peer.</summary>
        public required Func<TVehicle,TVehicle?> RearEndpoint { get; init; }  // +0x4b8
        public required Func<TManager,uint> Mode { get; init; }               // +0xd8
        /// <summary>manager+0xf0 cursor, advanced past the removed member by native
        /// 0x13ff10. This is NOT a notification: the helper takes
        /// (cursor, vehicle, manager), acts only when the cursor's current element is
        /// that vehicle, resets the cursor entirely when the collection holds exactly
        /// one member, and otherwise moves it to the next member. It runs BEFORE the
        /// erase, so the count still includes the member being removed.</summary>
        public required Action<TVehicle,TManager> AdvanceCursorFirst { get; init; }
        /// <summary>manager+0x124 cursor, same helper and semantics.</summary>
        public required Action<TVehicle,TManager> AdvanceCursorSecond { get; init; }
        /// <summary>Native 0x5792d0: recompute the manager's aggregate over its
        /// counted members. Not a notification - it walks the collection, stores the
        /// frame word, sums a per-member value for every member whose specification
        /// byte +0x2cc is zero and writes the average. Called at the tail of BOTH
        /// add and remove, after the dirty flag.</summary>
        public required Action<TManager> RecomputeAggregate { get; init; }
        /// <summary>Native 0x579178: orientation consistency over counted members.
        /// Every counted member whose specification byte +0x2a4 is also zero yields a
        /// sign from its manager link's +0xc byte; the walk returns as soon as two
        /// members disagree, so mixed orientation stops it rather than being summed.</summary>
        public required Action<TManager> ValidateMemberOrientation { get; init; }
        /// <summary>The per-member value 0x5792d0 sums: native reads
        /// *(*(member+0x40c)+0x10)+0x174, which is the loaded specification's
        /// MaxSpeedMps through GameplayControlSpecification.</summary>
        public required Func<TVehicle,float> MemberValue { get; init; }
        /// <summary>manager +0x218: the secondary registration collection, walked when a
        /// removal leaves the manager with no members. Most members never register, so an
        /// empty collection is the ordinary case rather than a missing effect.</summary>
        public required Func<IEnumerable<NativeSecondaryRegistration>> SecondaryOwners { get; init; }
        public required Action<NativeSecondaryRegistration,TManager> UnregisterFromSecondary { get; init; }
        public required Action ClearSecondary { get; init; }
        /// <summary>The process-global word stored into vehicle +0xc24's +0x34.
        /// Both functions read it through a data slot rather than a literal.</summary>
        public required Func<uint> FrameWord { get; init; }
    }

    /// <summary>The add and remove admission test, identical in both bodies:
    /// denied only when the owner exists, has a non-zero +4 word, has a zero +0xc
    /// byte and is not the incoming context.</summary>
    public static bool IsAdmitted(NativeManagerRebind.Permission? owner,
        NativeManagerRebind.Permission? context)
        =>owner is null||owner.Active==0||owner.Unrestricted!=0||ReferenceEquals(owner,context);

    /// <summary>A member is counted when its specification frame byte +0x2cc is zero.
    /// Add increments the declared count when the inverted byte is non-zero; remove
    /// decrements when the byte is zero. The two conditions are the same test.</summary>
    public static bool IsCounted(byte specificationByte2cc) => specificationByte2cc==0;

    public static bool Remove(TManager manager,TVehicle vehicle,
        NativeManagerRebind.Permission? context,Services services)
    {
        if(vehicle is null)return false;
        if(!services.Members.Contains(vehicle))return false;
        if(!IsAdmitted(services.Permission(manager),context))return false;

        var state=services.State;
        state.MembershipSerial=NativeMembershipSerial.Next();
        if(ReferenceEquals(services.Members.ClearedMember,vehicle))
            services.Members.ClearedMember=null;
        services.AdvanceCursorFirst(vehicle,manager);
        services.AdvanceCursorSecond(vehicle,manager);
        var spec=services.Specification(vehicle);
        bool counted=spec is not null&&IsCounted(spec.Byte2cc);
        services.Members.Remove(vehicle);
        if(spec is not null)spec.Word34=services.FrameWord();
        if(counted)state.DeclaredMemberCount-=1;
        if(services.Members.Count==0)
        {
            // Native walks the +0x218 records and erases this manager from each record's
            // +0xac manager list before clearing the collection.
            foreach(var entry in services.SecondaryOwners())
                services.UnregisterFromSecondary(entry,manager);
            services.ClearSecondary();
        }
        services.ManagerLink(vehicle)?.Clear();
        state.PostPending=1;                       // +1f5
        services.RecomputeAggregate(manager);      // 0x5792d0
        state.SpeedFactor=0f;                      // +2cc
        state.TrainLength=0f;                      // +1e4
        state.Clearance=0f;                        // +2c4
        state.BrakingSpan=0f;                      // +2c8
        return true;
    }

    public static bool Add(TManager manager,TVehicle vehicle,
        NativeManagerRebind.Permission? context,Services services)
    {
        if(vehicle is null)return false;
        if(!IsAdmitted(services.Permission(manager),context))return false;

        var state=services.State;
        state.MembershipSerial=NativeMembershipSerial.Next();
        // The four resets happen before the count and before insertion in add, the
        // reverse of remove's order.
        state.SpeedFactor=0f;                      // +2cc
        state.TrainLength=0f;                      // +1e4
        state.Clearance=0f;                        // +2c4
        state.BrakingSpan=0f;                      // +2c8
        var spec=services.Specification(vehicle);
        bool counted=spec is not null&&IsCounted(spec.Byte2cc);
        if(spec is not null)spec.Word34=services.FrameWord();
        if(counted)state.DeclaredMemberCount+=1;
        services.SetConnectedMode(vehicle,services.Mode(manager));   // +0x408 <- manager+0xd8
        // Native 0x51fc78 SetManager binds the manager into the member link; the same
        // writer is reached from the consist/coupling walk. Membership add itself does not
        // write the word in the original, so the port's attach path performs the bind here.
        // Initial scene binding adds members before identities are allocated; that walk is
        // completed by the world install once the managers have their allocated identities.
        uint managerIdentity=services.ManagerIdentity(manager);
        if(managerIdentity!=0)
            services.ManagerLink(vehicle)?.Bind(managerIdentity);
        // The insertion reads the first member's +0xc link byte, so the accessor is the
        // manager link, not the rear endpoint.
        services.Members.Insert(vehicle,services.FrontEndpoint,services.RearEndpoint,
            services.ManagerLink);
        if(counted)services.ValidateMemberOrientation(manager);      // 0x579178
        state.PostPending=1;                       // +1f5
        state.Timer=2f;                            // +15c = 0x40000000
        services.RecomputeAggregate(manager);      // 0x5792d0
        return true;
    }
}

/// <summary>One record of the manager's +0x218 secondary registration collection.
///
/// Native indexes these as 12-byte records whose third word points at an object, and
/// that object carries a list of managers at its +0xac. When a removal empties a
/// manager, the manager is erased from every record's list and the collection is then
/// cleared. The list is modelled as managers rather than vehicles because that is what
/// the native +0xac collection holds.
///
/// NOTE: no producer in the port registers into this collection yet. The walk is
/// implemented and exercised, but until a live owner registers, a manager emptying
/// with this collection empty is the ordinary case rather than a completed cleanup.</summary>
public sealed class NativeSecondaryRegistration
{
    private readonly List<object> managers=new(); // +0xac
    public IReadOnlyList<object> Managers => managers;
    public bool Register(object manager)
    {
        if(managers.Contains(manager))return false;
        managers.Add(manager);return true;
    }
    public bool Unregister(object manager)=>managers.Remove(manager);
}

/// <summary>manager +0x218, one per manager.</summary>
public sealed class NativeSecondaryRegistry
{
    private readonly List<NativeSecondaryRegistration> entries=new();
    public IReadOnlyList<NativeSecondaryRegistration> Entries => entries;
    public void Add(NativeSecondaryRegistration entry)=>entries.Add(entry);
    public void Clear()=>entries.Clear();
}

/// <summary>Retained iteration cursor stored on a manager at +0xf0 and +0x124.
///
/// Native 0x13ff10 advances one of these when a member is removed, so that a cursor
/// resting on the removed member does not dangle. The helper acts only when the
/// cursor's current element IS the removed vehicle, and resets the cursor outright when
/// the collection holds exactly one member - which is the case where there is no next
/// element to move to. It is invoked before the collection erase, so the count it sees
/// still includes the member being removed.</summary>
public sealed class NativeMemberCursor<TVehicle> where TVehicle:class
{
    public TVehicle? Current { get; private set; }
    public bool Exhausted { get; private set; }
    internal void Restore(TVehicle? current, bool exhausted)
    { Current=current; Exhausted=exhausted; }

    public void Seek(TVehicle member)
    {
        Current=member;Exhausted=false;
    }
    public void AdvancePast(TVehicle removed,IReadOnlyList<TVehicle> members)
    {
        if(!ReferenceEquals(Current,removed))return;
        if(members.Count==1)
        {
            Current=null;Exhausted=true;return;
        }
        int index=-1;
        for(int i=0;i<members.Count;i++)
            if(ReferenceEquals(members[i],removed)){index=i;break;}
        if(index<0){Current=null;Exhausted=true;return;}
        int next=index+1;
        if(next>=members.Count){Current=null;Exhausted=true;return;}
        Current=members[next];Exhausted=false;
    }
}

/// <summary>Native aggregates recomputed at the tail of add and remove.
///
/// These were previously modelled as notifications and were wrong. 0x5792d0 walks the
/// member collection, publishes the frame word and averages a per-member value over the
/// counted members: it starts at 0.0, falls back to 50.0 when nothing is counted, and
/// writes the running value to +0xe4 and the average to +0xe0. 0x579178 walks the same
/// collection to check that counted members agree on orientation, returning as soon as
/// two disagree.</summary>
public static class NativeManagerAggregate
{
    /// <summary>fRam00579410, the accumulator's initial value: 0.0.</summary>
    public const float InitialValue=0f;
    /// <summary>fRam00579414, the value written when no member is counted: 50.0.</summary>
    public const float EmptyValue=50f;

    /// <summary>The per-member +0x174 maximum speed the aggregate reads. A car that carries its
    /// own loaded engine specification uses it. A car without one (a wagon) has no +0x174 of its
    /// own in the port's catalog; the consist's loaded maximum speed is the limit the car
    /// actually runs under, so the fallback is that limit and never 0. A zero value here is not
    /// harmless: the demand request divides by this store (demand = sqrt(queried/Scale)), so a
    /// 0 makes the quotient infinite and pins the force path at full throttle whatever the
    /// obstacle scan returns.</summary>
    public static float MemberMaximumSpeed(EngineData? engine,float ownerLimit)
        => engine is { MaxSpeedMps: >0f } loaded ? loaded.MaxSpeedMps
            : ownerLimit > 0f ? ownerLimit
            : EmptyValue;

    public static void Recompute<TVehicle>(NativeManagerState state,IReadOnlyList<TVehicle> members,
        uint frameWord,Func<TVehicle,NativeSpecificationFrame?> specification,
        Func<TVehicle,float> memberValue)
        where TVehicle:class
    {
        state.Scale=InitialValue;                  // +e4
        state.AverageMemberValue=InitialValue;     // +e0
        int counted=0;
        float sum=InitialValue;
        float running=InitialValue;
        for(int i=0;i<members.Count;i++)
        {
            var spec=specification(members[i]);
            if(spec is not null)spec.Word34=frameWord;
            if(spec is null||!IsCounted(spec.Byte2cc))continue;
            counted++;
            float value=memberValue(members[i]);
            sum+=value;
            // The original tracks a running value across counted members.
            running=value;
        }
        if(counted==0){state.Scale=EmptyValue;state.AverageMemberValue=EmptyValue;return;}
        state.Scale=running;
        state.AverageMemberValue=sum/counted;
    }

    /// <summary>Returns false when counted members disagree on orientation, which is
    /// where the original stops walking.</summary>
    public static bool OrientationAgrees<TVehicle>(IReadOnlyList<TVehicle> members,
        Func<TVehicle,NativeSpecificationFrame?> specification,
        Func<TVehicle,NativeMemberManagerLink?> managerLink)
        where TVehicle:class
    {
        int sign=0;
        for(int i=0;i<members.Count;i++)
        {
            var spec=specification(members[i]);
            if(spec is null||!IsCounted(spec.Byte2cc))continue;
            if(spec.Byte2a4!=0)continue;
            var link=managerLink(members[i]);
            int current=link is null||link.ByteC==0?1:-1;
            if(sign!=0&&current!=sign)return false;
            sign=current;
        }
        return true;
    }

    public static bool IsCounted(byte specificationByte2cc)=>specificationByte2cc==0;
}

/// <summary>vehicle +0xc24 specification frame. Only the two words the membership
/// functions touch are modelled; the rest of the frame keeps its own owners.</summary>
public sealed class NativeSpecificationFrame
{
    public uint Word34 { get; set; }   // +0x34
    public byte Byte2a4 { get; set; }  // +0x2a4, read by 0x579178
    public byte Byte2cc { get; set; }  // +0x2cc
    /// <summary>+0x2d0: the car's FLOAT tare mass (11,000..116,000 kg on the captured cars).
    /// The executed inputs decode proves the +0x410 pair is momentum/mass and SecondPost's
    /// step 5 computes total mass as (float)this + product/cargo mass; the earlier
    /// frame-time reading is superseded.</summary>
    public float Value2d0 { get; set; }
    /// <summary>+0x38: the shared frame's use token (atomic inc/dec around the stamp).</summary>
    public NativeFrameUseToken UseToken { get; } = new();
}

/// <summary>vehicle +0x40c manager link. Removal clears +8; the +0xc byte is read by
/// the insertion's adjacency branch.
///
/// The executed inputs decode shows the native +8 word is a BIASED TrainControls pointer:
/// word = manager ? manager+0xa0 : 0, and the only nonzero writer is native 0x51fc78
/// (SetManager), reached from the consist/coupling walk and the save loader; membership add
/// never writes it and remove clears it. Raw pointers are meaningless in the port, so the
/// binder stores the manager's allocated native identity as the token (the identity pool
/// never issues 0, and the 0xa0 sentinel is preserved as a detached-equivalent value).</summary>
public sealed class NativeMemberManagerLink
{
    public uint Word8 { get; private set; }  // +0x8, bound on attach, cleared on removal
    public byte ByteC { get; set; }          // +0xc, read during insertion

    /// <summary>Bind the owning manager (native 0x51fc78 SetManager).</summary>
    public void Bind(uint managerIdentity)
    {
        if (managerIdentity == 0)
            throw new ArgumentOutOfRangeException(nameof(managerIdentity),
                "A manager link must name an allocated identity; zero means detached.");
        Word8 = managerIdentity;
    }

    /// <summary>Detach (native 0x541e24 / remove 0x5759f8 store zero).</summary>
    public void Clear() => Word8 = 0;

    public bool IsBound => Word8 != 0 && Word8 != 0xa0;
}

/// <summary>The process-global frame counter stored into specification frame +0x34
/// (native 0xf26458; captured 160399). The executed inputs decode found no writer in
/// reachable simulation code - the movement tick, manager main and post all leave it
/// unchanged - so the port owns the counter at the frame driver level: it advances once per
/// completed world frame, never inside a simulation callback.</summary>
public sealed class NativeFrameStampCounter
{
    public uint Current { get; private set; }
    public NativeFrameStampCounter(uint seed = 0) => Current = seed;
    public uint Advance() => ++Current;
    /// <summary>I4 continuation restore of the host frame stamp word.</summary>
    internal void Set(uint value) => Current = value;
}
