using System.Threading;

namespace TrainzLab.Engine;

/// <summary>Runs only closed, disjoint coupler graphs concurrently. Each graph
/// executes the unchanged scalar solver, in original world-car order, with all
/// thirty passes. No provider, commit, script, RNG, scene or GL call is a job.</summary>
internal sealed class NativeParallelCouplerSolver24
{
    private sealed class Layout(NativeMotionVehicle[] order,
        NativeMotionVehicle?[] front,NativeMotionVehicle?[] rear,
        NativeMotionVehicle[][] components)
    {
        internal readonly NativeMotionVehicle[] Order=order;
        internal readonly NativeMotionVehicle?[] Front=front,Rear=rear;
        internal readonly NativeMotionVehicle[][] Components=components;
        internal readonly IReadOnlyList<int> Sizes=Array.AsReadOnly(
            components.Select(component=>component.Length).ToArray());
        private int batchLimit;
        private NativeMotionVehicle[][]? batches;
        internal bool Matches(NativeMotionVehicle[] current)
        {
            if(current.Length!=Order.Length)return false;
            for(int i=0;i<current.Length;i++)
                if(!ReferenceEquals(current[i],Order[i])||
                    !ReferenceEquals(current[i].Front,Front[i])||
                    !ReferenceEquals(current[i].Rear,Rear[i]))return false;
            return true;
        }
        internal NativeMotionVehicle[][] Batches(int workers)
        {
            if(batchLimit==workers&&batches is not null)return batches;
            int count=Math.Min(workers,Components.Length);
            int[] loads=new int[count];
            var destination=new Dictionary<NativeMotionVehicle,int>(Order.Length,ReferenceEqualityComparer.Instance);
            foreach(int component in Enumerable.Range(0,Components.Length)
                .OrderByDescending(i=>Components[i].Length).ThenBy(i=>i))
            {
                int bin=0;
                for(int i=1;i<count;i++)if(loads[i]<loads[bin])bin=i;
                loads[bin]+=Components[component].Length;
                foreach(var vehicle in Components[component])destination.Add(vehicle,bin);
            }
            var rows=Enumerable.Range(0,count).Select(_=>new List<NativeMotionVehicle>()).ToArray();
            // Preserve original world order inside every batch, including when
            // disconnected components were interleaved in the supplied roster.
            foreach(var vehicle in Order)rows[destination[vehicle]].Add(vehicle);
            batches=rows.Select(row=>row.ToArray()).ToArray();batchLimit=workers;return batches;
        }
    }

    private readonly object gate=new();
    private Layout? layout;
    // One bounded process-lifetime team, not three new threads per scene/save.
    // Slots clear all world/job references before signalling completion.
    private readonly CouplerWorkBatch workBatch=new();
    private sealed class CouplerWorkBatch : Runtime.Jobs.ITrainWorkBatch
    {
        internal NativeMotionVehicle[][] Jobs=Array.Empty<NativeMotionVehicle[]>();
        internal float Elapsed;
        internal Evidence? Record;
        public void Execute(int index)=>RunBatch(Jobs[index],Elapsed,Record,index);
        internal void Clear(){Jobs=Array.Empty<NativeMotionVehicle[]>();Record=null;Elapsed=0;}
    }
    public int WorkerLimit24 {get;private set;}=4;
    /// <summary>build97-fix6: below this many vehicles the closed components are solved inline (TRAINZLAB_COUPLER_INLINE97F6).</summary>
    internal static readonly int InlineVehicles97f6=int.TryParse(Environment.GetEnvironmentVariable("TRAINZLAB_COUPLER_INLINE97F6"),out int inline97f6)?inline97f6:1024; // build97-fix7: 1024 (measured: hand-off cost far above the solve)
    public bool CaptureWorkerEvidence24 {get;private set;}
    public IReadOnlyList<int> LastComponentSizes24 {get;private set;}=Array.Empty<int>();
    public IReadOnlyList<int> LastWorkerThreads24 {get;private set;}=Array.Empty<int>();
    public int LastMaximumConcurrency24 {get;private set;}
    public string LastMode24 {get;private set;}="not-run";
    public long ParallelSolves24 {get;private set;}
    public long SerialSolves24 {get;private set;}
    public long LayoutBuilds24 {get;private set;}
    public long LayoutReuses24 {get;private set;}
    public int LastBatchCount24 {get;private set;}

    public void ConfigureWorkers24(int workers)
    {
        if(workers<1||workers>4)throw new ArgumentOutOfRangeException(nameof(workers));
        lock(gate)WorkerLimit24=workers;
    }
    public void ConfigureEvidence24(bool capture)
    {lock(gate)CaptureWorkerEvidence24=capture;}

    public void Solve(IReadOnlyList<NativeMotionVehicle> vehicles,float dt)
    {
        // No Count/index/enumerator access on generic callers. Their existing
        // enumeration/error/disposal behavior remains the original serial path.
        lock(gate)
        {
            LastWorkerThreads24=Array.Empty<int>();LastMaximumConcurrency24=0;LastBatchCount24=0;
            if(WorkerLimit24==1||vehicles is not NativeMotionVehicle[] ordered)
            {LastComponentSizes24=Array.Empty<int>();Serial(vehicles,dt,"serial-request-or-generic");return;}
            Layout? current=layout;
            if(current is not null&&current.Matches(ordered))LayoutReuses24++;
            else
            {
                current=Build(ordered);
                if(current is null)
                {
                    // Invalid/foreign graphs are NOT normalized or partially
                    // stepped in parallel. Original errors and partial stores run.
                    layout=null;LastComponentSizes24=Array.Empty<int>();
                    Serial(vehicles,dt,"serial-unclosed-or-invalid-graph");return;
                }
                layout=current;LayoutBuilds24++;
            }
            LastComponentSizes24=current.Sizes;
            if(current.Components.Length<2)
            {Serial(vehicles,dt,"serial-single-component");return;}

            // Every reference read/written by Predict/Constrain belongs to this
            // component. Union includes BOTH directed links, even if not reciprocal
            // or currently connected. Components contain no shared motion object.
            NativeMotionVehicle[][] jobs=current.Batches(WorkerLimit24);
            LastBatchCount24=jobs.Length;
            Evidence? evidence=CaptureWorkerEvidence24?new(jobs.Length):null;
            workBatch.Jobs=jobs;workBatch.Elapsed=dt;workBatch.Record=evidence;
            // build97-fix6: under InlineVehicles97f6 vehicles the same batches run here one after another (same
            // per-component work; components share no motion object). Waking the team cost far more than the solve.
            int vehicles97f6=0;foreach(int size97f6 in current.Sizes)vehicles97f6+=size97f6;
            bool inline97f6=vehicles97f6<InlineVehicles97f6;
            try{if(inline97f6)Runtime.Jobs.TrainWorkScheduler.RunInline97f6(workBatch,jobs.Length);else Runtime.Jobs.TrainWorkScheduler.Run(workBatch,jobs.Length);}
            finally{workBatch.Clear();}
            if(inline97f6){LastMode24="inline-closed-components";SerialSolves24++;return;}
            // Team completion is the join barrier. No commit/provider callback can
            // run before every component finishes. Do not retry serially after
            // an infrastructure/job failure: that would step partial work twice.
            LastMode24="parallel-closed-components";ParallelSolves24++;
            if(evidence is not null)
            {
                LastWorkerThreads24=Array.AsReadOnly(evidence.ThreadIds.Distinct().OrderBy(id=>id).ToArray());
                LastMaximumConcurrency24=evidence.Maximum;
            }
        }
    }

    private sealed class Evidence(int count)
    {
        internal readonly int[] ThreadIds=new int[count];
        private int active,maximum;
        internal int Maximum=>maximum;
        internal void Enter(int index)
        {
            ThreadIds[index]=Environment.CurrentManagedThreadId;
            int count=Interlocked.Increment(ref active),prior=Volatile.Read(ref maximum);
            while(count>prior)
            {
                int observed=Interlocked.CompareExchange(ref maximum,count,prior);
                if(observed==prior)break;
                prior=observed;
            }
        }
        internal void Leave()=>Interlocked.Decrement(ref active);
    }

    private static void RunBatch(NativeMotionVehicle[] job,float dt,Evidence? evidence,int index)
    {
        evidence?.Enter(index);
        try{NativeCouplerMotion.Solve(job,dt);}
        finally{evidence?.Leave();}
    }

    private void Serial(IReadOnlyList<NativeMotionVehicle> vehicles,float dt,string reason)
    {
        NativeCouplerMotion.Solve(vehicles,dt);
        LastMode24=reason;SerialSolves24++;
        if(CaptureWorkerEvidence24)
        {LastWorkerThreads24=Array.AsReadOnly(new[]{Environment.CurrentManagedThreadId});LastMaximumConcurrency24=1;}
    }

    private static Layout? Build(NativeMotionVehicle[] order)
    {
        var index=new Dictionary<NativeMotionVehicle,int>(order.Length,ReferenceEqualityComparer.Instance);
        for(int i=0;i<order.Length;i++)
            if(order[i] is null||!index.TryAdd(order[i],i))return null;
        int[] parent=Enumerable.Range(0,order.Length).ToArray();
        int Find(int value)
        {
            while(parent[value]!=value){parent[value]=parent[parent[value]];value=parent[value];}
            return value;
        }
        void Union(int a,int b){a=Find(a);b=Find(b);if(a!=b)parent[b]=a;}
        var front=new NativeMotionVehicle?[order.Length];var rear=new NativeMotionVehicle?[order.Length];
        for(int i=0;i<order.Length;i++)
        {
            front[i]=order[i].Front;rear[i]=order[i].Rear;
            if(front[i] is{} f){if(!index.TryGetValue(f,out int j))return null;Union(i,j);}
            if(rear[i] is{} r){if(!index.TryGetValue(r,out int j))return null;Union(i,j);}
        }
        var byRoot=new Dictionary<int,List<NativeMotionVehicle>>();
        var components=new List<List<NativeMotionVehicle>>();
        for(int i=0;i<order.Length;i++)
        {
            int root=Find(i);
            if(!byRoot.TryGetValue(root,out var component))
            {component=new();byRoot.Add(root,component);components.Add(component);}
            component.Add(order[i]);
        }
        return new((NativeMotionVehicle[])order.Clone(),front,rear,
            components.Select(component=>component.ToArray()).ToArray());
    }
}
