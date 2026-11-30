using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.SceneIntegration;

namespace TrainzLab.Engine.Surveyor.ManagedS1;

/// <summary>Owning-context publication into the real Scene's existing instanced
/// renderer (including its normal GPU visibility path). Never construct on loader
/// or component threads. Dispose BEFORE Scene so restored baseline batches have
/// exactly one GPU owner. No replacement shader/texture/visibility shortcut.</summary>
public sealed class SurveyorS1ScenePublisher : IDisposable
{
    private readonly Scene _scene;private readonly SurveyorS1Source _source;
    private readonly Func<byte,byte> _flags;private readonly int _thread=Environment.CurrentManagedThreadId;
    private readonly SceneryBatch[] _baseline;private SceneryBatch[] _published=Array.Empty<SceneryBatch>();
    private readonly HashSet<int> _meshIds;private bool _disposed;
    public long PublishedGeneration {get;private set;}=-1;
    internal SurveyorS1Source Source=>_source;
    internal Func<byte,byte> LayerFlags=>_flags;
    public SurveyorS1ScenePublisher(Scene scene,SurveyorS1Source source,SurveyorSceneBindings originalBindings,Func<byte,byte> actualLayerFlags,byte[]? sceneOriginalObs=null)
    {
        _scene=scene;_source=source;_flags=actualLayerFlags??throw new ArgumentNullException(nameof(actualLayerFlags));Context();
        byte[] original=sceneOriginalObs??source.OriginalBytes();
        if(originalBindings.ObsSha256!=NativeBytes.Hash(original))throw new InvalidDataException("Scene/source original OBS identity mismatch.");
        source.ValidateSceneReference(original);
        var actors=originalBindings.Actors.Where(a=>a.Actor.Asset==SurveyorS1Resource.Hilux&&a.Actor.Tag==0x6d4f424a).ToArray();
        var placements=actors.SelectMany(a=>a.PlacementIndices).ToHashSet();
        _meshIds=source.AdmittedMeshIds.ToHashSet();
        // An empty original scope cannot prove which existing batches may retire.
        if(actors.Length==0||_meshIds.Count!=2)throw new NotSupportedException("S1 publication requires the actual original full Hilux placement scope.");
        foreach(int id in _meshIds)
        {
            var all=scene.Assets.Placements.Select((p,i)=>(p,i)).Where(r=>r.p.MeshId==id).ToArray();
            if(all.Any(r=>!placements.Contains(r.i))||all.Length!=actors.Sum(a=>a.PlacementIndices.Count(i=>scene.Assets.Placements[i].MeshId==id)))throw new InvalidDataException("A mesh is shared with an unowned source placement.");
        }
        var names=_meshIds.Select(id=>scene.Assets.Meshes[id].Name).ToHashSet(StringComparer.Ordinal);
        if(names.Count!=2||scene.NightSceneryBatches.Any(b=>names.Contains(b.MeshName)))throw new InvalidDataException("Ambiguous/night source mesh lifecycle.");
        _baseline=scene.SceneryBatches.Where(b=>names.Contains(b.MeshName)).ToArray();
        if(_baseline.Length!=2||_baseline.Sum(b=>b.Count)!=placements.Count)throw new InvalidDataException("Actual original Scene batch membership is not the source scope.");
        _source.AttachPublisher(this);
        try{Publish();}catch{_source.DetachPublisher(this);throw;}
    }
    private void Context()
    {
        if(Environment.CurrentManagedThreadId!=_thread||_disposed)throw new InvalidOperationException("S1 GPU publication requires its live owning Scene thread.");
        if(string.IsNullOrEmpty(GL.GetString(StringName.Version)))throw new InvalidOperationException("No current owning GL context.");
    }
    public void Publish()
    {
        Context();var data=_source.SceneData;long generation=_source.Generation;if(data.Generation!=generation)throw new InvalidOperationException("Stale S1 CPU scene.");
        var staged=new List<SceneryBatch>();
        try
        {
            foreach(var group in data.Instances.Where(r=>(_flags(r.Layer)&4)==0).GroupBy(r=>r.MeshId))
            {
                if(!_meshIds.Contains(group.Key))throw new InvalidDataException("S1 publication changed its admitted mesh owner.");
                var rows=group.ToArray();var mesh=rows[0].Geometry;
                if(!ReferenceEquals(mesh,_scene.Assets.Meshes[group.Key])||mesh.MaterialId<0||mesh.MaterialId>=_scene.Materials.Count)throw new InvalidDataException("Source resource is not the actual Scene catalog/material.");
                var instanced=new InstancedMesh(mesh.Vertices,mesh.Indices,MeshData.VertexStrideFloats,rows.Length);
                try{staged.Add(new SceneryBatch{Mesh=instanced,Material=_scene.Materials[mesh.MaterialId],MeshName=mesh.Name,Models=rows.Select(r=>r.Model).ToArray(),WorldMin=rows.Select(r=>r.Min).ToArray(),WorldMax=rows.Select(r=>r.Max).ToArray()});}
                catch{instanced.Dispose();throw;}
            }
            if(_source.Generation!=generation||!ReferenceEquals(data,_source.SceneData))throw new InvalidOperationException("S1 source changed during GPU staging.");
            var remove=PublishedGeneration<0?_baseline:_published;
            if(remove.Any(b=>!_scene.SceneryBatches.Contains(b)))throw new InvalidOperationException("Another owner replaced S1 Scene batches.");
            // Prepare whole list before its first write. Render thread cannot draw
            // concurrently; old GPU resources remain retained until after swap.
            var next=_scene.SceneryBatches.Except(remove).Concat(staged).OrderBy(b=>b.Material.Id).ToArray();
            var prepared=staged.ToArray();_scene.SceneryBatches.EnsureCapacity(next.Length);
            _scene.SceneryBatches.Clear();_scene.SceneryBatches.AddRange(next);
            var retired=_published;_published=prepared;staged.Clear();PublishedGeneration=generation;
            _source.ConfirmPublication(this,generation);
            foreach(var batch in retired)batch.Mesh.Dispose();
        }
        finally{foreach(var batch in staged)batch.Mesh.Dispose();}
    }
    public void Dispose()
    {
        Context();if(_published.Any(b=>!_scene.SceneryBatches.Contains(b)))throw new InvalidOperationException("S1 Scene lifecycle changed before retirement.");
        var next=_scene.SceneryBatches.Except(_published).Concat(_baseline).OrderBy(b=>b.Material.Id).ToArray();
        _scene.SceneryBatches.EnsureCapacity(next.Length);
        _scene.SceneryBatches.Clear();_scene.SceneryBatches.AddRange(next);
        foreach(var batch in _published)batch.Mesh.Dispose();_published=Array.Empty<SceneryBatch>();_source.DetachPublisher(this);_disposed=true;
    }
}
