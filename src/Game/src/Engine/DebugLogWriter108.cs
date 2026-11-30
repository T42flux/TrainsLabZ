using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>One ordered disk consumer. Normal producers only enqueue; serialization,
/// writes and periodic flushes run on its dedicated thread. A full bounded queue applies
/// backpressure rather than dropping evidence. Explicit Flush/Dispose drain durably.</summary>
internal sealed class DebugLogWriter108 : IDisposable
{
    internal const int QueueCapacity = 4096;
    private readonly record struct Work(DebugEntry? Entry, TaskCompletionSource<bool>? Barrier);
    private readonly BlockingCollection<Work> _pending;
    private readonly CancellationTokenSource _fault = new();
    private readonly Stream _stream;
    private readonly StreamWriter _writer;
    private readonly Action<Exception>? _failed;
    private readonly Thread _thread;
    private Exception? _failure;
    private int _stopping;
    private long _accepted, _serialized;

    internal DebugLogWriter108(string path, Action<Exception> failed)
        : this(new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read,
            65536, FileOptions.SequentialScan), failed) { }

    // Stream injection exercises the actual serializer/writer/flush path with controlled
    // slow/failing physical I/O. Production always supplies the FileStream above.
    internal DebugLogWriter108(Stream stream, Action<Exception>? failed = null, int capacity = QueueCapacity)
    {
        _stream = stream;
        _writer = new StreamWriter(stream, new UTF8Encoding(false), 65536, leaveOpen: true);
        _pending = new BlockingCollection<Work>(capacity);
        _failed = failed;
        _thread = new Thread(Run) { IsBackground = true, Name = "TrainzLab log writer" };
        _thread.Start();
    }

    internal Exception? Failure => Volatile.Read(ref _failure);
    internal long Accepted => Interlocked.Read(ref _accepted);
    internal long Serialized => Interlocked.Read(ref _serialized);
    internal int Pending => _pending.Count;

    internal void Add(DebugEntry entry)
    {
        Enqueue(new(entry, null));
        Interlocked.Increment(ref _accepted);
    }

    private void Enqueue(Work work)
    {
        ThrowIfFailed();
        if (Volatile.Read(ref _stopping) != 0) throw new ObjectDisposedException(nameof(DebugLogWriter108));
        try { _pending.Add(work, _fault.Token); }
        catch (OperationCanceledException) { ThrowIfFailed(); throw; }
        catch (InvalidOperationException) { ThrowIfFailed(); throw; }
    }

    internal void Flush()
    {
        var barrier = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        Enqueue(new(null, barrier));
        try { barrier.Task.WaitAsync(_fault.Token).GetAwaiter().GetResult(); }
        catch (OperationCanceledException) { ThrowIfFailed(); throw; }
        ThrowIfFailed();
    }

    private void FlushDisk(bool durable)
    {
        _writer.Flush();
        if (durable && _stream is FileStream file) file.Flush(flushToDisk: true);
        else if (durable) _stream.Flush();
    }

    private void Run()
    {
        long nextFlush = Stopwatch.GetTimestamp() + Stopwatch.Frequency / 4;
        try
        {
            while (!_pending.IsCompleted)
            {
                if (_pending.TryTake(out var work, 250))
                {
                    if (work.Entry is { } entry)
                    {
                        _writer.WriteLine(JsonSerializer.Serialize(entry));
                        Interlocked.Increment(ref _serialized);
                    }
                    else if (work.Barrier is { } barrier)
                    {
                        FlushDisk(durable: true);
                        barrier.TrySetResult(true);
                    }
                }
                if (Stopwatch.GetTimestamp() >= nextFlush)
                {
                    FlushDisk(durable: false);
                    nextFlush = Stopwatch.GetTimestamp() + Stopwatch.Frequency / 4;
                }
            }
            FlushDisk(durable: true);
        }
        catch (Exception error)
        {
            PublishFailure(error);
        }
        finally
        {
            try { _writer.Dispose(); }
            catch (Exception error) { PublishFailure(error); }
            try { _stream.Dispose(); }
            catch (Exception error) { PublishFailure(error); }
        }
    }

    private void PublishFailure(Exception error)
    {
        if (Interlocked.CompareExchange(ref _failure, error, null) is not null) return;
        // Release blocked producers/flush callers BEFORE notifying the UI, whose lock
        // may currently be held by a producer at the explicit capacity boundary.
        _fault.Cancel();
        _pending.CompleteAdding();
        try { _failed?.Invoke(error); } catch { /* Original failure remains observable. */ }
    }

    private void ThrowIfFailed()
    {
        if (Failure is { } error)
            throw new IOException("The ordered run log could not be persisted; logging is incomplete.", error);
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _stopping, 1) == 0) _pending.CompleteAdding();
        _thread.Join();
        // Failure is never reported as a successful flush/shutdown. Pending records
        // remain in this bounded queue for diagnosis; they are not silently discarded.
        ThrowIfFailed();
    }
}
