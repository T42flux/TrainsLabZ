namespace TrainzLab.Engine;

/// <summary>One signal's applied aspect, with the store semantics the original was
/// measured doing.
///
/// Written because the gate-1 signal-family producers all read a signal's state and
/// the port had no object that carries it. The behaviour here is not designed: it is
/// the contract of native 0x369bf4 (corpus 0x00379bf4), confirmed by executing that
/// function (tools/research/trace_signal_aspect_store.py) and replayed in the
/// signal-policy host against the transcript it writes.
///
/// Measured behaviour, in the order the original performs it:
///
/// * the state is read out of the applied Soup and stored in BOTH the aspect (+0x450)
///   and the display state (+0x3e4) - the two fields take the same value on this path;
/// * the applied marker at +0x44c is stamped with -2 (0xfffffffe);
/// * the reason token is copied to +0x468 (the executed call's receiver is exactly
///   object+0x468);
/// * the lamp applier (0x367de4) and the clear (0x3680d4) run with the object as
///   their receiver, in that order;
/// * NO write touches the classification word at +0x18. That was measured, not
///   inferred: every case reports classificationTouched = false.
///
/// The store is suppressed entirely - no field write and no follow-up call - when the
/// incoming state equals the stored aspect, the marker is already -2 and the incoming
/// reason token equals the stored one. Re-applying an unchanged aspect is therefore
/// free, and a changed state or a changed reason always re-stores.
///
/// Note the other apply path: native 0x368200 sets the display state to a *mapped*
/// index (it can differ from the aspect) when it applies an updated state. This class
/// models the SetSignalState path only; a caller that needs the mapped display state
/// must supply it from the state machine, not from here.</summary>
public sealed class NativeSignalAspect
{
    /// <summary>The aspect field, object +0x450.</summary>
    public const int StateOffset = NativeSignalPolicy.StateOffset;
    /// <summary>The display-state field, object +0x3e4.</summary>
    public const int DisplayOffset = 0x3E4;
    /// <summary>The applied marker, object +0x44c. -2 means "an aspect was applied".</summary>
    public const int AppliedOffset = 0x44C;
    /// <summary>The reason-token field, object +0x468.</summary>
    public const int ReasonOffset = 0x468;
    /// <summary>The marker value a stored aspect leaves behind.</summary>
    public const uint AppliedToken = 0xFFFFFFFE;

    /// <summary>The applied aspect (object +0x450).</summary>
    public uint State { get; private set; }
    /// <summary>The display state (object +0x3e4); equal to <see cref="State"/> on
    /// this path.</summary>
    public uint Display { get; private set; }
    /// <summary>The applied marker (object +0x44c).</summary>
    public uint Applied { get; private set; }
    /// <summary>The reason token (object +0x468).</summary>
    public uint Reason { get; private set; }

    /// <summary>The driving policy the scanner consumer reads, derived from the
    /// aspect by the execution-verified switch.</summary>
    public uint Policy => NativeSignalPolicy.FromState(State);
    /// <summary>True when the current aspect stops traffic (policy 0).</summary>
    public bool IsBlocking => NativeSignalPolicy.IsBlocking(Policy);
    /// <summary>True once an aspect has been applied and not superseded.</summary>
    public bool HasApplied => Applied == AppliedToken;

    /// <summary>Apply an aspect the way the original's SetSignalState path does.
    /// Returns false when the store is suppressed as a repeat.</summary>
    public bool Apply(uint state, uint reason)
    {
        if (State == state && Applied == AppliedToken && Reason == reason)
            return false;
        State = state;
        Display = state;
        Applied = AppliedToken;
        Reason = reason;
        return true;
    }

    /// <summary>Seed the four fields directly, for restoring a saved signal or
    /// replaying an observed object state. No store semantics are bypassed: this is
    /// the object's raw state, which is what a deserialiser writes.</summary>
    public void Restore(uint state, uint display, uint applied, uint reason)
    {
        State = state;
        Display = display;
        Applied = applied;
        Reason = reason;
    }
}
