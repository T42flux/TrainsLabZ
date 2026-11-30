using System.Runtime.ExceptionServices;

namespace TrainzLab.Runtime.Jobs;

internal interface ITrainWorkBatch
{
    void Execute(int index);
}

/// <summary>One bounded process-lifetime train team. Callers admit independent
/// jobs; every posted job joins before live callbacks, publication or teardown.</summary>
internal sealed class TrainWorkScheduler : IDisposable
{
    private static readonly Lazy<TrainWorkScheduler> Shared=new(()=>new(),LazyThreadSafetyMode.ExecutionAndPublication);
    [ThreadStatic] private static int _executing;
    private readonly object _dispatch=new();
    private readonly Slot[] _slots;
    private bool _disposed;

    internal static void Run(ITrainWorkBatch batch,int count)
    {
        ArgumentNullException.ThrowIfNull(batch);
        if(count is<1 or>4)throw new ArgumentOutOfRangeException(nameof(count));
        if(count==1||_executing!=0)
        {for(int i=0;i<count;i++)Execute(batch,i);return;}
        Shared.Value.Dispatch(batch,count);
    }

    /// <summary>build97-fix6: the same jobs in index order on the calling thread (small work).</summary>
    internal static void RunInline97f6(ITrainWorkBatch batch,int count)
    {
        ArgumentNullException.ThrowIfNull(batch);
        if(count is<1 or>4)throw new ArgumentOutOfRangeException(nameof(count));
        for(int i=0;i<count;i++)Execute(batch,i);
    }

    private TrainWorkScheduler()
    {
        var created=new List<Slot>(3);
        try{for(int i=1;i<=3;i++)created.Add(new Slot(i));_slots=created.ToArray();}
        catch{foreach(var slot in created)slot.Stop();foreach(var slot in created)slot.JoinAndDispose();throw;}
        AppDomain.CurrentDomain.ProcessExit+=OnProcessExit;
    }

    private static void Execute(ITrainWorkBatch batch,int index)
    {_executing++;try{batch.Execute(index);}finally{_executing--;}}

    private void Dispatch(ITrainWorkBatch batch,int count)
    {
        lock(_dispatch)
        {
            ObjectDisposedException.ThrowIf(_disposed,this);
            int posted=0;Exception? failure=null;
            try
            {
                for(int i=1;i<count;i++){_slots[i-1].Post(batch,i);posted++;}
                Execute(batch,0);
            }
            catch(Exception error){failure=error;}
            finally
            {
                // Drain every posted slot even when owner work throws. Retain
                // the first job-order failure, never replay partial mutation.
                for(int i=0;i<posted;i++)
                {var error=_slots[i].Complete();if(failure is null&&error is not null)failure=error;}
            }
            if(failure is not null)ExceptionDispatchInfo.Capture(failure).Throw();
        }
    }

    private sealed class Slot
    {
        private readonly AutoResetEvent _start=new(false);
        private readonly ManualResetEventSlim _finished=new(false);
        private readonly Thread _thread;
        private ITrainWorkBatch? _batch;
        private int _index;
        private Exception? _error;
        private volatile bool _stopping;
        internal Slot(int number)
        {
            _thread=new Thread(Loop){IsBackground=true,Name="trainz-worker-"+number};
            try{_thread.Start();}catch{_start.Dispose();_finished.Dispose();throw;}
        }
        internal void Post(ITrainWorkBatch batch,int index)
        {_finished.Reset();_error=null;_batch=batch;_index=index;_start.Set();}
        private void Loop()
        {
            // build97-fix6: the team threads take the same core class and priority as the world-step worker; phones put
            // default threads on the slow cluster, so a parallel job waited for its slowest batch on a little core.
            TrainzLab.Engine.CoreSelection96.PreferPerformanceCores();
            TrainzLab.Engine.ThreadPriority97f5.RaiseCurrentThreadOnAndroid();
            while(true)
            {
                _start.WaitOne();if(_stopping)return;
                try{Execute(_batch!,_index);}catch(Exception error){_error=error;}
                finally{_batch=null;_finished.Set();}
            }
        }
        internal Exception? Complete(){_finished.Wait();var error=_error;_error=null;return error;}
        internal void Stop(){_stopping=true;_start.Set();}
        internal void JoinAndDispose(){_thread.Join();_start.Dispose();_finished.Dispose();}
    }

    private void OnProcessExit(object? sender,EventArgs args)=>Dispose();
    public void Dispose()
    {
        lock(_dispatch)
        {
            if(_disposed)return;_disposed=true;
            foreach(var slot in _slots)slot.Stop();foreach(var slot in _slots)slot.JoinAndDispose();
            AppDomain.CurrentDomain.ProcessExit-=OnProcessExit;
        }
    }
}
