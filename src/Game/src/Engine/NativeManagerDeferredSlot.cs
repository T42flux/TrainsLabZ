namespace TrainzLab.Engine;

/// <summary>The observed driver slot: manager+0x94 holds a slot, manager+0x98 the owner
/// object, manager+0x9c the committed observed value. The readiness query 0x1a8ed0 reads
/// the slot: no owner or zero references -> ready; otherwise the owner's +0xc byte.
/// The deferred action 0x570c6c re-checks the owner (absent -> return), selects one value
/// from three sources and commits it through 0x14a254.</summary>
public sealed class NativeDeferredOwnerState
{
    public uint References { get; set; }    // +0x4
    public byte ReadyByte { get; set; }     // +0xc
    public uint EmbeddedValue { get; set; } // +0x1f4
}

/// <summary>manager+0x94 slot / +0x9c committed value.
///
/// Decoded selections of 0x570c6c:
///  a) manager+0x210 chain (*(*(+0x210)+0xc)+0xc4) retained via the global registry;
///  b) else when world+0xac1 is set, a copy of the owner's embedded value (+0x1f4);
///  c) else a copy of the static global value object at 0xf263f0 (the captured path).
/// The commit (0x14a254) compares with manager+0x9c, writes it on change, fires the
/// wrapper change notification and the owner observer chain. The captured idle frame
/// commits the static value, which already equals the slot, so no store changes.</summary>
public sealed class NativeManagerDeferredSlot
{
    public enum Outcome { NoOwner, Changed, Unchanged }

    public NativeDeferredOwnerState? Owner { get; set; }   // manager+0x98
    public uint CommittedValue { get; private set; }       // manager+0x9c
    public uint? ContactValue { get; set; }                // selection a (+0x210 chain)
    public bool WorldSelector { get; set; }                // world+0xac1
    public Func<uint>? StaticValue { get; init; }          // selection c (0xf263f0 object)
    public List<Action<uint>> Observers { get; } = [];

    // Roll back an unpublished owner mutation without selecting a value or firing observers.
    internal Action CaptureTransaction()
    {
        var owner=Owner;var committed=CommittedValue;var contact=ContactValue;
        var selector=WorldSelector;var observers=Observers.ToArray();
        var references=owner?.References??0;var ready=owner?.ReadyByte??0;
        var embedded=owner?.EmbeddedValue??0;
        return ()=>
        {
            if(owner is not null)
            {owner.References=references;owner.ReadyByte=ready;owner.EmbeddedValue=embedded;}
            Owner=owner;CommittedValue=committed;ContactValue=contact;WorldSelector=selector;
            Observers.Clear();Observers.AddRange(observers);
        };
    }

    public Outcome Run()
    {
        if (Owner is null) return Outcome.NoOwner;
        uint value;
        if (ContactValue is { } contact) value = contact;
        else if (WorldSelector) value = Owner.EmbeddedValue;
        else
        {
            if (StaticValue is null)
                throw new NotSupportedException(
                    "No producer bound for the static deferred value object (native 0xf263f0 " +
                    "GOT 0xe0f270) used by the deferred action 0x570c6c's default selection.");
            value = StaticValue();
        }
        if (value == CommittedValue) return Outcome.Unchanged;
        CommittedValue = value;
        foreach (var observer in Observers) observer(value);
        return Outcome.Changed;
    }
}
