#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpenTK.Graphics.OpenGL4;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.Backend20;

/// <summary>Atomic owner-thread replacement of the complete spline render
/// namespace (bent meshes AND original instances), including actual portal and
/// shade assembly. Every current source handle is rebuilt or has a validated
/// separate loaded shape owner. No stale mixed bucket is hidden/retained as an
/// alleged dependent update. Originals are retained only for real editor close.</summary>
public sealed class SurveyorSourcePublication20 : IDisposable
{
    private readonly Scene _scene;
    private readonly int _thread=Environment.CurrentManagedThreadId;
    private readonly List<(Mesh Mesh,SceneMaterial Material)> _originalMeshes;
    private readonly List<SceneryBatch> _originalBatches;
    private List<(Mesh Mesh,SceneMaterial Material)> _active=new();
    private bool _installed,_disposed;
    public string TrkSha256{get;private set;}="";
    public string GndSha256{get;private set;}="";
    public string TerrainSha256{get;private set;}="";
    public SurveyorSourcePublication20(Scene actualScene,byte[] actualSceneRouteTrk,byte[] actualSceneSessionTrk,SurveyorSourcePacket20 initial)
    {
        _scene=actualScene;Context();
        var banks=new SurveyorTrackBanks20(actualSceneRouteTrk,actualSceneSessionTrk);
        if(NativeBytes.Hash(banks.SnapshotCombined())!=initial.TrkSha256||actualScene.Assets.AuthoredRoute?.Sha256!=NativeBytes.Hash(actualSceneRouteTrk))throw new InvalidDataException("Initial spline publication is not the actual imported source generation.");
        _originalMeshes=actualScene.SplineStructureMeshes.ToList();_originalBatches=actualScene.SplineBatches.ToList();
    }
    private void Context()
    {if(_disposed||Environment.CurrentManagedThreadId!=_thread||string.IsNullOrEmpty(GL.GetString(StringName.Version)))throw new InvalidOperationException("Actual owning GL context required for source publication.");}
    public void Publish(SurveyorSourcePacket20 packet,IReadOnlyDictionary<uint,byte> actualLayers,IReadOnlySet<byte> actualVisibleLayers)
    {
        Context();if(packet.Links.Keys.Any(h=>!actualLayers.ContainsKey(h)))throw new InvalidDataException("Current native source handle has no actual layer owner.");
        var produced=packet.Meshes.Where(m=>m.Handle.HasValue).Select(m=>m.Handle!.Value).ToHashSet();
        foreach(var carried in packet.CarriedRenderOwners)
            if(!packet.Links.TryGetValue(carried.Key,out var parent)||carried.Value.Length==0||carried.Value.Any(id=>!parent.Children.Any(c=>c.Link==id)||!produced.Contains(id)&&!packet.ExternallyRendered.Contains(id)))throw new InvalidDataException("Native Rails guide has no actual carried render owner.");
        if(packet.Links.Keys.Any(h=>!packet.HasPointLink97f11(h)&&!packet.ExternallyRendered.Contains(h)&&!produced.Contains(h)&&!packet.CarriedRenderOwners.ContainsKey(h)))throw new InvalidDataException("A current native spline lacks reconstructed geometry and a real external/carried owner.");
        if(packet.Meshes.Any(m=>m.Handle is {} id&&!packet.Links.ContainsKey(id)))throw new InvalidDataException("Foreign native handle in source geometry.");
        if(_installed)
        {if(!_scene.SplineStructureMeshes.SequenceEqual(_active)||_scene.SplineBatches.Count!=0)throw new InvalidOperationException("Another owner changed the actual current spline namespace.");}
        else if(!_scene.SplineStructureMeshes.SequenceEqual(_originalMeshes)||!_scene.SplineBatches.SequenceEqual(_originalBatches))throw new InvalidOperationException("Original spline namespace changed before editor adoption.");
        var stage=new List<(Mesh Mesh,SceneMaterial Material)>();
        bool Visible(uint handle)
        {
            var seen=new HashSet<uint>();
            while(true)
            {
                if(!seen.Add(handle)||!actualVisibleLayers.Contains(actualLayers[handle]))return false;
                var parents=packet.Links.Values.Where(p=>p.Children.Any(c=>c.Link==handle)).ToArray();if(parents.Length==0)return true;
                if(parents.Length!=1)throw new InvalidDataException("Ambiguous actual composite render ownership.");handle=parents[0].Id;
            }
        }
        try
        {
            foreach(var mesh in packet.Meshes)
            {
                if(mesh.Handle is {} id&&!Visible(id))continue;
                if (mesh.Material < 0 || mesh.Material >= _scene.Materials.Count)
                    throw new InvalidDataException("Invalid actual source material ownership.");
                if (mesh.Packed97f11 is { } packed)
                {
                    stage.Add((packed.ShareDeferredWorld97f11(), _scene.Materials[mesh.Material]));
                    continue;
                }
                if (mesh.Indices.Any(i => i >= mesh.Vertices.Length / 8))
                    throw new InvalidDataException("Invalid actual source triangle ownership.");
                if(mesh.Indices.Length==0)continue;
                stage.Add((_scene.Bounds97f10(Mesh.Create(mesh.Vertices,mesh.Indices,8,PrimitiveType.Triangles),mesh.Vertices),_scene.Materials[mesh.Material])); // build97-fix10: bounds for culling
            }
            _scene.SplineStructureMeshes.EnsureCapacity(stage.Count);
            var retired=_active;_scene.SplineStructureMeshes.Clear();_scene.SplineStructureMeshes.AddRange(stage);_scene.SplineBatches.Clear();
            _active=stage;stage=new();_installed=true;TrkSha256=packet.TrkSha256;GndSha256=packet.GndSha256;TerrainSha256=packet.TerrainSha256;
            foreach(var mesh in retired)mesh.Mesh.Dispose();
        }
        finally{foreach(var mesh in stage)mesh.Mesh.Dispose();}
    }
    public void Dispose()
    {
        Context();if(_installed)
        {
            if(!_scene.SplineStructureMeshes.SequenceEqual(_active)||_scene.SplineBatches.Count!=0)throw new InvalidOperationException("Source namespace ownership changed before retirement.");
            _scene.SplineStructureMeshes.EnsureCapacity(_originalMeshes.Count);_scene.SplineBatches.EnsureCapacity(_originalBatches.Count);
            _scene.SplineStructureMeshes.Clear();_scene.SplineStructureMeshes.AddRange(_originalMeshes);_scene.SplineBatches.AddRange(_originalBatches);
            foreach(var mesh in _active)mesh.Mesh.Dispose();_active.Clear();
        }
        _disposed=true;
    }
}
#endif
