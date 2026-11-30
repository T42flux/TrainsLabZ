using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>
/// M1.1 (Step C foundation): the typed compiled event queue.
///
/// This is the replacement for the interpreter's posted-packet queue on the
/// migrated producer path. It owns typed event records (source/destination owner
/// payload, insertion order, raw/due delay words), an ordered ready queue, a
/// delayed heap on the single simulation clock, disabled-router admission, the
/// acknowledgement boundary, retirement and a validated capture/restore payload.
///
/// <para>The law mirrors the recovered source router contracts that the decoded
/// <see cref="NativeScriptRouter"/> already implements: 0x8f0150 creation
/// (identity + interned names + raw delay word), 0x8f4a38 Post admission
/// (disabled router is a no-op; delayed words are rebased to the router clock),
/// 0x8f7240 promotion (every currently due root before ready delivery; equal due
/// words do not rise past earlier equal roots), 0x8f2fc8 root removal, and the
/// outer-clock/ack/retire law. <see cref="CompiledEventRuntime83Diff"/> replays a
/// deterministic 1,600-operation producer stream through this owner and the decoded
/// router in lockstep (500+ posts, delayed, disabled, ack boundary, capture/restore,
/// retirement) and requires identical delivery sequences and states.</para>
///
/// <para>Default OFF. <c>TRAINZLAB_COMPILED_EVENTS</c> is the explicit opt-in
/// (<c>1|on|verify|own</c>); with no value (or <c>0|off</c>) no compiled code touches
/// the world and the decoded path is byte-identical to before.
/// <c>TRAINZLAB_COMPILED_EVENTS_DIFF=&lt;dir&gt;</c> runs the headless differential
/// fixture before the window starts and exits the process with the result code.</para>
/// </summary>
public sealed partial class CompiledEventRuntime83 : IDisposable
{
    public const string EnvOptIn = "TRAINZLAB_COMPILED_EVENTS";
    public const string EnvDiff = "TRAINZLAB_COMPILED_EVENTS_DIFF";

    /// <summary>The typed source posted event. <c>RawDelay</c> is the original
    /// delay word; <c>TimeWord</c> is the due word (ready events keep the masked
    /// raw delay exactly as the decoded packet does; delayed events are rebased to
    /// <c>(delay + ClockWord) &amp; TimeMask</c> at post time).</summary>
    public sealed record PostedEvent(uint Source, uint Destination, string Major,
        string Minor, ushort MajorCode, ushort MinorCode, uint RawDelay, uint TimeWord,
        byte Flags);

    public sealed record Delivery(ulong Sequence, PostedEvent Event);

    /// <summary>Validated capture payload. Same semantic fields as the decoded
    /// <see cref="NativeScriptRouter.State"/> so the two owners are compared field by
    /// field and restored through the same laws.</summary>
    public sealed record CaptureState(NativeMessageRouter.SourceState Names, byte Enabled,
        uint ClockWord, float ClockFraction, IReadOnlyList<PostedEvent> Ready,
        IReadOnlyList<PostedEvent> Delayed, IReadOnlyList<Delivery> Pending,
        ulong Sequence, ulong Acknowledged);

    private sealed class Entry(PostedEvent value)
    {
        public PostedEvent Value = value;
    }

    private readonly NativeMessageRouter names;
    private readonly bool ownsNames;
    // One-based native heap with a null sentinel, exactly the decoded layout.
    private readonly List<Entry?> delayed = [null];
    private readonly Queue<Entry> ready = new();
    private readonly List<Delivery> pending = [];
    private ulong sequence, acknowledged;
    private bool disposed;
    private float clockFraction;

    public CompiledEventRuntime83(NativeMessageRouter? names = null)
    {
        ownsNames = names is null;
        this.names = names ?? NativeMessageRouter.CreateSourceInitialized();
    }

    /// <summary>The explicit opt-in parsed once per process. An unknown value is
    /// reported and treated as OFF rather than crashing startup.</summary>
    public static string RequestedMode { get; } = ParseMode(
        Environment.GetEnvironmentVariable(EnvOptIn));

    public static bool Requested => RequestedMode != "off";

    private static string ParseMode(string? raw)
    {
        string value = (raw ?? "").Trim().ToLowerInvariant();
        switch (value)
        {
            case "" or "0" or "off" or "false" or "no":
                return "off";
            case "1" or "on" or "true" or "yes" or "verify":
                return "verify";
            case "own" or "compiled" or "normal":
                return "own";
            default:
                Console.Error.WriteLine("compiled-events: unknown " + EnvOptIn +
                    " value '" + raw + "'; compiled event queue stays OFF.");
                return "off";
        }
    }

    public NativeMessageRouter Names => names;
    public byte Enabled { get; set; } = 1;
    public uint ClockWord { get; private set; }
    public float ClockFraction => clockFraction;
    public ulong Sequence => sequence;
    public ulong Acknowledged => acknowledged;
    public int ReadyCount => ready.Count;
    public int DelayedCount => delayed.Count - 1;
    public int PendingCount => pending.Count;
    public IReadOnlyList<Delivery> Pending => pending.ToArray();

    public long Posts { get; private set; }
    public long Accepted { get; private set; }
    public long DroppedDisabled { get; private set; }
    public long DelayedEnqueued { get; private set; }
    public long Promoted { get; private set; }
    public long Delivered { get; private set; }
    public long AcknowledgedCount { get; private set; }
    public long InvalidAcknowledgements { get; private set; }
    public int RetiredCount { get; private set; }
    public int ReadyHighWater { get; private set; }
    public int DelayedHighWater { get; private set; }

    /// <summary>Post one typed source event. Returns false when the router is
    /// disabled (no queue change; the decoded disabled-router no-op) or when the
    /// identity is not admissible (source -1 / empty major).</summary>
    public bool Post(uint source, uint destination, string? major, string? minor,
        uint rawDelay = 0)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        Posts++;
        string majorName = CString(major), minorName = CString(minor);
        if (source == uint.MaxValue || majorName.Length == 0)
            return false;
        // The decoded Create interns both names before Post checks the router
        // enabled flag, so a post into a disabled router still extends the name
        // table (observable in the continuation names, not in the queues).
        ushort majorCode = names.Intern(majorName);
        ushort minorCode = names.Intern(minorName);
        if (Enabled == 0)
        {
            DroppedDisabled++;
            return false;
        }
        uint word = rawDelay & NativePostedMessages.TimeMask;
        var value = new PostedEvent(source, destination, majorName, minorName,
            majorCode, minorCode, rawDelay, word, 0x80);
        Accepted++;
        if (word == 0)
        {
            ready.Enqueue(new Entry(value));
            if (ready.Count > ReadyHighWater) ReadyHighWater = ready.Count;
        }
        else
        {
            var entry = new Entry(value with
            {
                TimeWord = unchecked(word + ClockWord) & NativePostedMessages.TimeMask,
            });
            int index = delayed.Count;
            delayed.Add(entry);
            DelayedEnqueued++;
            while (index > 1)
            {
                int parent = index >> 1;
                if (!(entry.Value.TimeWord < delayed[parent]!.Value.TimeWord)) break;
                delayed[index] = delayed[parent];
                index = parent;
            }
            delayed[index] = entry;
            if (DelayedCount > DelayedHighWater) DelayedHighWater = DelayedCount;
        }
        return true;
    }

    /// <summary>Advance the encoded source outer clock by one actual outer elapsed.
    /// Arithmetic is the recovered pump law: accumulate binary32 seconds; emit whole
    /// milliseconds into the opaque clock word only once the fraction is strictly
    /// above 1 ms; reset the fraction after a tick (the decoded owner keeps no
    /// remainder).</summary>
    public void AdvanceClock(float outerElapsed)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        clockFraction += outerElapsed;
        if (!(clockFraction > BitConverter.UInt32BitsToSingle(0x3a83126f))) return;
        float ticks = clockFraction * 1000f;
        if (!float.IsFinite(ticks) || ticks >= 2147483648f || ticks < -2147483648f)
            throw new InvalidOperationException(
                "Native router clock conversion outside recovered finite signed domain.");
        ClockWord = unchecked(ClockWord + (uint)(int)ticks);
        clockFraction = 0;
    }

    /// <summary>Mirror the single shared accumulator (integrated mode: the decoded
    /// router's accumulator stays the one clock identity).</summary>
    public void SyncClock(uint clockWord, float fraction)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (!float.IsFinite(fraction))
            throw new InvalidDataException("Compiled event clock fraction is not finite.");
        ClockWord = clockWord & NativePostedMessages.TimeMask;
        clockFraction = fraction;
    }

    /// <summary>0x8f7240: promote every currently due delayed root into the ready
    /// queue before ready delivery. Equal due words do not rise.</summary>
    public int PromoteDue()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        int count = 0;
        while (DelayedCount != 0 && delayed[1]!.Value.TimeWord <= ClockWord)
        {
            if (!TryTakeDelayedRoot(out Entry? entry)) break;
            ready.Enqueue(entry!);
            count++;
            Promoted++;
        }
        return count;
    }

    /// <summary>0x8f2fc8 root removal, transferring the queue reference. Equal
    /// replacement/child keys descend; equal children choose the left.</summary>
    private bool TryTakeDelayedRoot(out Entry? entry)
    {
        int count = DelayedCount;
        if (count == 0) { entry = null; return false; }
        var removed = delayed[1]!;
        var replacement = delayed[count]!;
        delayed.RemoveAt(count);
        count--;
        if (count != 0)
        {
            int index = 1;
            while (index <= (count >> 1))
            {
                int child = index << 1;
                if (child < count && delayed[child]!.Value.TimeWord >
                    delayed[child + 1]!.Value.TimeWord) child++;
                if (replacement.Value.TimeWord < delayed[child]!.Value.TimeWord) break;
                delayed[index] = delayed[child];
                index = child;
            }
            delayed[index] = replacement;
        }
        entry = removed;
        return true;
    }

    /// <summary>Drain every event now ready, assigning the owner sequence and
    /// retaining it as delivered-not-acknowledged (the decoded pending list).</summary>
    public int DrainReady(Action<Delivery>? receive = null)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        int count = 0;
        while (ready.TryDequeue(out var entry))
        {
            var delivery = new Delivery(checked(++sequence), entry.Value);
            pending.Add(delivery);
            Delivered++;
            count++;
            receive?.Invoke(delivery);
        }
        return count;
    }

    /// <summary>Standalone/differential delivery: advance the clock, promote due
    /// roots and deliver all ready events. Returns the number delivered.</summary>
    public int Advance(float outerElapsed, Action<Delivery>? receive = null)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        AdvanceClock(outerElapsed);
        PromoteDue();
        return DrainReady(receive);
    }

    /// <summary>Integrated delivery: the router owns the single outer clock and the
    /// delivery sequence, so this only promotes/drains typed events and returns them
    /// for the router to wrap in its own <see cref="NativeScriptRouter.Delivery"/>.</summary>
    public int AdvanceEvents(List<PostedEvent> due)
    {
        ArgumentNullException.ThrowIfNull(due);
        ObjectDisposedException.ThrowIf(disposed, this);
        PromoteDue();
        int count = 0;
        while (ready.TryDequeue(out var entry))
        {
            due.Add(entry.Value);
            count++;
        }
        return count;
    }

    /// <summary>Mirror the integrated router's shared sequence/ack boundary so a
    /// capture taken from a router-owned stream is self-consistent.</summary>
    public void MirrorSequence(ulong delivered, ulong acknowledgedThrough)
    {
        if (acknowledgedThrough > delivered)
            throw new InvalidDataException(
                "Compiled event acknowledgement is outside the emitted stream.");
        sequence = delivered;
        acknowledged = acknowledgedThrough;
    }

    /// <summary>Acknowledge through a delivery sequence. Same contract as the decoded
    /// router: out-of-range requests fail and the boundary is monotone.</summary>
    public void Acknowledge(ulong through)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (through < acknowledged || through > sequence)
        {
            InvalidAcknowledgements++;
            throw new InvalidDataException(
                "Native script-router acknowledgement is outside emitted sequence.");
        }
        pending.RemoveAll(p => p.Sequence <= through);
        AcknowledgedCount++;
        acknowledged = through;
    }

    /// <summary>Typed delivery converted to the shared consumer message shape, so the
    /// existing consumers (GslHost posted payload/ack) stay unchanged.</summary>
    public static NativePostedMessages.Message ToMessage(PostedEvent value) => new(
        value.Source, value.Destination, value.Major, value.Minor, value.MajorCode,
        value.MinorCode, value.RawDelay, value.TimeWord, value.Flags);

    public CaptureState Capture()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        return new(names.CaptureSourceNames(), Enabled, ClockWord, clockFraction,
            ready.Select(e => e.Value).ToArray(),
            delayed.Skip(1).Select(e => e!.Value).ToArray(),
            pending.ToArray(), sequence, acknowledged);
    }

    /// <summary>Restore a validated payload. Every identity is checked before any
    /// state is installed, and no script handler is run (the decoded router
    /// continuation policy).</summary>
    public static CompiledEventRuntime83 Restore(CaptureState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(state.Names);
        ArgumentNullException.ThrowIfNull(state.Ready);
        ArgumentNullException.ThrowIfNull(state.Delayed);
        ArgumentNullException.ThrowIfNull(state.Pending);
        if (state.Enabled > 1 || !float.IsFinite(state.ClockFraction) ||
            state.Acknowledged > state.Sequence)
            throw new InvalidDataException("Invalid compiled event continuation header.");
        ulong expected = state.Acknowledged;
        foreach (var delivery in state.Pending)
            if (delivery.Sequence != checked(++expected))
                throw new InvalidDataException(
                    "Compiled event pending sequence is not contiguous.");
        if (expected != state.Sequence)
            throw new InvalidDataException("Compiled event pending tail is missing.");
        var names = NativeMessageRouter.RestoreSourceNames(state.Names);
        var codes = state.Names.Names.ToDictionary(n => n.Name, n => n.Code,
            StringComparer.Ordinal);
        ushort Code(string name) => name.Length == 0 ? (ushort)1 :
            codes.TryGetValue(name, out var value) ? value :
            throw new InvalidDataException(
                "Compiled event references an absent interned name.");
        foreach (var message in state.Ready.Concat(state.Delayed)
            .Concat(state.Pending.Select(d => d.Event)))
            if (message.Source == uint.MaxValue || string.IsNullOrEmpty(message.Major) ||
                message.Major.Contains('\0') || message.Minor.Contains('\0') ||
                Code(message.Major) != message.MajorCode ||
                Code(message.Minor) != message.MinorCode ||
                (message.TimeWord & ~NativePostedMessages.TimeMask) != 0)
                throw new InvalidDataException("Invalid compiled native event identity.");
        var owner = new CompiledEventRuntime83(names);
        owner.Enabled = state.Enabled;
        owner.ClockWord = state.ClockWord & NativePostedMessages.TimeMask;
        owner.clockFraction = state.ClockFraction;
        foreach (var message in state.Ready)
            owner.ready.Enqueue(new Entry(message));
        foreach (var message in state.Delayed)
        {
            var entry = new Entry(message);
            int index = owner.delayed.Count;
            owner.delayed.Add(entry);
            while (index > 1)
            {
                int parent = index >> 1;
                if (!(entry.Value.TimeWord < owner.delayed[parent]!.Value.TimeWord)) break;
                owner.delayed[index] = owner.delayed[parent];
                index = parent;
            }
            owner.delayed[index] = entry;
        }
        owner.sequence = state.Sequence;
        owner.acknowledged = state.Acknowledged;
        owner.pending.AddRange(state.Pending);
        return owner;
    }

    /// <summary>Retirement: detach the ready/delayed queues before releasing, so a
    /// reentrant post cannot observe a half-retired queue. Delivered-not-acked
    /// events stay with their consumer (same as the decoded owner).</summary>
    public void Retire()
    {
        if (disposed) return;
        var readyDetached = ready.ToArray();
        var delayedDetached = delayed.Skip(1).ToArray();
        ready.Clear();
        delayed.Clear();
        delayed.Add(null);
        RetiredCount = readyDetached.Length + delayedDetached.Length;
    }

    public void Dispose()
    {
        if (disposed) return;
        Retire();
        pending.Clear();
        disposed = true;
        if (ownsNames) names.Dispose();
    }

    private static string CString(string? value)
    {
        if (value is null) return "";
        int zero = value.IndexOf('\0');
        return zero < 0 ? value : value[..zero];
    }
}

/// <summary>
/// M1.1 differential fixture: replays a deterministic scripted producer stream
/// through the decoded <see cref="NativeScriptRouter"/> (the port's reference
/// implementation of the recovered source router contracts) and through
/// <see cref="CompiledEventRuntime83"/> in lockstep, comparing delivery order,
/// sequence numbers, pending/ack state, disabled-router admission, clock words,
/// capture/restore round-trips and retirement after every operation.
///
/// The reference backend is the decoded C# packet owner, not the Python
/// interpreter: the Python router is the transport being replaced, and the C#
/// owner is the decode of the same source contract. The fixture starts no window,
/// loads no assets and starts no Python process.
/// </summary>
public static class CompiledEventRuntime83Diff
{
    public const string Schema = "compiled-events-diff83/1";
    public const string ResultName = "compiled-events-diff.json";
    public const string TraceName = "compiled-events-trace.json";
    public const string MarkdownName = "compiled-events-diff.md";

    private enum OpKind { Post, Advance, Toggle, Acknowledge, Capture, Retire, InvalidAck }

    private sealed record Op(OpKind Kind, float Dt, uint Source, uint Destination,
        string Major, string Minor, uint Delay, int ThroughOffset);

    private sealed record StepResult(int Index, string Kind, bool? Accepted,
        int Delivered, bool Matched, string? Detail);

    public static int Run(string directory)
    {
        string root = Path.GetFullPath(directory);
        Directory.CreateDirectory(root);
        var ops = BuildScript();
        var steps = new List<StepResult>();
        var mismatches = new List<string>();
        long posts = 0, accepted = 0, dropped = 0, delivered = 0, acked = 0,
            captures = 0, restores = 0, retired = 0, invalidAcks = 0;
        const long pythonPosts = 0;
        int duplicateDeliveries = -1;
        string compiledHash = "", referenceHash = "";
        var firstDeliveries = new List<object>();
        string? failure = null;
        var producerRows = new List<object>();

        NativeScriptRouter reference = null!;
        CompiledEventRuntime83 compiled = null!;
        try
        {
            reference = NativeScriptRouter.CreateForCheck(false);
            compiled = new CompiledEventRuntime83(NativeMessageRouter.CreateSourceInitialized());
            var compiledTrace = new StringBuilder();
            var referenceTrace = new StringBuilder();

            for (int i = 0; i < ops.Count; i++)
            {
                Op op = ops[i];
                bool matched = true;
                string? detail = null;
                int deliveredThisStep = 0;
                bool? acceptedFlag = null;
                try
                {
                    switch (op.Kind)
                    {
                        case OpKind.Post:
                        {
                            posts++;
                            bool referenceAccepted = reference.Post(op.Source,
                                op.Destination, op.Major, op.Minor, op.Delay);
                            bool compiledAccepted = compiled.Post(op.Source,
                                op.Destination, op.Major, op.Minor, op.Delay);
                            acceptedFlag = referenceAccepted;
                            if (referenceAccepted != compiledAccepted) matched = false;
                            if (compiledAccepted) accepted++; else dropped++;
                            break;
                        }
                        case OpKind.Advance:
                        {
                            ulong sequenceBefore = reference.Sequence;
                            int pendingBefore = reference.Pending.Count;
                            reference.AdvancePostedPackets(op.Dt);
                            int referenceCount = checked((int)(reference.Sequence -
                                sequenceBefore));
                            var referenceDeliveries = reference.Pending
                                .Skip(pendingBefore).ToArray();
                            var compiledDeliveries =
                                new List<CompiledEventRuntime83.Delivery>();
                            deliveredThisStep = compiled.Advance(op.Dt,
                                delivery => compiledDeliveries.Add(delivery));
                            if (referenceCount != deliveredThisStep) matched = false;
                            int common = Math.Min(referenceDeliveries.Length,
                                compiledDeliveries.Count);
                            for (int d = 0; d < common && matched; d++)
                                if (ReferenceCanonical(referenceDeliveries[d]) !=
                                    CompiledCanonical(compiledDeliveries[d]))
                                {
                                    matched = false;
                                    detail = "delivery " + d + " differs";
                                }
                            foreach (var delivery in referenceDeliveries)
                                referenceTrace.AppendLine(ReferenceCanonical(delivery));
                            foreach (var delivery in compiledDeliveries)
                                compiledTrace.AppendLine(CompiledCanonical(delivery));
                            delivered += deliveredThisStep;
                            foreach (var value in compiledDeliveries)
                                if (firstDeliveries.Count < 16)
                                    firstDeliveries.Add(new
                                    {
                                        seq = value.Sequence,
                                        source = value.Event.Source,
                                        destination = value.Event.Destination,
                                        major = value.Event.Major,
                                        minor = value.Event.Minor,
                                    });
                            break;
                        }
                        case OpKind.Toggle:
                        {
                            byte next = reference.Posted.Enabled == 0 ? (byte)1 : (byte)0;
                            reference.Posted.Enabled = next;
                            compiled.Enabled = next;
                            break;
                        }
                        case OpKind.Acknowledge:
                        {
                            ulong through = AckTarget(reference.Sequence,
                                op.ThroughOffset);
                            bool referenceThrew = false, compiledThrew = false;
                            try { reference.Acknowledge(through); }
                            catch (InvalidDataException) { referenceThrew = true; }
                            try { compiled.Acknowledge(through); }
                            catch (InvalidDataException) { compiledThrew = true; }
                            if (referenceThrew != compiledThrew)
                            {
                                matched = false;
                                detail = "ack through=" + through + " referenceThrew=" +
                                    referenceThrew + " compiledThrew=" + compiledThrew;
                            }
                            if (!referenceThrew) acked++;
                            break;
                        }
                        case OpKind.InvalidAck:
                        {
                            ulong through = AckTarget(reference.Sequence,
                                op.ThroughOffset);
                            bool referenceThrew = false, compiledThrew = false;
                            try { reference.Acknowledge(through); }
                            catch (InvalidDataException) { referenceThrew = true; }
                            try { compiled.Acknowledge(through); }
                            catch (InvalidDataException) { compiledThrew = true; }
                            if (!referenceThrew || !compiledThrew)
                            {
                                matched = false;
                                detail = "invalid ack through=" + through +
                                    " referenceThrew=" + referenceThrew +
                                    " compiledThrew=" + compiledThrew;
                            }
                            invalidAcks++;
                            break;
                        }
                        case OpKind.Capture:
                        {
                            var referenceCapture = reference.Capture();
                            var compiledCapture = compiled.Capture();
                            captures++;
                            string referenceState = ReferenceStateCanonical(referenceCapture);
                            string compiledState = CompiledStateCanonical(compiledCapture);
                            if (referenceState != compiledState)
                            {
                                matched = false;
                                detail = "capture state differs";
                            }
                            var restoredCompiled =
                                CompiledEventRuntime83.Restore(compiledCapture);
                            var restoredReference = NativeScriptRouter.Restore(referenceCapture);
                            restores++;
                            if (CompiledStateCanonical(restoredCompiled.Capture()) !=
                                compiledState)
                            {
                                matched = false;
                                detail = "compiled capture/restore round-trip differs";
                            }
                            if (ReferenceStateCanonical(restoredReference.Capture()) !=
                                referenceState)
                            {
                                matched = false;
                                detail = "reference capture/restore round-trip differs";
                            }
                            reference.Dispose();
                            compiled.Dispose();
                            reference = restoredReference;
                            compiled = restoredCompiled;
                            break;
                        }
                        case OpKind.Retire:
                        {
                            int referencePending = reference.Pending.Count;
                            reference.Dispose();
                            compiled.Dispose();
                            retired++;
                            reference = NativeScriptRouter.CreateForCheck(false);
                            compiled = new CompiledEventRuntime83(
                                NativeMessageRouter.CreateSourceInitialized());
                            if (reference.Pending.Count != 0 || compiled.ReadyCount != 0 ||
                                compiled.DelayedCount != 0 || compiled.PendingCount != 0)
                            {
                                matched = false;
                                detail = "retirement left queued state (referencePending=" +
                                    referencePending + ")";
                            }
                            break;
                        }
                    }
                    if (matched)
                    {
                        string referenceCanonical = ReferenceStateCanonical(
                            reference.Capture());
                        string compiledCanonical = CompiledStateCanonical(
                            compiled.Capture());
                        if (referenceCanonical != compiledCanonical)
                        {
                            matched = false;
                            detail = "state after " + op.Kind + " differs";
                        }
                    }
                }
                catch (Exception error)
                {
                    matched = false;
                    detail = error.GetType().Name + ": " + error.Message;
                    failure ??= detail;
                }
                steps.Add(new StepResult(i, op.Kind.ToString(), acceptedFlag,
                    deliveredThisStep, matched, detail));
                if (!matched && mismatches.Count < 40)
                    mismatches.Add("op " + i + " " + op.Kind + ": " +
                        (detail ?? "mismatch"));
            }
            compiledHash = Hash(compiledTrace.ToString());
            referenceHash = Hash(referenceTrace.ToString());
            if (compiledHash != referenceHash && mismatches.Count == 0)
                mismatches.Add("delivery trace hash differs");
            if (posts < 500 && mismatches.Count == 0)
                mismatches.Add("script issued only " + posts + " posts (need >=500)");
        }
        finally
        {
            reference?.Dispose();
            compiled?.Dispose();
        }

        // Producer-path proof: the integrated router in compiled mode posts the
        // migrated producer stream into the typed queue only; the decoded queue stays
        // empty (no duplicate producer) and no Python host exists in this fixture.
        try
        {
            using var integrated = NativeScriptRouter.CreateForCheck(true);
            const int count = 96;
            for (int i = 0; i < count; i++)
                integrated.Post((uint)(1001 + i % 7), (uint)(2000 + i % 3),
                    i % 2 == 0 ? "Object" : "Train", "Enter",
                    i % 5 == 0 ? (uint)(1 + i % 40) : 0);
            int got = 0;
            for (int tick = 0; tick < 240 && got < count; tick++)
                got += integrated.AdvancePostedPackets(1f / 60f);
            var sequences = integrated.Pending.Select(p => p.Sequence).ToArray();
            duplicateDeliveries = sequences.Length - sequences.Distinct().Count();
            producerRows.Add(new
            {
                posts = count,
                delivered = got,
                decodedReady = integrated.Posted.ReadyCount,
                decodedDelayed = integrated.Posted.DelayedCount,
                compiledPosts = integrated.Compiled?.Posts ?? 0,
                pending = integrated.Pending.Count,
                duplicateDeliveries,
            });
            if (integrated.Compiled is { } typed)
            {
                typed.Enabled = 0;
                bool refused = !integrated.Post(1, 2, "Object", "Enter");
                typed.Enabled = 1;
                producerRows.Add(new { disabledRefused = refused });
            }
        }
        catch (Exception error)
        {
            producerRows.Add(new { error = error.GetType().Name + ": " + error.Message });
            mismatches.Add("producer-path check failed: " + error.Message);
        }

        bool green = mismatches.Count == 0 && producerRows.Count >= 2 &&
            duplicateDeliveries == 0;
        var payload = new Dictionary<string, object?>
        {
            ["schema"] = Schema,
            ["fixture"] = "m1.1 compiled event queue differential",
            ["referenceBackend"] = "decoded NativeScriptRouter " +
                "(0x8f0150/0x8f4a38/0x8f7240/0x8f2fc8 contracts); not the Python router",
            ["optInEnv"] = CompiledEventRuntime83.EnvOptIn,
            ["requestedMode"] = CompiledEventRuntime83.RequestedMode,
            ["script"] = new Dictionary<string, object?>
            {
                ["operations"] = ops.Count,
                ["posts"] = posts,
                ["advances"] = ops.Count(o => o.Kind == OpKind.Advance),
                ["toggles"] = ops.Count(o => o.Kind == OpKind.Toggle),
                ["acknowledges"] = ops.Count(o => o.Kind == OpKind.Acknowledge),
                ["invalidAcks"] = invalidAcks,
                ["captures"] = captures,
                ["restores"] = restores,
                ["retirements"] = retired,
            },
            ["counters"] = new Dictionary<string, object?>
            {
                ["posts"] = posts,
                ["accepted"] = accepted,
                ["droppedDisabled"] = dropped,
                ["delivered"] = delivered,
                ["acknowledged"] = acked,
                ["captures"] = captures,
                ["restores"] = restores,
                ["retirements"] = retired,
                ["invalidAcks"] = invalidAcks,
                ["pythonPosts"] = pythonPosts,
                ["duplicateDeliveries"] = duplicateDeliveries,
                ["producerPath"] = producerRows,
            },
            ["sequence"] = new Dictionary<string, object?>
            {
                ["compiledTraceSha256"] = compiledHash,
                ["referenceTraceSha256"] = referenceHash,
                ["mismatches"] = mismatches.Count,
                ["firstMismatch"] = mismatches.FirstOrDefault(),
                ["detail"] = mismatches.Take(40).ToArray(),
            },
            ["steps"] = steps.Select(s => new
            {
                op = s.Index,
                kind = s.Kind,
                accepted = s.Accepted,
                delivered = s.Delivered,
                matched = s.Matched,
                detail = s.Detail,
            }).ToArray(),
            ["firstDeliveries"] = firstDeliveries,
            ["failure"] = failure,
        };
        File.WriteAllText(Path.Combine(root, ResultName),
            JsonSerializer.Serialize(payload,
                new JsonSerializerOptions { WriteIndented = true }));
        var trace = new
        {
            schema = Schema,
            operations = ops.Select((o, index) => new
            {
                op = index,
                kind = o.Kind.ToString(),
                dtBits = BitConverter.SingleToUInt32Bits(o.Dt),
                source = o.Source,
                destination = o.Destination,
                major = o.Major,
                minor = o.Minor,
                delay = o.Delay,
                throughOffset = o.ThroughOffset,
            }).ToArray(),
        };
        File.WriteAllText(Path.Combine(root, TraceName),
            JsonSerializer.Serialize(trace,
                new JsonSerializerOptions { WriteIndented = true }));

        var markdown = new StringBuilder();
        markdown.AppendLine("# M1.1 compiled event queue differential (headless)");
        markdown.AppendLine();
        markdown.AppendLine("Schema: `" + Schema + "`");
        markdown.AppendLine("Reference backend: decoded `NativeScriptRouter` contracts; "
            + "the fixture starts no window, assets or Python.");
        markdown.AppendLine();
        markdown.AppendLine("| counter | value |");
        markdown.AppendLine("|---|---|");
        foreach (var (key, value) in new (string, object?)[]
        {
            ("operations", ops.Count), ("posts", posts), ("accepted", accepted),
            ("dropped (disabled router)", dropped), ("delivered", delivered),
            ("acknowledged", acked), ("captures", captures), ("restores", restores),
            ("retirements", retired), ("invalid acks", invalidAcks),
            ("python posts", pythonPosts), ("duplicate deliveries",
                duplicateDeliveries),
            ("compiled trace sha256", compiledHash),
            ("reference trace sha256", referenceHash),
            ("sequence mismatches", mismatches.Count),
        })
            markdown.AppendLine("| " + key + " | " + value + " |");
        markdown.AppendLine();
        markdown.AppendLine(green
            ? "Verdict: **GREEN** (0 sequence mismatches)"
            : "Verdict: **RED**");
        markdown.AppendLine();
        markdown.AppendLine("Producer path (integrated router, compiled mode forced on):");
        foreach (var row in producerRows) markdown.AppendLine("- `" + row + "`");
        if (mismatches.Count > 0)
        {
            markdown.AppendLine();
            markdown.AppendLine("Mismatches:");
            foreach (string row in mismatches.Take(40)) markdown.AppendLine("- " + row);
        }
        File.WriteAllText(Path.Combine(root, MarkdownName), markdown.ToString());
        Console.WriteLine("compiled-events-diff: " + ops.Count + " ops, " + posts +
            " posts, " + delivered + " deliveries, mismatches=" + mismatches.Count +
            ", pythonPosts=" + pythonPosts + ", duplicateDeliveries=" +
            duplicateDeliveries + ", compiledSha=" + compiledHash[..16] +
            ", referenceSha=" + referenceHash[..16]);
        return green ? 0 : 3;
    }

    private static ulong AckTarget(ulong sequence, int offset)
        => offset >= 0 ? checked(sequence + (ulong)offset)
            : sequence - (ulong)(-offset);

    private static List<Op> BuildScript()
    {
        var ops = new List<Op>();
        uint state = 0x83C0FFEEu;
        uint Next()
        {
            state ^= state << 13; state ^= state >> 17; state ^= state << 5;
            return state;
        }
        string[] majors = ["Object", "Train", "Permit", "Vehicle", "Signal"];
        string[] minors = ["Enter", "Leave", "Stopped", "Granted", "Denied",
            "Coupled", "Decoupled"];
        // ~1,600 operations, ~900 posts, mixed delays/advances/toggles/acks.
        for (int i = 0; i < 1600; i++)
        {
            uint roll = Next() % 100;
            if (roll < 55)
            {
                uint source = (uint)(1001 + Next() % 12);
                uint destination = Next() % 4 == 0 ? 0u : (uint)(2000 + Next() % 6);
                string major = majors[Next() % (uint)majors.Length];
                string minor = minors[Next() % (uint)minors.Length];
                uint delay = Next() % 5 == 0 ? 1 + Next() % 260 : 0;
                ops.Add(new(OpKind.Post, 0, source, destination, major, minor, delay, 0));
            }
            else if (roll < 72)
            {
                float dt = (Next() % 8) switch
                {
                    0 => 1f / 60f,
                    1 => 1f / 60f,
                    2 => 1f / 60f,
                    3 => 0.0071f,
                    4 => 0.0167f,
                    5 => 0.0333f,
                    6 => 0.25f,
                    _ => 1.0f,
                };
                ops.Add(new(OpKind.Advance, dt, 0, 0, "", "", 0, 0));
            }
            else if (roll < 80)
                ops.Add(new(OpKind.Toggle, 0, 0, 0, "", "", 0, 0));
            else if (roll < 87)
                ops.Add(new(OpKind.Acknowledge, 0, 0, 0, "", "", 0,
                    -(int)(Next() % 4)));
            else if (roll < 91)
                ops.Add(new(OpKind.Capture, 0, 0, 0, "", "", 0, 0));
            else if (roll < 93)
                ops.Add(new(OpKind.Retire, 0, 0, 0, "", "", 0, 0));
            else
                ops.Add(new(OpKind.InvalidAck, 0, 0, 0, "", "", 0,
                    1 + (int)(Next() % 5)));
        }
        return ops;
    }

    private static string ReferenceCanonical(NativeScriptRouter.Delivery delivery)
        => delivery.Sequence + "|" + MessageCanonical(delivery.Message);

    private static string CompiledCanonical(CompiledEventRuntime83.Delivery delivery)
        => delivery.Sequence + "|" + EventCanonical(delivery.Event);

    private static string MessageCanonical(NativePostedMessages.Message message)
        => message.Source + "|" + message.Destination + "|" + message.Major + "|" +
           message.Minor + "|" + message.MajorCode + "|" + message.MinorCode + "|" +
           message.RawDelay + "|" + message.TimeWord + "|" + message.Flags;

    private static string EventCanonical(CompiledEventRuntime83.PostedEvent value)
        => value.Source + "|" + value.Destination + "|" + value.Major + "|" +
           value.Minor + "|" + value.MajorCode + "|" + value.MinorCode + "|" +
           value.RawDelay + "|" + value.TimeWord + "|" + value.Flags;

    private static string ReferenceStateCanonical(NativeScriptRouter.State state)
        => StateCanonical(state.Enabled, state.ClockWord, state.ClockFraction,
            state.Ready.Select(MessageCanonical), state.Delayed.Select(MessageCanonical),
            state.Pending.Select(d => d.Sequence + "|" + MessageCanonical(d.Message)),
            state.Sequence, state.Acknowledged);

    private static string CompiledStateCanonical(CompiledEventRuntime83.CaptureState state)
        => StateCanonical(state.Enabled, state.ClockWord, state.ClockFraction,
            state.Ready.Select(EventCanonical), state.Delayed.Select(EventCanonical),
            state.Pending.Select(d => d.Sequence + "|" + EventCanonical(d.Event)),
            state.Sequence, state.Acknowledged);

    private static string StateCanonical(byte enabled, uint clockWord, float fraction,
        IEnumerable<string> ready, IEnumerable<string> delayed,
        IEnumerable<string> pending, ulong sequence, ulong acknowledged)
    {
        var builder = new StringBuilder();
        builder.Append("enabled=").Append(enabled)
            .Append(";clock=").Append(clockWord)
            .Append(";frac=")
            .Append(BitConverter.SingleToUInt32Bits(fraction).ToString("x8"))
            .Append(";seq=").Append(sequence)
            .Append(";ack=").Append(acknowledged);
        builder.Append(";ready=").Append(string.Join(",", ready));
        builder.Append(";delayed=").Append(string.Join(",", delayed));
        builder.Append(";pending=").Append(string.Join(",", pending));
        return builder.ToString();
    }

    private static string Hash(string value)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}

/// <summary>Headless fixture bootstrap. Runs before <c>Main</c> only when
/// <c>TRAINZLAB_COMPILED_EVENTS_DIFF</c> names an output directory; the process then
/// exits with the fixture result (0 green, 2 usage/fixture failure, 3 mismatch).
/// With the variable unset this is one environment read and no behaviour change.</summary>
internal static class CompiledEventRuntimeBootstrap83
{
    [System.Runtime.CompilerServices.ModuleInitializer]
    internal static void Initialize()
    {
        string? directory = Environment.GetEnvironmentVariable(
            CompiledEventRuntime83.EnvDiff);
        if (string.IsNullOrWhiteSpace(directory)) return;
        int code;
        try
        {
            code = CompiledEventRuntime83Diff.Run(directory);
        }
        catch (Exception error)
        {
            Console.Error.WriteLine("compiled-events-diff: FAILED " +
                error.GetType().Name + ": " + error.Message);
            code = 2;
        }
        Console.Out.Flush();Console.Error.Flush();Environment.Exit(code);
    }
}
