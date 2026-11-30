using OpenTK.Mathematics;
using TrainzLab.Runtime.Jobs;

namespace TrainzLab.Engine;

public sealed partial class NativeDrawnVehicleContacts
{
    // Only immutable network/support snapshots may implement this sampler. Its
    // construction/admission stays on the owner; jobs never capture a car,
    // route provider, native geometry owner, callback or RNG.
    private delegate bool BodySampler32(TrackPose pose,Quaternion attitude,float? front,float? rear,
        Quaternion nativeRail,out VehicleTrackGeometry.Frame frame);

    private struct FrameWork32
    {
        internal NativeRailPoseMap.PreparedResolution Resolution;
        internal NativeTrackCoordinate Coordinate;
        internal Quaternion Attitude,NativeRail;
        internal float? Front,Rear;
        internal double Prediction;
        internal VehicleTrackGeometry.Frame Frame;
        internal bool Succeeded;
        internal bool Cached;
        internal bool Parallel;
        internal int ProducerThread;
        internal SourceRailInput98? SourceRail;
    }

    private readonly record struct SourceRailInput98(NativeTrackCoordinate Coordinate,float Bogie0,float Bogie1,byte Height)
    {
        internal Quaternion Sample(NativeAuthoredTrackRoute route)
        {
            var a=route.SamplePoint(NativeTrackTraversal.Advance(route,Coordinate,Bogie0).Coordinate);
            var b=route.SamplePoint(NativeTrackTraversal.Advance(route,Coordinate,Bogie1).Coordinate);
            return NativeBodyOrientation.FromBogiePoints(a,b,Height);
        }
    }

    private sealed class FrameBatch32:ITrainWorkBatch
    {
        internal FrameWork32[] Work=[];
        internal BodySampler32? Sampler;
        internal NativeAuthoredTrackRoute? SourceRoute;
        internal int Start,Length,Workers;
        internal bool Capture;
        internal readonly int[] ThreadIds=new int[4];
        internal readonly int[] Completed=new int[4];
        public void Execute(int slot)
        {
            if(Capture)ThreadIds[slot]=Environment.CurrentManagedThreadId;
            // Fixed contiguous ranges avoid a shared atomic operation per car.
            int first=Start+Length*slot/Workers,last=Start+Length*(slot+1)/Workers;
            bool previous=ParallelTrack97f8.Active;
            if(SourceRoute is not null&&Workers>1)ParallelTrack97f8.Active=true;
            try
            {
                for(int i=first;i<last;i++)
                {
                    ref var work=ref Work[i];
                    if(work.Cached)continue;
                    try { Complete(ref work,Workers>1); }
                    catch(ParallelTrack97f8.NotReadyException) when(work.SourceRail.HasValue) { continue; }
                    if(Capture&&work.Succeeded)Completed[slot]++;
                }
            }
            finally { ParallelTrack97f8.Active=previous; }
        }

        internal void Complete(ref FrameWork32 work,bool parallel)
        {
            if(work.SourceRail is { } source)
            {
                work.NativeRail=source.Sample(SourceRoute!);
                work.SourceRail=null;
            }
            work.Succeeded=Sampler!(work.Resolution.Resolve(),work.Attitude,work.Front,work.Rear,
                work.NativeRail,out work.Frame);
            work.Parallel=parallel;
            if(Capture)work.ProducerThread=Environment.CurrentManagedThreadId;
        }
    }

    private readonly FrameBatch32 _frameBatch32=new();
    private FrameWork32[] _frameWork32=[];
    private int[] _baselineWork32=[],_epsilonWork32=[];
    private int _frameWorkCount32;
    private int _preparationWorkers32=4;
    private BodySampler32? _bodySampler32;
    private readonly Dictionary<NativeMotionVehicle,SourceInputs32> _sourceInputs32=[];
    private static readonly bool SourceRailJobsEnabled98=
        Environment.GetEnvironmentVariable("TRAINZLAB_CONTACT_SOURCE_PARALLEL98")=="1";
    private NativeMotionVehicle?[] _sourceRailOwners98=[];
    private bool _useSourceRailJobs98;
    private long _sourceRailParallel98,_sourceRailDeferrals98;
    private readonly record struct SourceInputs32(Quaternion Attitude,Quaternion NativeRail,float? Front,float? Rear);
    private long _batches32,_prepared32,_consumed32,_parallelConsumed32,_refused32;
    private long _preparationTicks32;
    private readonly HashSet<int> _consumingThreads32=[];

    /// <summary>Shared-team ceiling, not a new pool or a core-affinity policy.</summary>
    public int PreparationWorkers32
    {
        get=>_preparationWorkers32;
        set{if(value is<1 or>4)throw new ArgumentOutOfRangeException(nameof(value));_preparationWorkers32=value;}
    }
    /// <summary>Opt-in short functional evidence; no clocks/formatting in normal jobs.</summary>
    public bool CapturePreparation32 {get;set;}
    public bool PreparationEnabled32 {get;set;}=true;
    public object PreparationEvidence32=>new
    {
        batches=_batches32,prepared=_prepared32,consumed=_consumed32,
        parallelConsumed=_parallelConsumed32,refused=_refused32,
        preparationMs=(double)_preparationTicks32*1000/System.Diagnostics.Stopwatch.Frequency,
        workerThreads=_consumingThreads32.OrderBy(i=>i).ToArray(),workers=PreparationWorkers32,enabled=PreparationEnabled32,
        sourceRailParallel=_sourceRailParallel98,sourceRailDeferrals=_sourceRailDeferrals98
    };

    private void BeginPreparation32(int count,bool published)
    {
        if(_frameWork32.Length<count*2)
        {
            int capacity=Math.Max(count*2,64);_frameWork32=new FrameWork32[capacity];
            _baselineWork32=new int[capacity/2];_epsilonWork32=new int[capacity/2];
        }
        _frameWorkCount32=0;_sourceInputs32.Clear();_bodySampler32=PreparationEnabled32&&published&&count>=8?CaptureBodySampler32():null;
        _useSourceRailJobs98=_bodySampler32 is not null&&SourceRailJobsEnabled98&&PreparationWorkers32>1&&
            count>=PreparationParallelMinimum97f7;
        if(_useSourceRailJobs98&&_sourceRailOwners98.Length<_frameWork32.Length)
            _sourceRailOwners98=new NativeMotionVehicle?[_frameWork32.Length];
    }

    private bool AlreadyPredicted32(NativeMotionVehicle motion,double prediction)
        =>_predicted.TryGetValue(motion,out var cached)&&
            (cached.Prediction==prediction||cached.HasPrevious&&cached.PreviousPrediction==prediction&&
                BitConverter.DoubleToInt64Bits(cached.PreviousPrediction)==BitConverter.DoubleToInt64Bits(prediction));

    private void PrepareBaselines32(IReadOnlyList<NativeMotionVehicle> order)
    {
        _frameWorkCount32=0;
        Array.Fill(_baselineWork32,-1,0,order.Count);Array.Fill(_epsilonWork32,-1,0,order.Count);
        if(_bodySampler32 is null||order.Count<8)return;
        foreach(var motion in order)
        {
            // No isolated/free actor is pulled into speculative rail work.
            if(motion.Front is null&&motion.Rear is null||AlreadyPredicted32(motion,motion.PredictionMeters))continue;
            int index=CaptureFrameWork32(motion,motion.PredictionMeters);
            if(index>=0)_baselineWork32[_rowOf[motion]]=index;
        }
        RunFrameWork32(0);
    }

    private void PrepareEpsilons32()
    {
        if(_bodySampler32 is null)return;
        int first=_frameWorkCount32;
        foreach(var row in _candidates)
        {
            var a=row.A;var b=row.B;bool connected=a.Front==b?a.FrontConnected:a.RearConnected;
            if(row.Gap>.004&&(!connected||row.Gap<Math.Min(a.SlackMeters,b.SlackMeters)-.004))continue;
            Add(a);Add(b);
        }
        RunFrameWork32(first);
        void Add(NativeMotionVehicle motion)
        {
            int position=_rowOf[motion];double prediction=motion.PredictionMeters+.01;
            if(_epsilonWork32[position]>=0||AlreadyPredicted32(motion,prediction))return;
            int index=CaptureFrameWork32(motion,prediction);
            if(index>=0)_epsilonWork32[position]=index;
        }
    }

    private int CaptureFrameWork32(NativeMotionVehicle motion,double prediction)
    {
        var geometry=Geometry(motion);var car=Car(geometry);
        if(geometry.Body is not {} body||geometry.Coordinate.Edge<0||_world.TryGetNativeOffTrack(car,out _))return -1;
        var route=_binding.Route.Route;
        var coordinate=NativeTrackTraversal.Advance(route,geometry.Coordinate,(float)prediction).Coordinate;
        if(_frames.TryGetValue(geometry,out var cached)&&cached.Coordinate==coordinate&&cached.Attitude==body.Orientation)
        {
            int cachedIndex=_frameWorkCount32++;
            _frameWork32[cachedIndex]=new(){Coordinate=coordinate,Attitude=body.Orientation,Prediction=prediction,
                Frame=cached.Frame,Succeeded=true,Cached=true};return cachedIndex;
        }
        if(!_poses.TryPrepareResolution(coordinate,out var resolution))return -1;
        int index=_frameWorkCount32++;
        SourceRailInput98? pending=null;
        if(!_sourceInputs32.TryGetValue(motion,out var source))
        {
            var rail=new SourceRailInput98(geometry.Coordinate,geometry.Offsets.Bogie0,
                geometry.Offsets.Bogie1,geometry.SpanHeightFlag);
            if(_useSourceRailJobs98)
            {
                var(front,rear)=VehicleContactSpan.SelectBodyContacts(car.SourceParts);
                source=new(body.Orientation,default,front?.Z,rear?.Z);
                pending=rail;_sourceRailOwners98[index]=motion;
            }
            else
            {
                var nativeRail=rail.Sample(route);
                var(front,rear)=VehicleContactSpan.SelectBodyContacts(car.SourceParts);
                source=new(body.Orientation,nativeRail,front?.Z,rear?.Z);
                _sourceInputs32.Add(motion,source);
            }
        }
        _frameWork32[index]=new()
        {
            Resolution=resolution,Coordinate=coordinate,Attitude=body.Orientation,
            NativeRail=source.NativeRail,Front=source.Front,Rear=source.Rear,Prediction=prediction,SourceRail=pending
        };
        return index;
    }

    // build97-fix7: below this many pending samples the batch runs on the calling thread (each item is independent, so
    // the split does not change any result); TRAINZLAB_PREP_PARALLEL97F7 overrides.
    private static readonly int PreparationParallelMinimum97f7=
        int.TryParse(Environment.GetEnvironmentVariable("TRAINZLAB_PREP_PARALLEL97F7"),out int minimum97f7)?minimum97f7:128;
    private void RunFrameWork32(int start)
    {
        int length=_frameWorkCount32-start;if(length==0)return;
        int pending=0;for(int i=start;i<_frameWorkCount32;i++)if(!_frameWork32[i].Cached)pending++;
        if(pending==0)return;
        var batch=_frameBatch32;batch.Work=_frameWork32;batch.Sampler=_bodySampler32;
        batch.Start=start;batch.Length=length;batch.Workers=pending<PreparationParallelMinimum97f7?1:Math.Min(PreparationWorkers32,Math.Max(1,pending/32)); // build97-fix7
        batch.Capture=CapturePreparation32;Array.Clear(batch.ThreadIds);Array.Clear(batch.Completed);
        long before=CapturePreparation32?System.Diagnostics.Stopwatch.GetTimestamp():0;
        // Scheduler always drains posted jobs, including on exception, before
        // the owning nonlinear solver can read or commit anything.
        batch.SourceRoute=_useSourceRailJobs98?_binding.Route.Route:null;
        try
        {
            TrainWorkScheduler.Run(batch,batch.Workers);
            if(_useSourceRailJobs98)
            {
                // The jobs cannot create a route cache. Resume each cold
                // query on the owner, in the same order as serial capture.
                for(int i=start;i<_frameWorkCount32;i++)
                {
                    if(_sourceRailOwners98[i] is not { } motion)continue;
                    ref var work=ref _frameWork32[i];
                    if(work.SourceRail.HasValue)
                    {
                        batch.Complete(ref work,false);
                        if(CapturePreparation32)
                        {
                            _sourceRailDeferrals98++;
                            if(work.Succeeded)_prepared32++;
                        }
                    }
                    else if(CapturePreparation32&&work.Parallel)_sourceRailParallel98++;
                    _sourceInputs32.Add(motion,new(work.Attitude,work.NativeRail,work.Front,work.Rear));
                }
            }
        }
        finally
        {
            batch.Sampler=null;batch.SourceRoute=null;
            if(_useSourceRailJobs98)Array.Clear(_sourceRailOwners98,start,length);
        }
        if(CapturePreparation32)
        {
            _batches32++;_preparationTicks32+=System.Diagnostics.Stopwatch.GetTimestamp()-before;
            for(int i=0;i<batch.Workers;i++)
                if(batch.Completed[i]>0)_prepared32+=batch.Completed[i];
            for(int i=start;i<_frameWorkCount32;i++)if(!_frameWork32[i].Succeeded)_refused32++;
        }
    }

    private bool TryPreparedFrame32(NativeMotionVehicle motion,out VehicleTrackGeometry.Frame frame)
    {
        frame=default;
        if(_bodySampler32 is null||_preparedGeometry32 is not {} snapshot||!snapshot.IsCurrentOwner(_network)||
            !_rowOf.TryGetValue(motion,out int row))return false;
        int index=_baselineWork32[row];
        if(index<0||_frameWork32[index].Prediction!=motion.PredictionMeters)index=_epsilonWork32[row];
        if(index<0)return false;
        ref var work=ref _frameWork32[index];
        if(!work.Succeeded||work.Prediction!=motion.PredictionMeters)return false;
        var geometry=Geometry(motion);
        if(geometry.Body is not {} body||body.Orientation!=work.Attitude)return false;
        frame=work.Frame;_frames[geometry]=(work.Coordinate,work.Attitude,frame);
        if(CapturePreparation32&&!work.Cached)
        {
            _consumed32++;if(work.Parallel)_parallelConsumed32++;
            _consumingThreads32.Add(work.ProducerThread);
        }
        return true;
    }
}
