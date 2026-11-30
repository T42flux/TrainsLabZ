using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class Renderer
{
    // Geometry and material identity are shared by Scene.GetConsistMesh/Materials.
    // Only matrix occurrences are streamed; no geometry/texture copy or new clocks.
    private sealed class VehicleBatch930(Mesh mesh,SceneMaterial material):IDisposable
    {
        internal readonly Mesh Mesh=mesh;
        internal readonly SceneMaterial Material=material;
        internal Matrix4[] Models=new Matrix4[8];
        internal int Count,Buffer,Capacity,SourceCount;
        internal Mesh.PoseView? View;
        internal void Add(Matrix4 model)
        {if(Count==Models.Length)Array.Resize(ref Models,checked(Count*2));Models[Count++]=model;}
        internal bool Upload()
        {
            if(View is not null&&!View.Live)return false;
            if(Buffer==0)Buffer=GL.GenBuffer();
            GL.BindBuffer(BufferTarget.ArrayBuffer,Buffer);
            if(Capacity<Count)
            {Capacity=Models.Length;GL.BufferData(BufferTarget.ArrayBuffer,Capacity*64,IntPtr.Zero,BufferUsageHint.DynamicDraw);}
            View??=Mesh.CreatePoseView(Buffer,0);
            if(View is null)return false;
            GL.BindBuffer(BufferTarget.ArrayBuffer,Buffer);
            GL.BufferSubData(BufferTarget.ArrayBuffer,IntPtr.Zero,Count*64,Models);
            return true;
        }
        public void Dispose(){View?.Dispose();View=null;if(Buffer!=0)GL.DeleteBuffer(Buffer);Buffer=0;}
    }
    private Scene? _vehicleBatchScene930;
    private readonly Dictionary<(Mesh,SceneMaterial),VehicleBatch930> _vehicleBatches930=[];
    private readonly List<VehicleBatch930> _vehicleActiveBatches930=[];
    private readonly bool _vehicleBatchEnabled930=System.Environment.GetEnvironmentVariable("TRAINZLAB_TRAIN_INSTANCING")!="0";
    public int VehicleBatchDraws930 {get;private set;}
    public int VehicleBatchInstances930 {get;private set;}
    public int VehicleDrawCallsSaved930 {get;private set;}
    private void BeginVehicleBatches930(Scene scene)
    {
        if(!ReferenceEquals(scene,_vehicleBatchScene930))
        {DisposeVehicleBatches930();_vehicleBatchScene930=scene;}
        foreach(var batch in _vehicleActiveBatches930){batch.Count=0;batch.SourceCount=0;}
        _vehicleActiveBatches930.Clear();
        VehicleBatchDraws930=VehicleBatchInstances930=VehicleDrawCallsSaved930=0;
    }
    private bool QueueVehicleBatch930(ConsistDraw draw,Matrix4 model,bool source)
    {
        if(!_vehicleBatchEnabled930)return false;
        var key=(draw.Mesh,draw.Material);
        if(!_vehicleBatches930.TryGetValue(key,out var batch))
            _vehicleBatches930[key]=batch=new(draw.Mesh,draw.Material);
        if(batch.Count==0)_vehicleActiveBatches930.Add(batch);
        batch.Add(model);if(source)batch.SourceCount++;return true;
    }
    private void FlushVehicleBatches930(bool debugFlat,ref MaterialSubmission89 submission)
    {
        foreach(var batch in _vehicleActiveBatches930)
        {
            SourceInstanceDrawCalls+=batch.SourceCount;
            ApplyMaterialScoped89(batch.Material,debugFlat,false,ref submission);
            SetBlend(false);GL.DepthMask(true);
            if(batch.Count>1&&batch.Upload())
            {
                MaterialInt89(ref submission,6,"uInstanced",1);
                batch.View!.DrawInstances(batch.Count);Count(batch.Mesh.IndexCount,batch.Count);
                VehicleBatchDraws930++;VehicleBatchInstances930+=batch.Count;VehicleDrawCallsSaved930+=batch.Count-1;
            }
            else
            {
                MaterialInt89(ref submission,6,"uInstanced",0);
                for(int i=0;i<batch.Count;i++)
                {_shader.SetMatrix("uModel",batch.Models[i]);batch.Mesh.Draw();Count(batch.Mesh.IndexCount,1);}
            }
        }
        MaterialInt89(ref submission,6,"uInstanced",0);
    }
    private void DisposeVehicleBatches930()
    {
        foreach(var batch in _vehicleBatches930.Values)batch.Dispose();
        _vehicleBatches930.Clear();_vehicleActiveBatches930.Clear();_vehicleBatchScene930=null;
    }
}

