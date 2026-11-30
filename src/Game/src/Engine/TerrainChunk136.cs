using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Consecutive original index ranges; no triangle/vertex reordering.</summary>
public readonly record struct TerrainChunk136(int FirstIndex,int IndexCount,Vector3 Min,Vector3 Max)
{
    public static IReadOnlyList<TerrainChunk136> Build(float[] vertices,uint[] indices,int stride)
    {
        if(stride<3||vertices.Length%stride!=0||indices.Length%3!=0)
            throw new InvalidDataException("Invalid terrain triangle stream.");
        var result=new List<TerrainChunk136>();
        // Bound ranges to1024 triangles. Bounds use actual post-fit/post-tunnel
        // positions, including generated boundary vertices and uneven heights.
        const int range=3072;
        for(int start=0;start<indices.Length;start+=range)
        {
            int count=Math.Min(range,indices.Length-start);
            var min=new Vector3(float.PositiveInfinity);var max=new Vector3(float.NegativeInfinity);
            for(int i=start;i<start+count;i++)
            {
                uint index=indices[i];
                if(index>=vertices.Length/stride)throw new InvalidDataException("Terrain index outside vertex stream.");
                int v=checked((int)index*stride);var p=new Vector3(vertices[v],vertices[v+1],vertices[v+2]);
                if(!float.IsFinite(p.X)||!float.IsFinite(p.Y)||!float.IsFinite(p.Z))throw new InvalidDataException("Nonfinite terrain bounds.");
                min=Vector3.ComponentMin(min,p);max=Vector3.ComponentMax(max,p);
            }
            result.Add(new(start,count,min,max));
        }
        return result;
    }
}
