using System.Buffers;
using TrainzLab.Runtime.Jobs;

namespace TrainzLab.Engine;

public static partial class NativeManagerDriverSpatial
{
    private struct SpatialRow930
    {internal float X,Y,Z,Square,Distance;internal bool Eligible,NeedsSqrt;}
    private sealed class SpatialJob930:ITrainWorkBatch
    {
        internal SpatialRow930[] Rows=[];internal int Count,Workers;
        public void Execute(int slot)
        {
            for(int i=Count*slot/Workers;i<Count*(slot+1)/Workers;i++)
            {
                ref var r=ref Rows[i];if(!r.Eligible)continue;
                float square=r.Y*r.Y,xSquared=r.X*r.X;square+=xSquared;float zSquared=r.Z*r.Z;square+=zSquared;
                r.Square=square;float inverse=0;
                if(square!=0){float root=MathF.Sqrt(square);r.NeedsSqrt=float.IsNaN(root);inverse=1f/root;}
                r.Distance=square*inverse;
            }
        }
    }
    [ThreadStatic] private static Stack<SpatialJob930>? spatialScratch930;
    public static long ParallelBatches930;
    // build97-fix7: below this many members the distances run on the calling thread (same per-row arithmetic).
    private static readonly int SpatialParallelMinimum97f7=int.TryParse(Environment.GetEnvironmentVariable("TRAINZLAB_SPATIAL_PARALLEL97F7"),out int spatial97f7)?spatial97f7:4096;
    private static Selection UpdatePrepared930(NativeSpatialPosition camera,short sx,short sy,
        IReadOnlyList<Member> members,Func<Member,NativeSpatialPosition> query,
        Action<uint,uint,float> publish,Action<uint> request,Action cancel,Func<float,float>? sqrt,
        Action<IReadOnlyList<Member>,uint>? publishBatch)
    {
        var pool=spatialScratch930??=new();var job=pool.Count==0?new SpatialJob930():pool.Pop();
        int count=members.Count;job.Rows=ArrayPool<SpatialRow930>.Shared.Rent(count);job.Count=count;
        job.Workers=count>=SpatialParallelMinimum97f7?Math.Min(4,Math.Max(1,Environment.ProcessorCount)):1; // build97-fix7
        try
        {
            float ex=camera.X+(float)(camera.SectorX-sx)*720f,ey=camera.Y+(float)(camera.SectorY-sy)*720f,ez=camera.Z+0f;
            // All provider/cache calls stay on the world owner. Jobs see values only.
            for(int i=0;i<count;i++)
            {
                var m=members[i];ref var row=ref job.Rows[i];row=default;
                if(m.Derailed!=0||m.Flag!=0)continue;
                var p=query(m);row.Eligible=true;
                row.X=(p.X+(float)(p.SectorX-sx)*720f)-ex;
                row.Y=(p.Y+(float)(p.SectorY-sy)*720f)-ey;row.Z=(p.Z+0f)-ez;
            }
            TrainWorkScheduler.Run(job,job.Workers);Interlocked.Increment(ref ParallelBatches930);
            uint nearest=0;float distance=1e10f;
            // Original ordered reduction retains ties and floating-point operation order.
            for(int i=0;i<count;i++)
            {
                ref var row=ref job.Rows[i];if(!row.Eligible)continue;
                if(row.NeedsSqrt)row.Distance=row.Square*(1f/(sqrt??throw new InvalidOperationException("Android sqrtf service required."))(row.Square));
                if(distance>row.Distance){distance=row.Distance;nearest=members[i].Identity;}
            }
            if(publishBatch is not null)publishBatch(members,nearest);
            else foreach(var m in members)publish(m.Identity,m.Identity==nearest?1u:0u,m.Identity==nearest?1f:0f);
            if(nearest!=0&&distance<=160)request(nearest);else cancel();
            return new(nearest,distance);
        }
        finally
        {ArrayPool<SpatialRow930>.Shared.Return(job.Rows);job.Rows=[];if(pool.Count<4)pool.Push(job);}
    }
}
