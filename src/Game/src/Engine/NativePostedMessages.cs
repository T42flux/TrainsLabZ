namespace TrainzLab.Engine;

/// <summary>Recovered 0x8f0150 creation and 0x8efeb0/0x8f4a38 Post ownership.
/// Time is an opaque native word. This owner neither advances the router clock
/// nor runs a VM handler; the actual world pump and Send remain separate owners.
/// Single simulation-thread use, including nested owning-service callbacks.</summary>
public sealed partial class NativePostedMessages
{
    public const uint TimeMask = 0x3fffffff;
    public enum AllocationKind { Creation, Clone }
    public sealed class Services
    {
        // A nonnull lease owns an actual allocation, released at final reference.
        public required Func<AllocationKind, IDisposable?> Allocate { get; init; }
        public required Func<string, ushort> Intern { get; init; }
    }
    public sealed class Sender
    {
        public uint Identity { get; set; }
        public NativePostedMessages? Router { get; set; }
    }
    public sealed record Message(uint Source, uint Destination, string Major,
        string Minor, ushort MajorCode, ushort MinorCode, uint RawDelay,
        uint TimeWord, byte Flags);

    internal sealed class Storage(Message message, IDisposable allocation)
    {
        public Message Message = message;
        public readonly IDisposable Allocation = allocation;
        public int References = 1;
        public void Retain() { checked { References++; } }
        public void Release()
        {
            if (References <= 0) throw new InvalidOperationException("Released message storage.");
            if (--References == 0) Allocation.Dispose();
        }
    }
    /// <summary>A single owned reference, distinct from a queued clone.
    /// Disposing a creation token never releases its queued copy.</summary>
    public sealed class Token : IDisposable
    {
        private Storage? storage;
        internal Token(Storage storage) => this.storage = storage;
        internal Storage Transfer()
        {
            var value=Require();storage=null;return value;
        }
        public Message Value => Require().Message;
        public bool IsReleased => storage is null;
        public int ReferenceCount => Require().References;
        private Storage Require() => storage ?? throw new ObjectDisposedException(nameof(Token));
        public void Dispose()
        {
            var previous = storage; storage = null;
            previous?.Release();
        }
    }

    private readonly Services services;
    private readonly Queue<Storage> ready = new();
    // One-based native heap, with a null sentinel at zero. Equal keys do not rise.
    private readonly List<Storage?> delayed = [null];
    public byte Enabled { get; set; }
    public uint ClockWord { get; set; }
    public int ReadyCount => ready.Count;
    public int DelayedCount => delayed.Count - 1;
    public NativePostedMessages(Services services) => this.services = services;
    public IReadOnlyList<Message> ReadyMessages => ready.Select(s => s.Message).ToArray();
    public IReadOnlyList<Message> DelayedHeap => delayed.Skip(1).Select(s => s!.Message).ToArray();

    public static Token? Create(Sender sender, string? major, string? minor,
        uint destination, uint rawDelay)
    {
        // Native major admission uses a C string; empty minor is permitted.
        string majorName = CString(major), minorName = CString(minor);
        if (sender.Identity == uint.MaxValue || sender.Router is not { } router || majorName.Length == 0)
            return null;
        var allocation = router.services.Allocate(AllocationKind.Creation);
        if (allocation is null) return null;
        try
        {
            ushort majorCode = sender.Router!.services.Intern(majorName);
            ushort minorCode = sender.Router!.services.Intern(minorName);
            var value = new Message(sender.Identity, destination, majorName, minorName,
                majorCode, minorCode, rawDelay, rawDelay & TimeMask, 0x80);
            return new Token(new Storage(value, allocation));
        }
        catch { allocation.Dispose(); throw; }
    }

    /// <summary>Wrapper admission reads the sender's current router. Posting a
    /// valid message to a disabled router is a no-op, with no clone allocation.</summary>
    public static bool Post(Sender sender, Token? token)
    {
        if (sender.Router is not { } router || token is null) return false;
        return router.Post(token);
    }
    public bool Post(Token token)
    {
        if (Enabled == 0) return false;
        Message original = token.Value;
        // Original clone operator-new has no null-result path; do not convert
        // failed clone allocation into a successful/no-op Post.
        var allocation = services.Allocate(AllocationKind.Clone)
            ?? throw new OutOfMemoryException("Native posted-message clone allocation failed.");
        var clone = new Storage(original with { }, allocation);
        try
        {
            uint delay = original.TimeWord & TimeMask;
            if (delay == 0)
            {
                clone.Retain(); ready.Enqueue(clone);
            }
            else
            {
                clone.Message = original with { TimeWord = unchecked(delay + ClockWord) & TimeMask };
                int index = delayed.Count;
                delayed.Add(clone); clone.Retain();
                while (index > 1)
                {
                    int parent = index >> 1;
                    if (!(clone.Message.TimeWord < delayed[parent]!.Message.TimeWord)) break;
                    delayed[index] = delayed[parent]; index = parent;
                }
                delayed[index] = clone;
            }
        }
        finally { clone.Release(); }
        return true;
    }

    /// <summary>Explicit queue-reference transfer for a caller-owned pump.
    /// No due-time policy or script execution is implied.</summary>
    public bool TryTakeReady(out Token? token)
    {
        if (!ready.TryDequeue(out var storage)) { token = null; return false; }
        token = new Token(storage); return true;
    }
    public bool ConsumeReady(Action<Message> receiver)
    {
        if (!TryTakeReady(out var token)) return false;
        using (token) receiver(token!.Value);
        return true;
    }

    /// <summary>0x8f7240 promotes all currently due roots before ready delivery.
    /// Transfer the same clone storage; do not clone or rebase its due word.</summary>
    public int PromoteDue()
    {
        int count=0;
        while(DelayedCount!=0&&delayed[1]!.Message.TimeWord<=ClockWord)
        {
            TryTakeDelayedRoot(out var token);
            using(token)
            {
                var storage=token!.Transfer();
                try{ready.Enqueue(storage);}
                catch{storage.Release();throw;}
            }
            count++;
        }
        return count;
    }

    /// <summary>0x8f2fc8 root removal, transferring the queue reference. The
    /// caller must decide admission; this API performs no clock comparison.
    /// Equal replacement/child keys descend; equal children choose the left.</summary>
    public bool TryTakeDelayedRoot(out Token? token)
    {
        int count = DelayedCount;
        if (count == 0) { token = null; return false; }
        var removed = delayed[1]!; var replacement = delayed[count]!;
        delayed.RemoveAt(count); count--;
        if (count != 0)
        {
            int index = 1;
            while (index <= (count >> 1))
            {
                int child = index << 1;
                if (child < count && delayed[child]!.Message.TimeWord > delayed[child + 1]!.Message.TimeWord) child++;
                if (replacement.Message.TimeWord < delayed[child]!.Message.TimeWord) break;
                delayed[index] = delayed[child]; index = child;
            }
            delayed[index] = replacement;
        }
        token = new Token(removed); return true;
    }

    /// <summary>I4 continuation restore of the queue contents and clock. The saved messages
    /// are the same records Post would have cloned; the interned name codes are recomputed by
    /// the owning router (the saved names are carried). A restore replaces the queue only after
    /// every message has been validated, and never runs a script handler.</summary>
    internal void RestoreQueued(byte enabled, uint clockWord, IReadOnlyList<Message> readyMessages,
        IReadOnlyList<Message> delayedMessages)
    {
        ArgumentNullException.ThrowIfNull(readyMessages);
        ArgumentNullException.ThrowIfNull(delayedMessages);
        foreach (Message message in readyMessages.Concat(delayedMessages))
        {
            if (message.Source == uint.MaxValue || string.IsNullOrEmpty(message.Major) ||
                (message.TimeWord & ~TimeMask) != 0)
                throw new InvalidDataException("Invalid saved posted message");
        }
        if (ready.Count != 0 || DelayedCount != 0) RetireQueued();
        Enabled = enabled;
        ClockWord = clockWord & TimeMask;
        foreach (Message message in readyMessages)
        {
            var storage = new Storage(message, StaticAllocation);
            storage.Retain();
            ready.Enqueue(storage);
        }
        foreach (Message message in delayedMessages)
        {
            var storage = new Storage(message, StaticAllocation);
            storage.Retain();
            int index = delayed.Count;
            delayed.Add(storage);
            while (index > 1)
            {
                int parent = index >> 1;
                if (!(storage.Message.TimeWord < delayed[parent]!.Message.TimeWord)) break;
                delayed[index] = delayed[parent]; index = parent;
            }
            delayed[index] = storage;
        }
    }

    private sealed class NoopAllocation : IDisposable
    {
        public void Dispose() { }
    }

    private static readonly NoopAllocation StaticAlloc = new();
    private static IDisposable StaticAllocation => StaticAlloc;

    /// <summary>Explicit retirement without claiming original pump/destructor
    /// order. Detach queues before release callbacks, preserving reentrant Posts.</summary>
    public void RetireQueued()
    {
        var detachedReady = ready.ToArray(); var detachedDelayed = delayed.Skip(1).ToArray();
        ready.Clear(); delayed.Clear(); delayed.Add(null);
        List<Exception>? errors = null;
        foreach (var storage in detachedReady.Concat(detachedDelayed.Select(s => s!)))
            try { storage.Release(); } catch (Exception error) { (errors ??= []).Add(error); }
        if (errors is not null) throw new AggregateException(errors);
    }

    private static string CString(string? value)
    {
        if (value is null) return "";
        int zero = value.IndexOf('\0'); return zero < 0 ? value : value[..zero];
    }
}

/// <summary>Name-only manager-main callback adapter. Nested calls retain their
/// own creation frames, including failed creation. It never invokes a VM.</summary>
public sealed class NativePostedMessageCallbacks(Func<NativePostedMessages.Sender> sender,
    Func<uint> destination, Func<uint> rawDelay) : IDisposable
{
    private sealed record Frame(NativePostedMessages.Sender Sender, string Name,
        NativePostedMessages.Token? Token);
    private readonly List<Frame> frames = [];
    public bool Create(string major, string minor)
    {
        var source = sender();
        var token = NativePostedMessages.Create(source, major, minor, destination(), rawDelay());
        frames.Add(new(source, minor, token)); return token is not null;
    }
    public void Enqueue(string name)
    {
        var frame = Top(name);
        if (frame.Token is null) { frames.RemoveAt(frames.Count - 1); return; }
        try { NativePostedMessages.Post(frame.Sender, frame.Token); }
        catch
        {
            frames.Remove(frame); frame.Token.Dispose(); throw;
        }
    }
    public void Release(string name)
    {
        var frame = Top(name); frames.RemoveAt(frames.Count - 1); frame.Token?.Dispose();
    }
    private Frame Top(string name)
    {
        if (frames.Count == 0 || frames[^1].Name != name)
            throw new InvalidOperationException("Manager message callback creation/release order differs.");
        return frames[^1];
    }
    public void Dispose()
    {
        var detached = frames.ToArray(); frames.Clear();
        List<Exception>? errors = null;
        for (int i = detached.Length - 1; i >= 0; i--)
            try { detached[i].Token?.Dispose(); } catch (Exception error) { (errors ??= []).Add(error); }
        if (errors is not null) throw new AggregateException(errors);
    }
}
