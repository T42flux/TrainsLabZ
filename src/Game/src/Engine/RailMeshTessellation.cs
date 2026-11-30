using System.Runtime.CompilerServices;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Split long rail faces before bending. A source face with only
/// its module endpoints otherwise stays a straight chord on a curved path.</summary>
public static class RailMeshTessellation
{
    public sealed record Geometry(float[] Vertices, uint[] Indices);
    private static readonly ConditionalWeakTable<MeshData, Geometry> Cache = new();
    public static Geometry Get(MeshData mesh) => Cache.GetValue(mesh, Build);
    private static Geometry Build(MeshData mesh)
    {
        const float step = .5f;
        int stride = MeshData.VertexStrideFloats;
        var vertices = new List<float>(); var indices = new List<uint>();
        float[] Read(uint i) => mesh.Vertices.AsSpan(checked((int)i*stride),stride).ToArray();
        List<float[]> Clip(List<float[]> p,float z,bool above)
        {
            var output = new List<float[]>();
            for(int i=0;i<p.Count;i++)
            {
                var a=p[i]; var b=p[(i+1)%p.Count];
                bool ai=above ? a[2]>=z : a[2]<=z, bi=above ? b[2]>=z : b[2]<=z;
                if(ai) output.Add(a);
                if(ai!=bi)
                {
                    float t=(z-a[2])/(b[2]-a[2]); var v=new float[stride];
                    for(int j=0;j<stride;j++) v[j]=a[j]+t*(b[j]-a[j]);
                    v[2]=z; output.Add(v);
                }
            }
            return output;
        }
        void Emit(List<float[]> p)
        {
            if(p.Count<3)return;
            uint first=(uint)(vertices.Count/stride);
            foreach(var v in p)vertices.AddRange(v);
            for(uint k=1;k+1<p.Count;k++){indices.Add(first);indices.Add(first+k);indices.Add(first+k+1);}
        }
        for(int i=0;i<mesh.Indices.Length;i+=3)
        {
            var p=new List<float[]> {Read(mesh.Indices[i]),Read(mesh.Indices[i+1]),Read(mesh.Indices[i+2])};
            float lo=p.Min(v=>v[2]), hi=p.Max(v=>v[2]);
            if(hi-lo<=step){Emit(p);continue;}
            for(float z=MathF.Floor(lo/step)*step;z<hi;z+=step)
                Emit(Clip(Clip(p,z,true),z+step,false));
        }
        return new(vertices.ToArray(),indices.ToArray());
    }
}
