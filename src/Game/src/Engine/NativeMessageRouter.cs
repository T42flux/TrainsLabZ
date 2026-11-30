namespace TrainzLab.Engine;

/// <summary>Per-router posted-message name interning and storage allocation.
///
/// The chain-services decode verified the message frame: ctor 0x8f0150(out, sender, major,
/// minor, destination, &delay); Allocate 0x8f32a0 is a 0x1c-byte refcount-1 storage; Intern
/// 0x8f952c is a per-router name table at router+0x28/+0x2c whose empty name maps to 1 and
/// whose other codes come from the loaded game string table. That table is not present in
/// the tree, so the absolute codes are Unverified: this owner reproduces the interning
/// semantics (per-router table, empty -> 1, stable unique codes, same-name reuse) and records
/// the absolute-code gap instead of inventing game code values.</summary>
public sealed class NativeMessageRouter : IDisposable
{
    private readonly Dictionary<string,ushort> names=new(StringComparer.Ordinal);
    private ushort next=2;
    private bool sourceInitialized;
    private ushort sourceCounter;
    private bool disposed;
    public int Allocated { get; private set; }
    public int Released { get; private set; }
    public int InternedNames => names.Count;

    public sealed record NameEntry(string Name,ushort Code);
    public sealed record SourceState(ushort Counter,IReadOnlyList<NameEntry> Names);

    /// <summary>Fresh original GSRouter: ctor8f5b8c starts +110 at100;
    /// successful Init8f9ab8 interns system then dumpstack. The historical
    /// constructor remains separate for old per-owner continuation contexts.</summary>
    public static NativeMessageRouter CreateSourceInitialized()
    {
        var owner=new NativeMessageRouter{sourceInitialized=true,sourceCounter=100};
        owner.Intern("system");owner.Intern("dumpstack");
        return owner;
    }

    /// <summary>Retain semantic name identity for a refused synchronous world
    /// mutation. Allocation/release diagnostics stay cumulative; no message is
    /// delivered or interned by rollback.</summary>
    internal Action CaptureNameTransaction()
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        var saved=names.ToArray();var savedNext=next;
        var initialized=sourceInitialized;var counter=sourceCounter;
        return ()=>
        {
            names.Clear();foreach(var row in saved)names.Add(row.Key,row.Value);
            next=savedNext;sourceInitialized=initialized;sourceCounter=counter;
        };
    }

    public SourceState CaptureSourceNames()
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        if(!sourceInitialized)throw new InvalidOperationException("Legacy router has no source Init name state.");
        return new(sourceCounter,names.Select(p=>new NameEntry(p.Key,p.Value)).ToArray());
    }

    public static NativeMessageRouter RestoreSourceNames(SourceState state)
    {
        ArgumentNullException.ThrowIfNull(state);ArgumentNullException.ThrowIfNull(state.Names);
        if(state.Counter<102||state.Names.Count!=state.Counter-100)
            throw new InvalidDataException("Saved source router name counter is not a complete admitted table.");
        var owner=new NativeMessageRouter{sourceInitialized=true,sourceCounter=state.Counter};
        ushort expected=101;
        foreach(var entry in state.Names)
        {
            if(string.IsNullOrEmpty(entry.Name)||entry.Name.Contains('\0')||entry.Code!=expected++||
                !owner.names.TryAdd(entry.Name,entry.Code))
                throw new InvalidDataException("Saved source router name identity/order is invalid.");
        }
        if(!owner.names.TryGetValue("system",out var system)||system!=101||
            !owner.names.TryGetValue("dumpstack",out var dump)||dump!=102)
            throw new InvalidDataException("Saved source router lacks its original Init names.");
        return owner;
    }

    /// <summary>The storage allocation lease (0x8f32a0): one live IDisposable per message.
    /// The posted-message storage releases it at final reference.</summary>
    public IDisposable Allocate(NativePostedMessages.AllocationKind kind)
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        Allocated++;
        return new Allocation(this);
    }

    /// <summary>The per-router name table (0x8f952c). Empty names map to 1; every other
    /// name keeps a stable unique code for this router.</summary>
    public ushort Intern(string? name)
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        string value=name??"";
        if(sourceInitialized)
        {
            int zero=value.IndexOf('\0');if(zero>=0)value=value[..zero];
        }
        if(value.Length==0)return 1;
        if(names.TryGetValue(value,out ushort code))return code;
        if(sourceInitialized)code=sourceCounter=unchecked((ushort)(sourceCounter+1));
        else
        {
            if(next==0||next==1)next=2;
            code=next++;
        }
        names[value]=code;
        return code;
    }

    public NativePostedMessages.Services Services => new()
    {
        Allocate=Allocate,
        Intern=Intern,
    };

    public void Dispose()=>disposed=true;

    private sealed class Allocation : IDisposable
    {
        private readonly NativeMessageRouter owner;
        public Allocation(NativeMessageRouter owner)=>this.owner=owner;
        public void Dispose()
        {
            if(!owner.disposed)owner.Released++;
        }
    }
}
