using System.Collections.Concurrent;

namespace TrainzLab.Engine;

/// <summary>
/// Bounded FIFO writer admission. A native acknowledgement may write on its
/// calling thread only when no earlier queued or in-flight write exists.
/// The ordinary writer waits for that reserved write before later messages.
/// </summary>
internal sealed class GslOrderedOutbox83
{
    private readonly BlockingCollection<string> queue;
    private readonly object gate = new();
    private int outstanding;
    private bool inlineActive;
    private long inlineWrites, queuedWrites;

    internal GslOrderedOutbox83(int capacity) => queue = new(capacity);
    internal int Count => queue.Count;
    internal bool IsAddingCompleted => queue.IsAddingCompleted;
    internal int Outstanding { get { lock (gate) return outstanding; } }
    internal long InlineWrites => Interlocked.Read(ref inlineWrites);
    internal long QueuedWrites => Interlocked.Read(ref queuedWrites);

    // Legacy shutdown uses ordinary FIFO admission only.
    internal bool TryAdd(string line) => TryAdd(line, false, static _ => throw new InvalidOperationException("Ordinary write cannot be inline"));

    internal bool TryAdd(string line, bool preferInline, Action<string> writeInline)
    {
        bool direct;
        lock (gate)
        {
            direct = preferInline && outstanding == 0 && !queue.IsAddingCompleted;
            if (direct)
            {
                inlineActive = true;
                outstanding++;
            }
            else
            {
                // Increment before publication: the consumer can dequeue as
                // soon as TryAdd succeeds. Failed admission leaves no ticket.
                outstanding++;
                try
                {
                    if (!queue.TryAdd(line)) { outstanding--; return false; }
                    Interlocked.Increment(ref queuedWrites);
                    return true;
                }
                catch { outstanding--; throw; }
            }
        }
        try
        {
            writeInline(line);
            Interlocked.Increment(ref inlineWrites);
            return true;
        }
        finally
        {
            lock (gate)
            {
                outstanding--;
                inlineActive = false;
                Monitor.PulseAll(gate);
            }
        }
    }

    internal void Consume(Action<string> write)
    {
        foreach (string line in queue.GetConsumingEnumerable())
        {
            lock (gate)
                while (inlineActive) Monitor.Wait(gate);
            // This ticket remains outstanding through flush. An inline
            // caller cannot overtake an already-dequeued ordinary message.
            try { write(line); }
            finally { lock (gate) outstanding--; }
        }
    }

    internal void CompleteAdding()
    {
        lock (gate) queue.CompleteAdding();
    }
}
