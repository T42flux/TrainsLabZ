namespace TrainzLab.Engine;

/// <summary>Exact C# port of the recovered native MOSignal schedule tick
/// (native 0x36f4a0) as already expressed by the reference
/// <c>src/ScriptVm/native_signal_scheduler.py</c>.
///
/// This is the compile-time owner of the scheduler law only. It deliberately does
/// not know about scripts: the caller supplies the refresh body and the shared
/// random word. The law, in the reference's own order:
///
/// 1. the schedule's dirty word is refreshed from the object's live dirty word;
/// 2. a pending command (-1 none, -2 reset, other = aspect) is applied first and
///    terminates the tick (owner state/kind, elapsed = 1.0, cache cleared);
/// 3. otherwise elapsed accumulates binary32 and the strict <c>elapsed &gt; 0.5</c>
///    gate decides eligibility (exactly <c>&gt;</c>, never <c>&gt;=</c>);
/// 4. an ineligible or clean signal returns without touching anything;
/// 5. an eligible dirty signal is cleared BEFORE its refresh, so a real dirty
///    write during the refresh survives into the next tick;
/// 6. the shared original RNG supplies one word for the jitter:
///    <c>jitter = (float)((double)(float)0.1 / 4294967295.0 * word)</c>, and the
///    stored elapsed becomes its sign-flipped value (a negative jitter), which is
///    what the source does instead of zeroing the accumulator.
///
/// No float is rounded through JSON and no collection index is an identity: the
/// caller owns the signal objects and passes them in owner order.</summary>
public sealed class NativeSignalScheduler83
{
    /// <summary>One schedule row, the same fields the reference carries in
    /// <c>es.obj.data['native_schedule']</c>.</summary>
    public sealed class Schedule
    {
        public uint Flags;
        public int Pending = -1;
        public uint PendingKind;
        public float Elapsed;
        public uint OwnerState;
        public uint OwnerKind;
        public uint Cache;
        public uint CachedKind = uint.MaxValue;
    }

    /// <summary>Counters for the compiled path. They are the honest measure of
    /// what ran: an eligible clean signal increments <see cref="EligibleClean"/>
    /// without a refresh, and a refresh that the permission owner refuses does
    /// not count as an executed body.</summary>
    public sealed class Counters
    {
        public int Ticks;
        public int PendingApplied;
        public int PendingResets;
        public int EligibleDirty;
        public int EligibleClean;
        public int DirtyClears;
        public int Refreshes;
        public int Refusals;
        public int JitterDraws;
        public int SurvivingDirtyWrites;
    }

    public Counters Totals { get; } = new();

    /// <summary>0.1f as the source stores it (the double promotion below must see
    /// the binary32 literal, not 0.1).</summary>
    private const float JitterScale = 0.1f;
    private const double WordMaximum = 4294967295.0;

    /// <summary>The source's sign flip, expressed on the exact bits so that a zero
    /// jitter becomes negative zero like the native code.</summary>
    public static float Negate(float value)
        => BitConverter.UInt32BitsToSingle(BitConverter.SingleToUInt32Bits(value) ^ 0x80000000u);

    /// <summary><c>reset_owner</c> / original 0x367720 jump table including the
    /// out-of-range default: 0 for 0, 1 for the caution group, 2 for 1..39
    /// otherwise.</summary>
    public static void ResetOwner(Schedule state)
    {
        uint kind = state.PendingKind;
        state.OwnerState = kind is 1 or 2 or 3 or 4 or 7 or 11 or 12 or 13 or 14 or 15
            or 16 or 17 or 18 or 19 or 20 or 31 or 32 or 33 ? 1u
            : kind is >= 1 and <= 39 ? 2u
            : 0u;
    }

    /// <summary>The source jitter for one random word.</summary>
    public static float Jitter(uint word)
        => word == 0 ? 0f
            : (float)((double)JitterScale / WordMaximum * (double)word);

    /// <summary>One schedule tick. <paramref name="dirtyWord"/> is the owner's live
    /// dirty word (it is cleared when the tick consumes it, exactly as the
    /// reference clears <c>data['native_dirty_word']</c>).
    /// <paramref name="randomWord"/> is only called for a refreshed body.
    /// Returns true when a refresh body ran and was not refused.</summary>
    public bool Tick(Schedule state, float dt, ref uint dirtyWord,
        Func<bool>? refresh, Func<uint>? randomWord, Action? reset)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!float.IsFinite(dt) || dt < 0f)
            throw new ArgumentOutOfRangeException(nameof(dt));
        Counters t = Totals;
        t.Ticks++;
        state.Flags = dirtyWord;
        if (state.Pending != -1)
        {
            t.PendingApplied++;
            if (state.Pending != -2) state.OwnerState = unchecked((uint)state.Pending);
            state.OwnerKind = state.PendingKind;
            state.Elapsed = 1.0f;
            if (state.Pending == -2)
            {
                t.PendingResets++;
                reset?.Invoke();
            }
            state.Cache = 0;
            state.CachedKind = uint.MaxValue;
            return false;
        }
        state.Elapsed = state.Elapsed + dt;
        if (!(state.Elapsed > 0.5f)) return false;
        if (state.Flags == 0)
        {
            t.EligibleClean++;
            return false;
        }
        t.EligibleDirty++;
        state.Flags = 0;
        dirtyWord = 0;
        t.DirtyClears++;
        bool ran = refresh is not null && refresh();
        if (!ran)
        {
            // The reference keeps the cleared dirty word: a refused refresh is
            // not silently retried with a fabricated body.
            t.Refusals++;
            return false;
        }
        t.Refreshes++;
        uint word = randomWord is null ? 0u : randomWord();
        if (word != 0) t.JitterDraws++;
        state.Elapsed = Negate(Jitter(word));
        // A real ForceUpdate during the body belongs to the next query.
        state.Flags = dirtyWord;
        if (state.Flags != 0) t.SurvivingDirtyWrites++;
        return true;
    }
}
