using System.Diagnostics;

namespace TrainzLab.Engine;

/// <summary>CPU scene construction records uploads; only the window thread
/// drains them. Each queue belongs to one load and is discarded on cancellation.</summary>
internal sealed class GpuUploadQueue : IDisposable
{
    private static readonly AsyncLocal<GpuUploadQueue?> Active = new();
    private readonly Queue<(Action Upload,long StagingBytes)> _uploads = new();
    private long _releasedStagingBytes;
    private long _stagingBytes97f11;
    private const long StagingCollectionInterval97f11 = 64L * 1024 * 1024;
    private bool _beganDrain;
    private bool _finishedDrain;
    public CancellationToken Token { get; set; }
    internal static CancellationToken ColdToken926=>Active.Value?.Token??default;
    public double UploadMilliseconds926 {get;private set;}
    public double CollectionMilliseconds926 {get;private set;}
    public int Collections926 {get;private set;}
    public int RedundantCollectionsAvoided926 {get;private set;}
    private int _lastCollection926=-1;
    private long _lastHeap926;
    private void CollectForDrain926(bool force=false)
    {
        int generation=GC.CollectionCount(2);long heap=GC.GetTotalMemory(false);
        // An intervening full GC that already returned the staging pages makes
        // a second forced compaction redundant. High heap growth still collects.
        if(!force&&generation!=_lastCollection926&&heap<=_lastHeap926+8L*1024*1024)
        {RedundantCollectionsAvoided926++;_lastCollection926=generation;_lastHeap926=heap;return;}
        var watch=Stopwatch.StartNew();CollectCompletedBuildPhase();
        CollectionMilliseconds926+=watch.Elapsed.TotalMilliseconds;Collections926++;
        _lastCollection926=GC.CollectionCount(2);_lastHeap926=GC.GetTotalMemory(false);
    }

    internal bool TraceLegacyEditor97f11 { get; set; }
    public int Completed { get; private set; }
    public int Total => Completed + _uploads.Count;
    public bool Done => _uploads.Count == 0;
    public static void Run(Action upload)
        =>Run(upload,0);
    internal static void CheckColdCancellation922()=>Active.Value?.Token.ThrowIfCancellationRequested();
    public static void Run(Action upload,long stagingBytes)
    {
        if(stagingBytes<0)throw new ArgumentOutOfRangeException(nameof(stagingBytes));
        if (Active.Value is { } queue)
        {
            queue.Token.ThrowIfCancellationRequested();
            queue._uploads.Enqueue((upload, stagingBytes));
            queue._stagingBytes97f11 += stagingBytes;
        }
        else upload();
    }
    public IDisposable Record()
    {
        if (Active.Value is not null) throw new InvalidOperationException("Nested GPU recording");
        Active.Value = this;
        return new Recording();
    }
    private sealed class Recording : IDisposable
    { public void Dispose() => Active.Value = null; }
    public void Drain(double budgetMs = 8, bool boundedPrepared97f11 = false)
    {
        if (!_beganDrain && _uploads.Count > 0)
        {
            _beganDrain = true;
            // This is the one cold-load publication boundary, after CPU scene
            // construction has finished and before native graphics allocations.
            // Return temporary build/LOH capacity before the driver needs it;
            // do not impose a permanent heap limit or collect during gameplay.
            var memory = GC.GetGCMemoryInfo();
            bool deferInitialCollection = boundedPrepared97f11 &&
                _stagingBytes97f11 < StagingCollectionInterval97f11 &&
                memory.HighMemoryLoadThresholdBytes > 0 &&
                memory.MemoryLoadBytes + StagingCollectionInterval97f11 < memory.HighMemoryLoadThresholdBytes &&
                Environment.GetEnvironmentVariable("TRAINZLAB_PREPARED_UPLOAD_GC97F11") != "0";
            if (deferInitialCollection)
                Console.WriteLine($"loading: bounded prepared upload queue, {_stagingBytes97f11} staging bytes");
            else CollectForDrain926(force:true);
        }
        var timer = Stopwatch.StartNew();
        while (_uploads.Count > 0)
        {
            _releasedStagingBytes+=PublishOne(); Completed++;
            // GPU buffer creation allocates outside the CLR. Once64MiB of
            // completed temporary arrays have lost their queue owner, reclaim
            // those arrays before the driver creates the next native copies.
            // This only runs on a cold-load queue, never per gameplay frame.
            if(_releasedStagingBytes>=StagingCollectionInterval97f11)
            {CollectForDrain926();_releasedStagingBytes=0;}
            if (timer.Elapsed.TotalMilliseconds >= budgetMs) break;
        }
        if (_beganDrain && !_finishedDrain && _uploads.Count==0)
        {
            _finishedDrain = true;
            // Completed closures no longer own temporary render arrays. Return
            // those pages before constructing the authoritative native world.
            var memory = GC.GetGCMemoryInfo();
            bool defer = boundedPrepared97f11 && _releasedStagingBytes < StagingCollectionInterval97f11 &&
                memory.HighMemoryLoadThresholdBytes > 0 &&
                memory.MemoryLoadBytes + StagingCollectionInterval97f11 < memory.HighMemoryLoadThresholdBytes &&
                Environment.GetEnvironmentVariable("TRAINZLAB_OVERLAP_DRIVER_START97F11") != "0";
            if (defer) RedundantCollectionsAvoided926++;
            else CollectForDrain926(force: _lastCollection926 < 0);
        }
    }
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private long PublishOne()
    {
        var item = _uploads.Dequeue();
        if (TraceLegacyEditor97f11)
            Console.WriteLine($"loading: editor GPU {Completed} {item.Upload.Method.DeclaringType?.Name}/{item.Upload.Method.Name} ({item.StagingBytes} B)");
        var watch=Stopwatch.StartNew();item.Upload();UploadMilliseconds926+=watch.Elapsed.TotalMilliseconds;return item.StagingBytes;
    }
    internal static void CollectCompletedBuildPhase()
    {
#if !TRAINZLAB_ANDROID
        System.Runtime.GCSettings.LargeObjectHeapCompactionMode =
            System.Runtime.GCLargeObjectHeapCompactionMode.CompactOnce;
#endif
        GC.Collect(GC.MaxGeneration,GCCollectionMode.Forced,blocking:true,compacting:true);
    }
    public void Dispose() => _uploads.Clear();
}
