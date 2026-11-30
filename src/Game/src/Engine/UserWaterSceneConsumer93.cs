using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Real renderer publication into the existing Scene water list and
/// draw-distance bounds. Scene's existing Dispose owns the committed meshes.</summary>
public sealed class UserWaterSceneConsumer93
{
    private readonly Scene scene;
    private readonly UserWaterConversion93 plan;
    private readonly int thread;
    private readonly (Mesh Mesh,Vector3 Centre)[] published;
    private readonly (Vector3 Min,Vector3 Max)[] bounds;
    private UserWaterSceneConsumer93(UserWaterConversion93 conversion,Scene actual,(Mesh,Vector3)[] meshes,(Vector3,Vector3)[] actualBounds)
    {plan=conversion;scene=actual;published=meshes;bounds=actualBounds;thread=Environment.CurrentManagedThreadId;}
    internal static UserWaterSceneConsumer93 Adopt(UserWaterConversion93 plan,Scene scene)
    {
        _=plan.RequireStyle(scene);var original=scene.WaterMeshes.ToArray();
        var staged=new List<(Mesh Mesh,Vector3 Centre)>();var bounds=new List<(Vector3 Min,Vector3 Max)>();
        try
        {
            foreach(var group in plan.Cells.GroupBy(c=>(c.BoardH,c.BoardV,Bits:BitConverter.SingleToUInt32Bits(c.Height))))
            {
                var geometry=WaterData.Geometry(group);Vector3 min=new(float.PositiveInfinity),max=new(float.NegativeInfinity);
                for(int i=0;i<geometry.Vertices.Length;i+=8){var p=new Vector3(geometry.Vertices[i],geometry.Vertices[i+1],geometry.Vertices[i+2]);min=Vector3.ComponentMin(min,p);max=Vector3.ComponentMax(max,p);}
                var mesh=Mesh.Create(geometry.Vertices,geometry.Indices,8,PrimitiveType.Triangles);
                staged.Add((mesh,new(group.Average(c=>c.Origin.X)+10,BitConverter.UInt32BitsToSingle(group.Key.Bits),group.Average(c=>c.Origin.Z)-10)));bounds.Add((min,max));
            }
            // All GL allocation, capacity growth and ownership checks precede
            // replacement; no originally visible water is cleared on failure.
            scene.WaterMeshes.EnsureCapacity(staged.Count);scene.WaterBounds927.EnsureCapacity(scene.WaterBounds927.Count+staged.Count);
            if(!scene.WaterMeshes.SequenceEqual(original))throw new InvalidOperationException("Scene water changed during native conversion preparation.");
            var result=new UserWaterSceneConsumer93(plan,scene,staged.ToArray(),bounds.ToArray());
            scene.WaterMeshes.Clear();scene.WaterMeshes.AddRange(staged);
            foreach(var old in original)scene.WaterBounds927.Remove(old.Mesh);
            for(int i=0;i<staged.Count;i++)scene.WaterBounds927[staged[i].Mesh]=bounds[i];
            staged.Clear(); // committed ownership transferred to Scene.Dispose
            foreach(var old in original)old.Mesh.Dispose();
            return result;
        }
        catch{foreach(var row in staged)row.Mesh.Dispose();throw;}
    }
    public void RequireCurrent(Scene actual)
    {
        if(Environment.CurrentManagedThreadId!=thread||!ReferenceEquals(actual,scene)||!scene.WaterMeshes.SequenceEqual(published))throw new InvalidOperationException("Actual water consumer owner/thread/publication changed.");
        _=plan.RequireStyle(actual);
        if(scene.WaterOpacity?.IsGpuResident!=true)throw new InvalidOperationException("Actual native water opacity resource is absent/retired.");
        for(int i=0;i<published.Length;i++)
        {
            if(!published[i].Mesh.IsGpuResident)throw new InvalidOperationException("Native water consumer GPU resources are absent/retired.");
            if(!scene.WaterBounds927.TryGetValue(published[i].Mesh,out var current)||current!=bounds[i])throw new InvalidOperationException("Actual water culling bounds differ from consumed native geometry.");
        }
    }
    public void RequireCurrent()=>RequireCurrent(scene);
}
