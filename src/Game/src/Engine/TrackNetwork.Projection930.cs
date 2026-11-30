using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrackNetwork
{
    private sealed class ProjectionIndex930
    {
        internal SmoothRailPath? Smooth;
        internal int Edges;
        internal readonly Dictionary<(int,int),List<int>> Cells=[];
        internal readonly List<int> Wide=[];
        internal (Vector3 Minimum, Vector3 Maximum)[] Bounds = [];
        internal ITurntableNetwork? Tables;
        internal int[] Decks=[];
    }
    private ProjectionIndex930? projectionIndex930;
    private const float ProjectionCell930=256;
    internal void PrepareProjectionIndex97f11()
    {
        if (Environment.GetEnvironmentVariable("TRAINZLAB_PREPARE_PROJECTION97F11") == "0")
            return;
        using var timing = new LoadTiming("prepared track projection cells");
        EnsureProjectionIndex930();
    }

    private ProjectionIndex930 EnsureProjectionIndex930()
    {
        var index=projectionIndex930;
        if(index is null||index.Edges!=_edges.Length||!ReferenceEquals(index.Smooth,_smooth))
        {
            index = new()
            {
                Smooth = _smooth, Edges = _edges.Length,
                Bounds = new (Vector3, Vector3)[_edges.Length]
            };
            for(int edge=0;edge<_edges.Length;edge++)
            {
                (Vector3 lo,Vector3 hi)=_smooth is not null?_smooth.ProjectionBounds930(edge):
                    (Vector3.ComponentMin(Vertex(_edges[edge].A),Vertex(_edges[edge].B)),Vector3.ComponentMax(Vertex(_edges[edge].A),Vertex(_edges[edge].B)));
                // Include float interpolation/rounding at a cell boundary conservatively.
                lo-=new Vector3(.02f);hi+=new Vector3(.02f);
                index.Bounds[edge] = (lo, hi);
                int x0=(int)MathF.Floor(lo.X/ProjectionCell930),x1=(int)MathF.Floor(hi.X/ProjectionCell930);
                int z0=(int)MathF.Floor(lo.Z/ProjectionCell930),z1=(int)MathF.Floor(hi.Z/ProjectionCell930);
                if((long)(x1-x0+1)*(z1-z0+1)>4096){index.Wide.Add(edge);continue;}
                for(int x=x0;x<=x1;x++)for(int z=z0;z<=z1;z++)
                {if(!index.Cells.TryGetValue((x,z),out var rows))index.Cells[(x,z)]=rows=[];rows.Add(edge);}
            }
            projectionIndex930=index;
        }
        return index;
    }

    /// <summary>Exact existing edge projection, restricted to a caller's acceptance radius.
    /// The broad phase encloses ALL sampled curve points, not just edge endpoints.
    /// Ascending edge order preserves the original nearest/tie decision.</summary>
    public (float Distance, TrackPose Pose) ProjectWithin930(Vector3 point, float radius, bool railOnly = false)
        => ProjectWithinCore930(point, radius, railOnly, requireAcceptedDistance: false);

    internal (float Distance, TrackPose Pose) ProjectDriverTarget97f11(Vector3 point, float radius)
        => ProjectWithinCore930(point, radius, railOnly: true, requireAcceptedDistance: true);

    internal void PrepareDriverProjection97f11() => PrepareProjectionDecks97f11();

    private ProjectionIndex930 PrepareProjectionDecks97f11()
    {
        var index = EnsureProjectionIndex930();
        if(!ReferenceEquals(index.Tables,Turntables))
        {
            index.Tables=Turntables;var decks=new List<int>();
            if(Turntables is {} tables)for(int edge=0;edge<_edges.Length;edge++)if(tables.IsDeckEdge(edge))decks.Add(edge);
            index.Decks=decks.ToArray();
        }
        return index;
    }

    private static readonly bool BoundsDriverScratch97f11 =
        Environment.GetEnvironmentVariable("TRAINZLAB_BOUND_HUD_SCRATCH97F11") != "0";

    private (float Distance, TrackPose Pose) ProjectBoundDriver97f11(ProjectionIndex930 index, Vector3 point, float radius)
    {
        int minX = (int)MathF.Floor((point.X - radius - .02f) / ProjectionCell930);
        int maxX = (int)MathF.Floor((point.X + radius + .02f) / ProjectionCell930);
        int minZ = (int)MathF.Floor((point.Z - radius - .02f) / ProjectionCell930);
        int maxZ = (int)MathF.Floor((point.Z + radius + .02f) / ProjectionCell930);
        if ((long)(maxX - minX + 1) * (maxZ - minZ + 1) > 4096) return Project(point, railOnly: true);

        int capacity = index.Wide.Count + index.Decks.Length;
        for (int x = minX; x <= maxX; x++)
            for (int z = minZ; z <= maxZ; z++)
                if (index.Cells.TryGetValue((x, z), out var cell)) capacity += cell.Count;
        int[] scratch = System.Buffers.ArrayPool<int>.Shared.Rent(capacity);
        try
        {
            int count = 0;
            var lower = point - new Vector3(radius);
            var upper = point + new Vector3(radius);
            // Moving decks are admitted independently using their live transforms.
            foreach (int edge in index.Decks)
                if (_edges[edge].Class == 0) scratch[count++] = edge;

            void Collect(List<int> rows)
            {
                foreach (int edge in rows)
                {
                    if (_edges[edge].Class != 0) continue;
                    var (minimum, maximum) = index.Bounds[edge];
                    if (maximum.X < lower.X || minimum.X > upper.X ||
                        maximum.Z < lower.Z || minimum.Z > upper.Z) continue;
                    scratch[count++] = edge;
                }
            }
            Collect(index.Wide);
            for (int x = minX; x <= maxX; x++)
                for (int z = minZ; z <= maxZ; z++)
                    if (index.Cells.TryGetValue((x, z), out var cell)) Collect(cell);

            Array.Sort(scratch, 0, count);
            float best = float.MaxValue;
            TrackPose pose = default;
            int previous = -1;
            for (int i = 0; i < count; i++)
            {
                int edge = scratch[i];
                if (edge == previous) continue;
                previous = edge;
                var (distance, s) = ProjectOnEdge(edge, point);
                if (distance < best)
                {
                    best = distance;
                    pose = new() { Edge = edge, S = s, Dir = 1 };
                }
            }
            return (best, pose);
        }
        finally { System.Buffers.ArrayPool<int>.Shared.Return(scratch); }
    }

    private (float Distance, TrackPose Pose) ProjectWithinCore930(Vector3 point, float radius, bool railOnly,
        bool requireAcceptedDistance)
    {
        if(!float.IsFinite(radius)||radius<0||!float.IsFinite(point.X)||!float.IsFinite(point.Y)||!float.IsFinite(point.Z))
            return Project(point,railOnly);
        if(Turntables is not null&&Turntables is not TurntableNetwork)return Project(point,railOnly);
        var index = PrepareProjectionDecks97f11();
        if (requireAcceptedDistance && BoundsDriverScratch97f11)
            return ProjectBoundDriver97f11(index, point, radius);
        var candidates=new HashSet<int>(index.Wide);candidates.UnionWith(index.Decks);
        int minX=(int)MathF.Floor((point.X-radius-.02f)/ProjectionCell930),maxX=(int)MathF.Floor((point.X+radius+.02f)/ProjectionCell930);
        int minZ=(int)MathF.Floor((point.Z-radius-.02f)/ProjectionCell930),maxZ=(int)MathF.Floor((point.Z+radius+.02f)/ProjectionCell930);
        if((long)(maxX-minX+1)*(maxZ-minZ+1)>4096)return Project(point,railOnly);
        for(int x=minX;x<=maxX;x++)for(int z=minZ;z<=maxZ;z++)
            if(index.Cells.TryGetValue((x,z),out var rows))candidates.UnionWith(rows);
        int[] ordered=candidates.ToArray();Array.Sort(ordered);
        float best=float.MaxValue;TrackPose pose=default;
        var lower = point - new Vector3(radius);
        var upper = point + new Vector3(radius);
        foreach(int edge in ordered)
        {
            if(railOnly&&_edges[edge].Class!=0)continue;
            if (requireAcceptedDistance && Array.BinarySearch(index.Decks, edge) < 0)
            {
                // Each interpolated sample is inside these padded segment bounds.
                // A point outside this horizontal square cannot pass the caller's
                // original 3-D distance test. Deck poses use their live transform.
                var (minimum, maximum) = index.Bounds[edge];
                if (maximum.X < lower.X || minimum.X > upper.X ||
                    maximum.Z < lower.Z || minimum.Z > upper.Z) continue;
            }
            var (distance,s)=ProjectOnEdge(edge,point);
            if(distance<best){best=distance;pose=new(){Edge=edge,S=s,Dir=1};}
        }
        return(best,pose);
    }
}
