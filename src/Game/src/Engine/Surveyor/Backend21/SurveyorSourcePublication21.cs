#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpenTK.Graphics.OpenGL4;
using TrainzLab.Engine.Surveyor.Native;

using TrainzLab.Engine.Surveyor.Backend20;
namespace TrainzLab.Engine.Surveyor.Backend21;

/// <summary>Atomic owner-thread replacement of the complete spline render
/// namespace (bent meshes AND original instances), including actual portal and
/// shade assembly. Every current source handle is rebuilt or has a validated
/// separate loaded shape owner. No stale mixed bucket is hidden/retained as an
/// alleged dependent update. Originals are retained only for real editor close.</summary>
public sealed partial class SurveyorSourcePublication21 : IDisposable
{
    private readonly Scene _scene;
    private readonly int _thread=Environment.CurrentManagedThreadId;
    private readonly List<(Mesh Mesh,SceneMaterial Material)> _originalMeshes;
    private readonly List<SceneryBatch> _originalBatches;
    private List<(Mesh Mesh,SceneMaterial Material)> _active=new();
    private ExternalSplineLodModule98[][]? _visibleExternalLods98;
    private bool _installed,_disposed;
    private sealed record CellBatch98(List<SurveyorSourceMesh20> Sources, Mesh Mesh);
    private Dictionary<SplineMerge97f10.CellKey, CellBatch98> _mergedCells98 = new();
    private Dictionary<SurveyorSourceMesh20, Mesh> _packedSources98 = new(ReferenceEqualityComparer.Instance);
    private int[]? _packedSlots98;
    private Dictionary<uint,(int Start,int Count)>? _packedHandleSlots98;
    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<SurveyorSourceMesh20, CellLocation98> _cellLocations98 = new();
    private sealed record CellLocation98(SplineMerge97f10.CellKey Key);
    private SurveyorSourcePacket20? _publishedPacket;
    private Dictionary<uint, byte>? _publishedLayers;
    private HashSet<byte>? _publishedVisibility;
    internal int MeshPublications97f11 { get; private set; }
    internal int ResidentSplineReplacements98 { get; private set; }
    public string TrkSha256{get;private set;}="";
    public string GndSha256{get;private set;}="";
    public string TerrainSha256{get;private set;}="";
    public SurveyorPublicationIdentity21 InitialIdentity{get;}
    public SurveyorSourcePublication21(Scene actualScene,byte[] actualSceneOriginalRouteTrk,byte[] desiredCurrentRouteTrk,byte[] desiredCurrentSessionTrk,SurveyorSourcePacket20 initial)
    {
        _scene=actualScene;Context();
        InitialIdentity=SurveyorPublicationIdentity21.Validate(actualScene.Assets,actualSceneOriginalRouteTrk,desiredCurrentRouteTrk,desiredCurrentSessionTrk,initial);
        // Capture the namespace that ACTUALLY exists in this original converted
        // Scene. It is not asserted to already represent the modified bundle.
        _originalMeshes=actualScene.SplineStructureMeshes.ToList();_originalBatches=actualScene.SplineBatches.ToList();
    }
    private void Context()
    {if(_disposed||Environment.CurrentManagedThreadId!=_thread||string.IsNullOrEmpty(GL.GetString(StringName.Version)))throw new InvalidOperationException("Actual owning GL context required for source publication.");}
    public void Publish(SurveyorSourcePacket20 packet,IReadOnlyDictionary<uint,byte> actualLayers,IReadOnlySet<byte> actualVisibleLayers)
    {
        Context();
        if (_publishedPacket is { } previous && ReferenceEquals(packet.Meshes, previous.Meshes) &&
            ReferenceEquals(packet.ExternalLodModules98, previous.ExternalLodModules98) &&
            _publishedLayers is { } previousLayers && _publishedVisibility!.SetEquals(actualVisibleLayers) &&
            previousLayers.Count == actualLayers.Count &&
            actualLayers.All(pair => previousLayers.TryGetValue(pair.Key, out byte layer) && layer == pair.Value))
        {
            _publishedPacket = packet;
            TrkSha256 = packet.TrkSha256;
            GndSha256 = packet.GndSha256;
            TerrainSha256 = packet.TerrainSha256;
            return;
        }
        if(packet.Links.Keys.Any(h=>!actualLayers.ContainsKey(h)))throw new InvalidDataException("Current native source handle has no actual layer owner.");
        var produced=packet.Meshes.Where(m=>m.Handle.HasValue).Select(m=>m.Handle!.Value).ToHashSet();
        foreach(var carried in packet.CarriedRenderOwners)
            if(!packet.Links.TryGetValue(carried.Key,out var parent)||carried.Value.Length==0||carried.Value.Any(id=>!parent.Children.Any(c=>c.Link==id)||!produced.Contains(id)&&!packet.HasSeparateMesh98(id)))throw new InvalidDataException("Native Rails guide has no actual carried render owner.");
        if(packet.Links.Keys.Any(h=>!packet.HasPointLink97f11(h)&&!packet.HasSeparateMesh98(h)&&!produced.Contains(h)&&!packet.CarriedRenderOwners.ContainsKey(h)))throw new InvalidDataException("A current native spline lacks reconstructed geometry and a real external/carried owner.");
        if(packet.Meshes.Any(m=>m.Handle is {} id&&!packet.Links.ContainsKey(id)))throw new InvalidDataException("Foreign native handle in source geometry.");
        if(_installed)
        {if(!_scene.SplineStructureMeshes.SequenceEqual(_active)||_scene.SplineBatches.Count!=0)throw new InvalidOperationException("Another owner changed the actual current spline namespace.");}
        else if(!_scene.SplineStructureMeshes.SequenceEqual(_originalMeshes)||!_scene.SplineBatches.SequenceEqual(_originalBatches))throw new InvalidOperationException("Original spline namespace changed before editor adoption.");
        var stage=new List<(Mesh Mesh,SceneMaterial Material)>();using var stagedOwners=new SurveyorOwnedResources21();
        var parentsOf97f10=new Dictionary<uint,List<uint>>(); // build97-fix10: one pass instead of a scan per mesh
        foreach(var p in packet.Links.Values)foreach(var c in p.Children)
        {if(!parentsOf97f10.TryGetValue(c.Link,out var l))parentsOf97f10[c.Link]=l=new List<uint>();if(!l.Contains(p.Id))l.Add(p.Id);}
        var visibility = new Dictionary<uint,bool>(packet.Links.Count);
        bool Visible(uint handle)
        {
            if (visibility.TryGetValue(handle, out bool result)) return result;
            result = ResolveVisibility(handle);
            visibility.Add(handle, result);
            return result;
        }
        bool ResolveVisibility(uint handle)
        {
            if (!actualVisibleLayers.Contains(actualLayers[handle])) return false;
            if (!parentsOf97f10.ContainsKey(handle)) return true;
            var seen=new HashSet<uint>();
            while(true)
            {
                if(!seen.Add(handle)||!actualVisibleLayers.Contains(actualLayers[handle]))return false;
                if(!parentsOf97f10.TryGetValue(handle,out var parents)||parents.Count==0)return true;
                if(parents.Count!=1)throw new InvalidDataException("Ambiguous actual composite render ownership.");handle=parents[0];
            }
        }
        try
        {
            var cells = new Dictionary<SplineMerge97f10.CellKey, List<SurveyorSourceMesh20>>();
            var cellOrder = new List<SplineMerge97f10.CellKey>();
            var mergedCells = new Dictionary<SplineMerge97f10.CellKey, CellBatch98>();
            var packedSources = new Dictionary<SurveyorSourceMesh20, Mesh>(ReferenceEqualityComparer.Instance);
            HashSet<uint>? residentPackedHandles = null;
            int residentReplacements = 0;
            bool indexPacked = _scene.Assets.MapId == NativeRouteContent111.Rosworth;
            var packedSlots = indexPacked ? new int[packet.Meshes.Count] : null;
            var handleSlots = indexPacked ? new Dictionary<uint,(int Start,int Count)>() : null;
            int packedCount = 0;
            for (int sourceSlot = 0; sourceSlot < packet.Meshes.Count; sourceSlot++)
            {
                var mesh = packet.Meshes[sourceSlot];
                if(mesh.Handle is {} id&&!Visible(id))continue;
                if (mesh.Material < 0 || mesh.Material >= _scene.Materials.Count)
                    throw new InvalidDataException("Invalid actual source material ownership.");
                if (mesh.Packed97f11 is { } packed)
                {
                    if (!packedSources.TryGetValue(mesh, out var gpu))
                    {
                        if (!_packedSources98.TryGetValue(mesh, out gpu))
                        {
                            if (mesh.Handle is uint handle)
                            {
                                residentPackedHandles ??= _packedSources98
                                    .Where(pair => pair.Key.Handle.HasValue && pair.Value.Resident927)
                                    .Select(pair => pair.Key.Handle!.Value).ToHashSet();
                                if (residentPackedHandles.Contains(handle))
                                {
                                    gpu = stagedOwners.Own(packed.ShareResidentWorldReplacement98());
                                    residentReplacements++;
                                }
                            }
                            gpu ??= stagedOwners.Own(packed.ShareDeferredWorld97f11());
                        }
                        packedSources.Add(mesh, gpu);
                    }
                    if (packedSlots is not null) packedSlots[sourceSlot] = stage.Count + 1;
                    packedCount++;
                    if (indexPacked && mesh.Handle is uint owner)
                    {
                        if (!handleSlots!.TryGetValue(owner,out var span)) span = (stage.Count,0);
                        if (span.Start + span.Count != stage.Count) indexPacked = false;
                        else handleSlots[owner] = (span.Start,span.Count + 1);
                    }
                    stage.Add((gpu, _scene.Materials[mesh.Material]));
                    continue;
                }
                if (mesh.Indices.Length == 0) continue;
                var key = _cellLocations98.GetValue(mesh, static source =>
                    new(SplineMerge97f10.Key(source.Material, source.Vertices))).Key;
                if (!cells.TryGetValue(key, out var members))
                {
                    cells.Add(key, members = new());
                    cellOrder.Add(key);
                }
                members.Add(mesh);
            }
            foreach (var key in cellOrder)
            {
                var members = cells[key];
                if (!_mergedCells98.TryGetValue(key, out var batch) ||
                    !members.SequenceEqual(batch.Sources, ReferenceEqualityComparer.Instance))
                {
                    foreach (var member in members)
                        if (member.Indices.Any(i => i >= member.Vertices.Length / 8))
                            throw new InvalidDataException("Invalid actual source triangle ownership.");
                    var merged = SplineMerge97f10.MergeCell(members);
                    Mesh gpu;
                    if (_scene.Assets.MapId != NativeRouteContent111.Rosworth)
                        gpu = _scene.Bounds97f10(Mesh.Create(merged.Vertices, merged.Indices, 8, PrimitiveType.Triangles), merged.Vertices);
                    else if (batch?.Mesh.Resident927 == true)
                    {
                        // Do not replace a drawn cell with a pending worker job
                        // every time another held pointer sample changes it.
                        gpu = Mesh.CreateResidentWorldReplacement98(merged.Vertices, merged.Indices);
                        residentReplacements++;
                    }
                    else gpu = Mesh.CreateDeferredWorld922(merged.Vertices, merged.Indices);
                    batch = new(members, stagedOwners.Own(gpu));
                }
                mergedCells.Add(key, batch);
                stage.Add((batch.Mesh, _scene.Materials[key.Material]));
            }
            ExternalSplineLodModule98[][]? visibleLods = null;
            ExternalSplineLodDraw98? stagedLod = _scene.SurveyorExternalSplineLod98;
            if (_scene.ExternalSplineLodDraw is not null)
            {
                visibleLods = packet.ExternalLodModules98 is { } modules
                    ? modules.Where(row => Visible(row.Key)).OrderBy(row => packet.Links[row.Key].RecordOffset)
                        .Select(row => row.Value).ToArray()
                    : Array.Empty<ExternalSplineLodModule98[]>();
                if (_visibleExternalLods98 is null || !_visibleExternalLods98.SequenceEqual(visibleLods))
                    stagedLod = stagedOwners.Own(_scene.CreateExternalSplineLodDraw98(visibleLods.SelectMany(row => row)));
            }
            var retained = new HashSet<Mesh>(stage.Select(entry => entry.Mesh), ReferenceEqualityComparer.Instance);
            _scene.SplineStructureMeshes.EnsureCapacity(stage.Count);
            var retired=_active;_scene.SplineStructureMeshes.Clear();_scene.SplineStructureMeshes.AddRange(stage);_scene.SplineBatches.Clear();
            _active=stage;stage=new();_installed=true;TrkSha256=packet.TrkSha256;GndSha256=packet.GndSha256;TerrainSha256=packet.TerrainSha256;
            _publishedPacket = packet;
            _publishedLayers = new(actualLayers);
            _publishedVisibility = new(actualVisibleLayers);
            MeshPublications97f11++;
            ResidentSplineReplacements98 += residentReplacements;
            _mergedCells98 = mergedCells;
            _packedSources98 = packedSources;
            bool stableSlots = indexPacked && packedCount == packedSources.Count;
            _packedSlots98 = stableSlots ? packedSlots : null;
            _packedHandleSlots98 = stableSlots ? handleSlots : null;
            var retiredLod = _scene.SurveyorExternalSplineLod98;
            _scene.SurveyorExternalSplineLod98 = stagedLod;
            _visibleExternalLods98 = visibleLods;
            stagedOwners.TransferAll();
            using var retiredOwners = new SurveyorOwnedResources21();
            if (retiredLod is not null && !ReferenceEquals(retiredLod, stagedLod)) retiredOwners.Own(retiredLod);
            foreach (var gpu in retired.Select(entry => entry.Mesh).Distinct<Mesh>(ReferenceEqualityComparer.Instance))
                if (!retained.Contains(gpu)) retiredOwners.Own(gpu);
        }
        catch(Exception error){stagedOwners.Abort(error);throw;}
    }
    public void Dispose()
    {
        if(_disposed)return;Context();
        try
        {
            if(_installed)
            {
                if(!_scene.SplineStructureMeshes.SequenceEqual(_active)||_scene.SplineBatches.Count!=0)throw new InvalidOperationException("Source namespace ownership changed before retirement.");
                _scene.SplineStructureMeshes.EnsureCapacity(_originalMeshes.Count);_scene.SplineBatches.EnsureCapacity(_originalBatches.Count);
                _scene.SplineStructureMeshes.Clear();_scene.SplineStructureMeshes.AddRange(_originalMeshes);_scene.SplineBatches.AddRange(_originalBatches);
                using var retired = new SurveyorOwnedResources21();
                if (_scene.SurveyorExternalSplineLod98 is { } externalDraw) retired.Own(externalDraw);
                _scene.SurveyorExternalSplineLod98 = null;
                _visibleExternalLods98 = null;
                foreach (var gpu in _active.Select(entry => entry.Mesh).Distinct<Mesh>(ReferenceEqualityComparer.Instance))
                    retired.Own(gpu);
                _active.Clear();
                _mergedCells98.Clear();
                _packedSources98.Clear();
                _packedSlots98 = null;
                _packedHandleSlots98 = null;
            }
        }
        finally{_disposed=true;}
    }

}
#endif
