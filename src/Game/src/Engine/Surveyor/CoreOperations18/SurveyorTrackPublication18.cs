#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpenTK.Graphics.OpenGL4;

namespace TrainzLab.Engine.Surveyor.CoreOperations18;

public sealed record SurveyorTrackRange18(uint Handle,int Material,int FirstIndex,int IndexCount);
public sealed record SurveyorBentSource18(Mesh Mesh,SceneMaterial Material,float[] Vertices,uint[] Indices,IReadOnlyList<SurveyorTrackRange18> Ranges);

/// <summary>Real owning-context replacement of proven native-profile source
/// triangle ranges inside mixed spline/bridge material buckets. Unowned geometry
/// survives exactly; new current meshes use real source profiles and materials.
/// Root records the ranges during original SplineBuilder emission, not afterward
/// by matching a screenshot, vertex position or guessed material bucket order.</summary>
public sealed class SurveyorTrackPublication18 : IDisposable
{
    private readonly int _thread=Environment.CurrentManagedThreadId;
    private readonly Scene _scene;
    private readonly IReadOnlyList<SurveyorBentSource18> _original;
    private readonly HashSet<uint> _initialHandles,_ownedHandles;
    private readonly SurveyorCurrentTrack18 _initial;
    private readonly List<(Mesh Mesh,SceneMaterial Material)> _active=new();
    private bool _installed,_disposed;
    public string TrkSha256 {get;private set;}="";
    public string GndSha256 {get;private set;}="";
    public SurveyorTrackPublication18(Scene scene,IReadOnlyList<SurveyorBentSource18> originalSource,
        IReadOnlySet<uint> originalAllHandles,SurveyorCurrentTrack18 originalNativeGeometry)
    {
        _scene=scene;_original=originalSource;_initialHandles=originalAllHandles.ToHashSet();_initial=originalNativeGeometry;Context();
        _ownedHandles=originalSource.SelectMany(s=>s.Ranges).Select(r=>r.Handle).ToHashSet();
        if(scene.SplineStats.NativeChunkyTrackHandles.Any(h=>!_ownedHandles.Contains(h)))throw new InvalidDataException("Source-native track ranges were not captured by the actual original mesh builder.");
        foreach(var source in originalSource)
        {
            if(!scene.SplineStructureMeshes.Any(p=>ReferenceEquals(p.Mesh,source.Mesh)&&ReferenceEquals(p.Material,source.Material))||source.Vertices.Length%8!=0||source.Indices.Any(i=>i>=source.Vertices.Length/8))throw new InvalidDataException("Track source capture does not own the actual completed Scene mesh.");
            var used=new HashSet<int>();
            foreach(var range in source.Ranges)
            {
                if(!_initialHandles.Contains(range.Handle)||range.Material!=source.Material.Id||range.FirstIndex<0||range.IndexCount<0||range.FirstIndex%3!=0||range.IndexCount%3!=0||(long)range.FirstIndex+range.IndexCount>source.Indices.Length)throw new InvalidDataException("Invalid source-owned native triangle range.");
                for(int i=range.FirstIndex;i<range.FirstIndex+range.IndexCount;i++)if(!used.Add(i))throw new InvalidDataException("Two source handles own the same original triangle index.");
            }
        }
    }
    private void Context()
    {if(_disposed||Environment.CurrentManagedThreadId!=_thread||string.IsNullOrEmpty(GL.GetString(StringName.Version)))throw new InvalidOperationException("Actual current owning GL context required for track publication.");}
    public void Publish(SurveyorCurrentTrack18 current,Func<byte,bool> actualLayerVisible,IReadOnlyDictionary<uint,byte> actualLayers)
    {
        Context();var changed=SurveyorTrackGeometry18.ChangedDependencies(_initial,current);
        if(current.GndSha256!=_initial.GndSha256&&_original.Any(s=>s.Ranges.Sum(r=>r.IndexCount)!=s.Indices.Length))
            throw new NotSupportedException("Current terrain changes require the actual unowned road/bridge terrain-conforming render owner; retained mixed triangles are not a completed dependent update.");
        foreach(uint id in changed)
            if(_initialHandles.Contains(id)&&!_ownedHandles.Contains(id))throw new NotSupportedException("Changed dependent stretch has a different actual render owner: "+id);
        var available=current.Meshes.Select(m=>m.Handle).ToHashSet();
        if(current.CurveWords.Keys.Except(_initialHandles).Any(h=>!available.Contains(h)))throw new InvalidDataException("A new stretch has no actual initialized source-profile mesh.");
        var stage=new List<(Mesh Mesh,SceneMaterial Material)>();
        try
        {
            // Keep every unowned triangle from mixed original material buckets,
            // including bridges/roads. Do not hide the whole bucket to clear rails.
            foreach(var original in _original)
            {
                var removed=new HashSet<int>();foreach(var range in original.Ranges)for(int i=range.FirstIndex;i<range.FirstIndex+range.IndexCount;i++)removed.Add(i);
                uint[] retained=original.Indices.Where((index,i)=>!removed.Contains(i)).ToArray();
                if(retained.Length>0)stage.Add((_scene.Bounds97f10(Mesh.Create(original.Vertices,retained,8,PrimitiveType.Triangles),original.Vertices),original.Material)); // build97-fix10
            }
            foreach(var packet in current.Meshes.Where(p=>_ownedHandles.Contains(p.Handle)||!_initialHandles.Contains(p.Handle)))
            {
                if(!actualLayers.TryGetValue(packet.Handle,out byte layer))throw new InvalidDataException("Actual track layer binding is missing.");if(!actualLayerVisible(layer))continue;
                if(packet.Material<0||packet.Material>=_scene.Materials.Count)throw new InvalidDataException("Track material is not the actual Scene catalog material.");
                stage.Add((_scene.Bounds97f10(Mesh.Create(packet.Vertices,packet.Indices,8,PrimitiveType.Triangles),packet.Vertices),_scene.Materials[packet.Material])); // build97-fix10
            }
            var remove=_installed?_active.ToArray():_original.Select(p=>(p.Mesh,p.Material)).ToArray();
            if(remove.Any(p=>!_scene.SplineStructureMeshes.Contains(p)))throw new InvalidOperationException("Track mesh publication lost its actual previous owner.");
            var next=_scene.SplineStructureMeshes.Except(remove).Concat(stage).ToArray();var prepared=stage.ToArray();_scene.SplineStructureMeshes.EnsureCapacity(next.Length);
            _scene.SplineStructureMeshes.Clear();_scene.SplineStructureMeshes.AddRange(next);var retired=_active.ToArray();_active.Clear();_active.AddRange(prepared);stage.Clear();_installed=true;TrkSha256=current.TrkSha256;GndSha256=current.GndSha256;
            foreach(var pair in retired)pair.Mesh.Dispose();
        }
        finally{foreach(var pair in stage)pair.Mesh.Dispose();}
    }
    public void Dispose()
    {
        Context();if(_installed)
        {
            if(_active.Any(p=>!_scene.SplineStructureMeshes.Contains(p)))throw new InvalidOperationException("Actual track resources changed before retirement.");
            var next=_scene.SplineStructureMeshes.Except(_active).Concat(_original.Select(p=>(p.Mesh,p.Material))).ToArray();_scene.SplineStructureMeshes.EnsureCapacity(next.Length);
            _scene.SplineStructureMeshes.Clear();_scene.SplineStructureMeshes.AddRange(next);foreach(var pair in _active)pair.Mesh.Dispose();_active.Clear();
        }
        _disposed=true;
    }
}
#endif
