#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

internal sealed class SurveyorJunctionControlLease28
{
    internal bool Active{get;private set;}=true;
    internal void Retire()=>Active=false;
    internal void RequireMutation(bool actualSessionTransaction)
    {if(!Active||!actualSessionTransaction)throw new InvalidOperationException("Junction control is retired or outside its actual authoring transaction.");}
}
internal sealed record SurveyorJunctionActor27(bool Session,uint Id,uint Knot,uint Handle,bool Forward,byte Layer,Matrix4 Model,NativeJunctionScriptControl Control,string RecordSha256,SurveyorJunctionControlLease28 Lease);
public sealed record SurveyorJunctionView27(uint Id,uint Knot,uint Handle,byte Layer,int Direction);
public sealed record SurveyorJunctionView28(TrainzLab.Engine.Surveyor.SceneIntegration.SurveyorActorKey Key,uint Knot,uint Handle,byte Layer,int Direction,string RecordSha256);

/// <summary>Real additive Scene/GPU owner for newly constructed junctions. Existing
/// converted junction batches remain with their original renderer/owner.</summary>
internal sealed class SurveyorJunctionScene27 : IDisposable
{
    private readonly Scene _scene;private readonly SurveyorJunctionResource27 _resource;
    private readonly int _thread=Environment.CurrentManagedThreadId;private bool _disposed;
    private SceneryBatch[] _active=Array.Empty<SceneryBatch>();
    private readonly SurveyorJunctionRecovery28 _recovery;
    private SurveyorJunctionActor27[] _registered=Array.Empty<SurveyorJunctionActor27>();
    internal SurveyorJunctionScene27(Scene scene,SurveyorJunctionResource27 resource,SurveyorJunctionRecovery28 recovery){_scene=scene;_resource=resource;_recovery=recovery;}
    private void Owner()
    {if(_disposed||Environment.CurrentManagedThreadId!=_thread||string.IsNullOrEmpty(GL.GetString(StringName.Version)))throw new InvalidOperationException("Junction publication requires its actual owning editor GL context.");_resource.RequireActive();}
    internal void Publish(IReadOnlyCollection<SurveyorJunctionActor27> actors,Func<byte,byte> flags,
        AuthoredRouteData route,Func<uint,sbyte> rawBranch)
    {
        Owner();if(_active.Any(b=>!_scene.SceneryBatches.Contains(b)))throw new InvalidOperationException("Another renderer changed the factory-owned junction namespace.");
        var staged=new List<SceneryBatch>();
        try
        {
            int MeshMode(SurveyorJunctionActor27 actor)
            {
                if (NativeJunctionDisplay.TryCode(route, actor.Knot, actor.Handle, actor.Forward,
                        rawBranch(actor.Knot), out int code))
                    return NativeJunctionVisual89.MeshMode(code, _resource.Modes.Count);
                return 1; // Original 0x363014 uses the intermediate mesh for code 3.
            }
            foreach(var group in actors.Where(a=>(flags(a.Layer)&4)==0).GroupBy(MeshMode))
            {
                var piece=_resource.Modes[group.Key];var mesh=piece.Mesh;
                if(!ReferenceEquals(_scene.Assets.Meshes[piece.MeshId],mesh)||mesh.MaterialId<0||mesh.MaterialId>=_scene.Materials.Count)throw new InvalidDataException("Junction mode is not the actual Scene geometry/material owner.");
                var models=group.Select(a=>a.Model).ToArray();var min=new Vector3[models.Length];var max=new Vector3[models.Length];
                for(int i=0;i<models.Length;i++)
                {
                    min[i]=new(float.PositiveInfinity);max[i]=new(float.NegativeInfinity);
                    for(int v=0;v<mesh.Vertices.Length;v+=8){var p=Vector3.TransformPosition(new(mesh.Vertices[v],mesh.Vertices[v+1],mesh.Vertices[v+2]),models[i]);min[i]=Vector3.ComponentMin(min[i],p);max[i]=Vector3.ComponentMax(max[i],p);}
                }
                var gpu=new InstancedMesh(mesh.Vertices,mesh.Indices,8,models.Length);
                try{staged.Add(new(){Mesh=gpu,Material=_scene.Materials[mesh.MaterialId],MeshName=mesh.Name,Models=models,WorldMin=min,WorldMax=max});}catch{gpu.Dispose();throw;}
            }
            var next=_scene.SceneryBatches.Except(_active).Concat(staged).OrderBy(b=>b.Material.Id).ToArray();_scene.SceneryBatches.EnsureCapacity(next.Length);
            var retired=_active;_scene.SceneryBatches.Clear();_scene.SceneryBatches.AddRange(next);_active=staged.ToArray();staged.Clear();
            foreach(var old in _registered)old.Lease.Retire();_registered=actors.ToArray();
            foreach(var batch in retired)batch.Mesh.Dispose();
        }
        finally{foreach(var batch in staged)batch.Mesh.Dispose();}
    }
    public void Dispose()
    {
        if(_disposed)return;Owner();var failures=new List<Exception>();
        foreach(var actor in _registered)actor.Lease.Retire();_registered=Array.Empty<SurveyorJunctionActor27>();
        foreach(var batch in _active)
        {if(!_scene.SceneryBatches.Remove(batch))failures.Add(new InvalidOperationException("Junction GPU owner changed before retirement."));try{batch.Mesh.Dispose();}catch(Exception error){failures.Add(error);}}
        _active=Array.Empty<SceneryBatch>();try{_recovery.Retire();}catch(Exception error){failures.Add(error);}_disposed=true;
        if(failures.Count!=0)throw new AggregateException("Every junction mode/controller retirement was attempted; failures retained.",failures);
    }
}
#endif
