using OpenTK.Mathematics;
namespace TrainzLab.Engine;
public static partial class RailGroundFit
{
    private sealed class FitVertex98(int stride)
    {
        internal readonly float[] Source = new float[stride];
        internal readonly float[] Fitted = new float[stride];
        internal bool FittedReady;
    }

    internal static (int MinX,int MaxX,int MinZ,int MaxZ) FitCells98(Vector3 a, Vector3 b)
        => (FitCell98(MathF.Min(a.X,b.X)-Outer), FitCell98(MathF.Max(a.X,b.X)+Outer),
            FitCell98(MathF.Min(a.Z,b.Z)-Outer), FitCell98(MathF.Max(a.Z,b.Z)+Outer));

    private static int FitCell98(float position) => (int)MathF.Floor(position / Cell);
    private const float FitNormalStep98 = .05f;

    internal static (int MinX,int MaxX,int MinZ,int MaxZ) FitBoardCells98(float minX, float maxX, float minZ, float maxZ)
        => (FitCell98(minX-FitNormalStep98), FitCell98(maxX+FitNormalStep98),
            FitCell98(minZ-FitNormalStep98), FitCell98(maxZ+FitNormalStep98));

    internal static (float[] Vertices,uint[] Indices) FitSegments21(IReadOnlyList<(Vector3 A,Vector3 B)> segments,
        float[] vertices,uint[] indices,int stride,bool preview98 = false)
    {
        if(segments.Count==0)return (vertices,indices);
        var grid = new Dictionary<(int,int), (List<int> Segments, float MinimumFloor)>();
        var prepared = new (Vector3 A, Vector3 B, Vector2 Direction, float LengthSquared)[segments.Count];
        for (int index=0; index<segments.Count; index++)
        {
            var (a,b)=segments[index];
            Vector2 direction=new(b.X-a.X,b.Z-a.Z);
            prepared[index]=(a,b,direction,direction.LengthSquared);
            float floor = MathF.Min(a.Y,b.Y)-.08f;
            var (minX,maxX,minZ,maxZ) = FitCells98(a,b);
            for (int x=minX; x<=maxX; x++)
                for (int z=minZ; z<=maxZ; z++)
                {
                    var key=(x,z);
                    if (!grid.TryGetValue(key,out var cell)) cell=(new List<int>(),float.PositiveInfinity);
                    cell.Segments.Add(index);
                    cell.MinimumFloor=MathF.Min(cell.MinimumFloor,floor);
                    grid[key]=cell;
                }
        }
        float Height(float x,float sourceY,float z,float cutCap)
        {
            float y=sourceY;
            if(!grid.TryGetValue(((int)MathF.Floor(x/Cell),(int)MathF.Floor(z/Cell)),out var cell))return y;
            foreach(int index in cell.Segments)
            {
                var (a,b,d,lengthSquared)=prepared[index];
                float t=lengthSquared>1e-9f ? Math.Clamp(Vector2.Dot(new Vector2(x-a.X,z-a.Z),d)/lengthSquared,0,1) : 0;
                Vector3 p=Vector3.Lerp(a,b,t);float dist=new Vector2(x-p.X,z-p.Z).Length;
                float floor=p.Y-.08f;
                // cutCap is the containing source triangle's own highest vertex
                // above the rail floor: enough to clear any interpolated vertex
                // of that triangle, never a global deep-cut allowance.
                if(dist>=Outer||sourceY<=floor||sourceY-floor>cutCap)continue;
                float blend=Math.Clamp((Outer-dist)/(Outer-Inner),0,1); blend=blend*blend*(3-2*blend);
                y=MathF.Min(y,sourceY+(floor-sourceY)*blend);
            }
            return y;
        }
        void Adjust(float[] v,float cutCap)
        {
            float sourceY=v[1],y=Height(v[0],sourceY,v[2],cutCap);
            Vector3 n=new(v[3],v[4],v[5]);
            if(n.LengthSquared<1e-12f)n=Vector3.UnitY;
            if(y<sourceY-1e-6f && MathF.Abs(n.Y)>.01f)
            {
                // Preserve the source's smooth shading, adjusting only the
                // normal's slope for the shallow cut. Flat per-face normals
                // would make every refined terrain triangle visibly distinct.
                const float d=FitNormalStep98;
                float sx=-n.X/n.Y,sz=-n.Z/n.Y;
                float Correction(float x,float sy,float z)=>Height(x,sy,z,cutCap)-sy;
                float dx=(Correction(v[0]+d,sourceY+sx*d,v[2])-Correction(v[0]-d,sourceY-sx*d,v[2]))/(2*d);
                float dz=(Correction(v[0],sourceY+sz*d,v[2]+d)-Correction(v[0],sourceY-sz*d,v[2]-d))/(2*d);
                n=new Vector3(-sx-dx,1,-sz-dz);
            }
            n=Vector3.Normalize(n);v[1]=y;v[3]=n.X;v[4]=n.Y;v[5]=n.Z;
        }
        // fix4: identical arithmetic and output order without the throwaway arrays: triangle vertices are read in
        // place for the proximity test and copied only for refined faces, into reused buffers; subdivision midpoints
        // use one buffer set per depth (a depth's set stays intact while its children run); leaf vertices are
        // adjusted in a scratch copy instead of a clone. The previous version allocated per terrain triangle.
        (List<float> V,List<uint> I,int Changed) Process(int begin,int end)
        {
        var ra = new FitVertex98(stride);
        var rb = new FitVertex98(stride);
        var rc = new FitVertex98(stride);
        var mids = new FitVertex98[4][];
        for (int depth = 0; depth < mids.Length; depth++)
            mids[depth] = [new(stride), new(stride), new(stride)];
        void ReadInto(uint index, FitVertex98 into)
        {
            Array.Copy(vertices, checked((int)index * stride), into.Source, 0, stride);
            into.FittedReady = false;
        }
        void MidInto(FitVertex98 a, FitVertex98 b, FitVertex98 into)
        {
            for (int j = 0; j < stride; j++) into.Source[j] = (a.Source[j] + b.Source[j]) * .5f;
            into.FittedReady = false;
        }
        float Span(FitVertex98 a, FitVertex98 b) =>
            new Vector2(a.Source[0] - b.Source[0], a.Source[2] - b.Source[2]).LengthSquared;
        var output=new List<float>();var triangles=new List<uint>(end-begin);int changed=0;
        void Leaf(FitVertex98 vertex, float cutCap)
        {
            // Siblings share these source vertices and use the same face cap.
            // Cache the fitted words for this source generation while emitting
            // each leaf in its original order with its own indices.
            if (!vertex.FittedReady)
            {
                Array.Copy(vertex.Source, vertex.Fitted, stride);
                Adjust(vertex.Fitted, cutCap);
                vertex.FittedReady = true;
            }
            output.AddRange(vertex.Fitted);
        }
        void Emit(FitVertex98 a, FitVertex98 b, FitVertex98 c, int depth, float cutCap)
        {
            if(depth<4 && MathF.Max(Span(a,b),MathF.Max(Span(b,c),Span(c,a)))>4f)
            {
                var m=mids[depth];var ab=m[0];var bc=m[1];var ca=m[2];MidInto(a,b,ab);MidInto(b,c,bc);MidInto(c,a,ca);
                Emit(a,ab,ca,depth+1,cutCap);Emit(ab,b,bc,depth+1,cutCap);Emit(ca,bc,c,depth+1,cutCap);Emit(ab,bc,ca,depth+1,cutCap);return;
            }
            uint first=(uint)(vertices.Length/stride+output.Count/stride);
            Leaf(a,cutCap);Leaf(b,cutCap);Leaf(c,cutCap);
            triangles.Add(first);triangles.Add(first+1);triangles.Add(first+2);
        }
        for(int i=begin;i<end;i+=3)
        {
            int va=checked((int)indices[i]*stride),vb=checked((int)indices[i+1]*stride),vc=checked((int)indices[i+2]*stride);
            float ax=vertices[va],az=vertices[va+2],bx=vertices[vb],bz=vertices[vb+2],cx=vertices[vc],cz=vertices[vc+2];
            bool near=false;
            float minFloor=float.PositiveInfinity;
            int minX=(int)MathF.Floor(MathF.Min(ax,MathF.Min(bx,cx))/Cell);
            int maxX=(int)MathF.Floor(MathF.Max(ax,MathF.Max(bx,cx))/Cell);
            int minZ=(int)MathF.Floor(MathF.Min(az,MathF.Min(bz,cz))/Cell);
            int maxZ=(int)MathF.Floor(MathF.Max(az,MathF.Max(bz,cz))/Cell);
            for(int x=minX;x<=maxX;x++)
                for(int z=minZ;z<=maxZ;z++)
                    if(grid.TryGetValue((x,z),out var cell))
                    {
                        near=true;
                        minFloor=MathF.Min(minFloor,cell.MinimumFloor);
                    }
            if(near)
            {
                ReadInto(indices[i],ra);ReadInto(indices[i+1],rb);ReadInto(indices[i+2],rc);
                float triCap=MathF.Max(ra.Source[1],MathF.Max(rb.Source[1],rc.Source[1]))-minFloor;
                Emit(ra,rb,rc,0,triCap);
                changed++;
            }
            else {triangles.Add(indices[i]);triangles.Add(indices[i+1]);triangles.Add(indices[i+2]);}
        }
            return(output,triangles,changed);
        }
        const int block=8192*3;int count=(indices.Length+block-1)/block;
        var results=new (List<float> V,List<uint> I,int Changed)[count];
        if (preview98)
            for (int i=0;i<count;i++) results[i]=Process(i*block,Math.Min(indices.Length,(i+1)*block));
        else
            System.Threading.Tasks.Parallel.For(0,count,new ParallelOptions{MaxDegreeOfParallelism=RoutePreparation926.Workers,CancellationToken=GpuUploadQueue.ColdToken926},i=>
            {GpuUploadQueue.CheckColdCancellation922();results[i]=Process(i*block,Math.Min(indices.Length,(i+1)*block));});
        int floatCount=vertices.Length,indexCount=0;
        foreach(var result in results){floatCount=checked(floatCount+result.V.Count);indexCount=checked(indexCount+result.I.Count);}
        // Allocate the published arrays once. Keeping every worker result, a
        // growing List backing array AND ToArray copies doubled the cold peak.
        var output=new float[floatCount];var triangles=new uint[indexCount];vertices.CopyTo(output,0);
        int written=vertices.Length,indicesWritten=0,changed=0;
        uint original=(uint)(vertices.Length/stride);
        for(int row=0;row<results.Length;row++)
        {
            var result=results[row];uint shift=(uint)((written-vertices.Length)/stride);
            result.V.CopyTo(output,written);written+=result.V.Count;
            foreach(uint index in result.I)triangles[indicesWritten++]=index>=original?index+shift:index;
            changed+=result.Changed;
            results[row]=default;
        }
        if (!preview98) Console.WriteLine($"rail ground fit: {segments.Count} source-authorised segments, {changed} terrain faces refined within source triangle envelopes; rails unchanged");
        return (output,triangles);
    }
}
