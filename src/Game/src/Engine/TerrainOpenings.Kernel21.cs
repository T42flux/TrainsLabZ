using OpenTK.Mathematics;
using TrainzLab.Assets;
namespace TrainzLab.Engine;
public static partial class TerrainOpenings
{
    private sealed record Volume(Vector3 Origin, Vector3[] Normals, float[] Limits,
        Vector3 Min, Vector3 Max);
    private static void AppendTunnel21(List<Volume> volumes,SceneAssets assets,SplineAssetInfo asset,IReadOnlyList<Vector3> path)
    {
            var body = SplineBuilder.MainModule(assets, asset);
            if (body.Count == 0) throw new InvalidDataException("Tunnel has no body mesh: " + asset.Kuid);
            float xmin = body.Min(m => assets.Meshes[m.MeshId].AabbMin.X);
            float xmax = body.Max(m => assets.Meshes[m.MeshId].AabbMax.X);
            float roof = body.Max(m => assets.Meshes[m.MeshId].AabbMax.Y) - .02f;
            float floor = body.Min(m => assets.Meshes[m.MeshId].AabbMin.Y) - .15f;
            for (int i = 0; i + 1 < path.Count; i++)
            {
                Vector3 a = path[i];
                Vector3 b = path[i+1];
                Vector3 forward = Vector3.Normalize(new(b.X-a.X, 0, b.Z-a.Z));
                Vector3 right = new(forward.Z, 0, -forward.X);
                float length = Vector3.Dot(b-a, forward);
                // Small overlap seals adjacent volumes on curved mouths.
                Vector3[] normals = { right, -right, forward, -forward, Vector3.UnitY, -Vector3.UnitY };
                float[] limits = { xmax, -xmin, length+.03f, .03f,
                    MathF.Max(a.Y,b.Y)+roof-a.Y, -(MathF.Min(a.Y,b.Y)+floor-a.Y) };
                Vector3 lo = new(float.MaxValue), hi = new(float.MinValue);
                foreach(float x in new[]{xmin,xmax}) foreach(float z in new[]{-.03f,length+.03f})
                    foreach(float y in new[]{-limits[5],limits[4]})
                    {
                        Vector3 p=a+right*x+forward*z+Vector3.UnitY*y;
                        lo=Vector3.ComponentMin(lo,p); hi=Vector3.ComponentMax(hi,p);
                    }
                volumes.Add(new(a,normals,limits,lo,hi));
            }
    }
    private static void AppendPit21(List<Volume> volumes,TurntableRecord table)
    {
            // The pit floor and circular wall are source meshes; uncover the
            // inside of the ring without removing the surrounding scenery.
            Vector3 p=table.Pivot;
            float radius=table.RingRadiusM-.25f;
            var normals=new List<Vector3>(); var limits=new List<float>();
            for(int k=0;k<48;k++)
            {
                float a=k*MathF.Tau/48;
                normals.Add(new(MathF.Cos(a),0,MathF.Sin(a))); limits.Add(radius);
            }
            normals.Add(Vector3.UnitY); limits.Add(.3f);
            normals.Add(-Vector3.UnitY); limits.Add(4f);
            volumes.Add(new(p,normals.ToArray(),limits.ToArray(),p-new Vector3(radius,4,radius),p+new Vector3(radius,.3f,radius)));
    }
    private const float CutCellSize98 = 20;
    private sealed record CutVolumeIndex98(Vector3 Min, Vector3 Max, Dictionary<(int,int),List<int>> Grid);

    private static CutVolumeIndex98 IndexCutVolumes98(List<Volume> volumes)
    {
        const float cell = CutCellSize98;
        Vector3 volumeMin=volumes[0].Min,volumeMax=volumes[0].Max;
        var grid=new Dictionary<(int,int),List<int>>();
        for(int i=0;i<volumes.Count;i++)
        {
            var v=volumes[i];
            volumeMin=Vector3.ComponentMin(volumeMin,v.Min);
            volumeMax=Vector3.ComponentMax(volumeMax,v.Max);
            for(int x=(int)MathF.Floor(v.Min.X/cell);x<=(int)MathF.Floor(v.Max.X/cell);x++)
                for(int z=(int)MathF.Floor(v.Min.Z/cell);z<=(int)MathF.Floor(v.Max.Z/cell);z++)
                {
                    if(!grid.TryGetValue((x,z),out var list)) grid[(x,z)]=list=new();
                    list.Add(i);
                }
        }
        return new(volumeMin, volumeMax, grid);
    }

    private static (float[] Vertices,uint[] Indices) CutVolumes21(List<Volume> volumes,float[] vertices,uint[] indices,int stride,
        bool preview98 = false,CutVolumeIndex98? volumeIndex = null)
    {
        if (volumes.Count == 0) return (vertices,indices);
        const float cell = CutCellSize98;
        var (volumeMin, volumeMax, grid) = volumeIndex ?? IndexCutVolumes98(volumes);
        (List<float> Vertices, List<uint> Indices, int Changed) ClipRange(int begin, int end)
        {
        GpuUploadQueue.CheckColdCancellation922();
        var clippedVertices = new List<float>();
        var triangles = new List<uint>(end - begin);
        int changed = 0;
        float[] Read(uint i) => vertices.AsSpan(checked((int)i*stride),stride).ToArray();
        Vector3 Pos(float[] v) => new(v[0],v[1],v[2]);
        void Emit(List<float[]> polygon)
        {
            if(polygon.Count<3) return;
            uint offset = checked((uint)((vertices.Length + (long)clippedVertices.Count) / stride));
            foreach (var v in polygon) clippedVertices.AddRange(v);
            for(uint j=1;j+1<polygon.Count;j++)
            {
                if(Vector3.Cross(Pos(polygon[(int)j])-Pos(polygon[0]),
                    Pos(polygon[(int)j+1])-Pos(polygon[0])).LengthSquared<1e-12f) continue;
                triangles.Add(offset);triangles.Add(offset+j);triangles.Add(offset+j+1);
            }
        }
        for (int i = begin; i < end; i += 3)
        {
            // fix4: allocation-free test first. A triangle whose bounds meet no volume's bounds in any grid cell is
            // never clipped (the loop below would skip every candidate and keep it unchanged), so keep it directly.
            // Only triangles that can meet a volume run the original clipping code, in the original order. Before,
            // every terrain triangle allocated vertex copies, a list, a HashSet and LINQ enumerators first.
            {
                int va=checked((int)indices[i]*stride),vb=checked((int)indices[i+1]*stride),vc=checked((int)indices[i+2]*stride);
                Vector3 pa=new(vertices[va],vertices[va+1],vertices[va+2]),pb=new(vertices[vb],vertices[vb+1],vertices[vb+2]),pc=new(vertices[vc],vertices[vc+1],vertices[vc+2]);
                Vector3 tlo=Vector3.ComponentMin(Vector3.ComponentMin(pa,pb),pc),thi=Vector3.ComponentMax(Vector3.ComponentMax(pa,pb),pc);
                if (thi.X<volumeMin.X || tlo.X>volumeMax.X || thi.Y<volumeMin.Y || tlo.Y>volumeMax.Y ||
                    thi.Z<volumeMin.Z || tlo.Z>volumeMax.Z)
                {
                    triangles.Add(indices[i]);triangles.Add(indices[i+1]);triangles.Add(indices[i+2]);
                    continue;
                }
                bool meets=false;
                int minX=(int)MathF.Floor(tlo.X/cell),maxX=(int)MathF.Floor(thi.X/cell);
                int minZ=(int)MathF.Floor(tlo.Z/cell),maxZ=(int)MathF.Floor(thi.Z/cell);
                for(int x=minX;x<=maxX&&!meets;x++)
                    for(int z=minZ;z<=maxZ&&!meets;z++)
                        if(grid.TryGetValue((x,z),out var near))
                            foreach(int id in near)
                            {
                                var v=volumes[id];
                                if(!(thi.Y<v.Min.Y || tlo.Y>v.Max.Y || thi.X<v.Min.X || tlo.X>v.Max.X || thi.Z<v.Min.Z || tlo.Z>v.Max.Z)){meets=true;break;}
                            }
                if(!meets){triangles.Add(indices[i]);triangles.Add(indices[i+1]);triangles.Add(indices[i+2]);continue;}
            }
            var triangle=new List<float[]> {Read(indices[i]),Read(indices[i+1]),Read(indices[i+2])};
            Vector3 lo=triangle.Select(Pos).Aggregate(Vector3.ComponentMin);
            Vector3 hi=triangle.Select(Pos).Aggregate(Vector3.ComponentMax);
            var candidates=new HashSet<int>();
            for(int x=(int)MathF.Floor(lo.X/cell);x<=(int)MathF.Floor(hi.X/cell);x++)
                for(int z=(int)MathF.Floor(lo.Z/cell);z<=(int)MathF.Floor(hi.Z/cell);z++)
                    if(grid.TryGetValue((x,z),out var list)) candidates.UnionWith(list);
            var fragments=new List<List<float[]>> {triangle};
            bool touched=false;
            foreach(int id in candidates)
            {
                var v=volumes[id];
                if(hi.Y<v.Min.Y || lo.Y>v.Max.Y || hi.X<v.Min.X || lo.X>v.Max.X || hi.Z<v.Min.Z || lo.Z>v.Max.Z) continue;
                var next=new List<List<float[]>>();
                foreach(var fragment in fragments)
                {
                    var inside=fragment;
                    var outside=new List<List<float[]>>();
                    for(int plane=0;plane<v.Normals.Length && inside.Count>=3;plane++)
                    {
                        var keep=new List<float[]>(); var reject=new List<float[]>();
                        bool hasOutside = false;
                        for(int k=0;k<inside.Count;k++)
                        {
                            float[] a=inside[k],b=inside[(k+1)%inside.Count];
                            float da=Vector3.Dot(Pos(a)-v.Origin,v.Normals[plane])-v.Limits[plane];
                            float db=Vector3.Dot(Pos(b)-v.Origin,v.Normals[plane])-v.Limits[plane];
                            // A vertex on the plane closes both pieces of the split polygon.
                            if(da<=0) keep.Add(a);
                            if(da>=0) reject.Add(a);
                            if(da>0) hasOutside = true;
                            if((da<0 && db>0)||(da>0 && db<0))
                            {
                                float t=da/(da-db); var edge=new float[stride];
                                for(int c=0;c<stride;c++) edge[c]=a[c]+t*(b[c]-a[c]);
                                keep.Add(edge); reject.Add(edge);
                            }
                        }
                        if(hasOutside && reject.Count>=3) outside.Add(reject);
                        inside=keep;
                    }
                    if(inside.Count>=3) { next.AddRange(outside); touched=true; }
                    else next.Add(fragment); // no intersection: preserve original topology
                }
                fragments=next;
            }
            if(touched)
            {
                changed++;
                foreach(var fragment in fragments) Emit(fragment);
            }
            else {triangles.Add(indices[i]);triangles.Add(indices[i+1]);triangles.Add(indices[i+2]);}
        }
        return (clippedVertices, triangles, changed);
        }

        const int blockSize = 16384 * 3;
        int workers = !preview98 && OperatingSystem.IsWindows()
            ? Math.Min(3, RoutePreparation926.Workers) : 1;
        if (workers == 1 || indices.Length <= blockSize)
        {
            var result = ClipRange(0, indices.Length);
            if (!preview98) LogCut(result.Changed);
            if (result.Changed == 0) return (vertices, indices);
            if (result.Vertices.Count == 0) return (vertices, result.Indices.ToArray());
            var combined = new float[checked(vertices.Length + result.Vertices.Count)];
            vertices.CopyTo(combined, 0);
            result.Vertices.CopyTo(combined, vertices.Length);
            return (combined, result.Indices.ToArray());
        }

        int blocks = (indices.Length - 1) / blockSize + 1;
        var ranges = new (List<float> Vertices, List<uint> Indices, int Changed)[blocks];
        Parallel.For(0, blocks, new ParallelOptions
        {
            MaxDegreeOfParallelism = workers,
            CancellationToken = GpuUploadQueue.ColdToken926,
        }, block =>
        {
            int begin = block * blockSize;
            ranges[block] = ClipRange(begin, begin + Math.Min(blockSize, indices.Length - begin));
        });
        int changedTotal = ranges.Sum(range => range.Changed);
        LogCut(changedTotal);
        if (changedTotal == 0) return (vertices, indices);
        int generatedWords = ranges.Sum(range => range.Vertices.Count);
        var output = generatedWords == 0 ? vertices : new float[checked(vertices.Length + generatedWords)];
        if (generatedWords != 0) vertices.CopyTo(output, 0);
        var outputIndices = new uint[ranges.Sum(range => range.Indices.Count)];
        int vertexOffset = vertices.Length, indexOffset = 0;
        uint sourceVertexCount = checked((uint)(vertices.Length / stride));
        // Within each range clipping walks the same input and volume order as
        // the serial pass. Only the newly appended vertex addresses move.
        for (int block = 0; block < ranges.Length; block++)
        {
            var range = ranges[block];
            uint shift = checked((uint)((vertexOffset - vertices.Length) / stride));
            if (range.Vertices.Count != 0) range.Vertices.CopyTo(output, vertexOffset);
            vertexOffset += range.Vertices.Count;
            foreach (uint index in range.Indices)
                outputIndices[indexOffset++] = index < sourceVertexCount ? index : checked(index + shift);
            ranges[block] = default;
        }
        return (output, outputIndices);

        void LogCut(int changed)
            => Console.WriteLine($"terrain openings: {volumes.Count} source tunnel volumes, {changed} ground triangles clipped; roof terrain retained");
    }
}
