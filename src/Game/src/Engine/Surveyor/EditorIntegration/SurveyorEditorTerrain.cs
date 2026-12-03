#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.Linq;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Backend20;
using TrainzLab.Engine.Surveyor.Backend21;
using TrainzLab.Engine.Surveyor.TerrainIntegration;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

// REPLACEMENT proposal for the existing EditorIntegration/SurveyorEditorTerrain.cs,
// not a second class to include alongside it. Session owns its lifetime directly.
internal sealed class SurveyorEditorTerrain : IDisposable
{
    private readonly int _thread=Environment.CurrentManagedThreadId;
    private readonly Scene _scene;private readonly SurveyorTerrainScene _source;
    private readonly Mesh _original;private readonly (Mesh Mesh,Vector3 Centre)[] _originalWater;
    private readonly IReadOnlyList<TerrainChunk136> _originalChunks;
    private readonly TerrainBoards97f1? _originalBoards97f1;
    private Mesh? _published;private (Mesh Mesh,Vector3 Centre)[] _water=Array.Empty<(Mesh,Vector3)>();
    private SurveyorTerrainInputs21? _bound;
    private SurveyorTerrainInputs21? _publishedWaterInput98;

    private bool HasIdenticalLiveWater98(SurveyorTerrainInputs21 next)
    {
        if (_publishedWaterInput98 is not { } prior || _scene.WaterMeshes.Count != _water.Length ||
            !SameWaterInputs08(prior,next)) return false;
        for (int i = 0; i < _water.Length; i++)
        {
            var live = _scene.WaterMeshes[i];
            if (!ReferenceEquals(live.Mesh,_water[i].Mesh) || !SameFitPoint08(live.Centre,_water[i].Centre))
                return false;
        }
        return true;
    }
    private long _boundRevision;
    private bool _disposed;
    internal string PublishedHash{get;private set;}="";
    internal SurveyorTerrainKey21? PublishedKey21{get;private set;}
    internal SurveyorEditorTerrain(Scene scene,SurveyorTerrainScene source)
    {_scene=scene;_source=source;_original=scene.TerrainMesh;_originalChunks=scene.TerrainChunks136;_originalBoards97f1=scene.Boards97f1;_originalWater=scene.WaterMeshes.ToArray();source.RequireActualRenderedSurface();}
    private void Owner(){if(_disposed||Environment.CurrentManagedThreadId!=_thread)throw new InvalidOperationException("Actual live terrain owner thread required.");}
    private SurveyorSourcePacket20? _boundPacket97f11;
    private SurveyorTerrainRenderGeometry? _publishedGeometry97f11;
    private TerrainBoards97f1? _committedBoards98;
    private SurveyorTerrainSnapshot? _previewSnapshot98;
    private ReopenGeometry97f11? _waterOnlyLand08;
    private SurveyorSplineTerrainPreview98? _splinePreview98;
    internal int CommittedSplinePreviewBoards98 { get; private set; }

    internal void PreviewRailFit98(SurveyorSourcePacket20 track)
    {
        Owner();
        if (_bound is not { } bound || _committedBoards98 is not { } committed)
            return;
        _splinePreview98 ??= new(bound,committed);
        _splinePreview98.Publish(_scene,track);
    }

    // Preserve the fitted/cut topology during drag. Only the authoritative
    // release transaction refits rail and republishes constraints and picking.
    internal void PreviewHeights98()
    {
        Owner();
        if (_committedBoards98 is not { } basis || _bound is not { } bound ||
            _scene.Boards97f1 is not { } visible || ReferenceEquals(_previewSnapshot98, _source.Current))
            return;
        var preview = visible.WithSurveyorHeights98(basis, bound.Snapshot.NativeBoards,
            (_previewSnapshot98 ?? bound.Snapshot).NativeBoards, _source.Current.NativeBoards);
        if (!ReferenceEquals(visible, preview))
            _scene.SetSurveyorPreviewBoards98(preview);
        _previewSnapshot98 = _source.Current;
    }

    private static bool SameFitPoint08(Vector3 a, Vector3 b) =>
        BitConverter.SingleToInt32Bits(a.X) == BitConverter.SingleToInt32Bits(b.X) &&
        BitConverter.SingleToInt32Bits(a.Y) == BitConverter.SingleToInt32Bits(b.Y) &&
        BitConverter.SingleToInt32Bits(a.Z) == BitConverter.SingleToInt32Bits(b.Z);

    private static bool SameWaterInputs08(SurveyorTerrainInputs21 before, SurveyorTerrainInputs21 after)
    {
        if (before.Snapshot.Water.Count != after.Snapshot.Water.Count) return false;
        for (int n = 0; n < before.Snapshot.Water.Count; n++)
        {
            var a=before.Snapshot.Water[n];
            var b=after.Snapshot.Water[n];
            if (a.SectorX!=b.SectorX || a.SectorY!=b.SectorY || a.HeightBits!=b.HeightBits ||
                !SameFitPoint08(a.Centre,b.Centre) ||
                !System.Runtime.InteropServices.MemoryMarshal.AsBytes(a.Vertices.AsSpan()).SequenceEqual(
                    System.Runtime.InteropServices.MemoryMarshal.AsBytes(b.Vertices.AsSpan())) ||
                !a.Indices.AsSpan().SequenceEqual(b.Indices)) return false;
        }
        return true;
    }

    private static bool SameFitInputs97f11(SurveyorTerrainInputs21 before, SurveyorTerrainInputs21 after)
    {
        if (before.Key.CpuTerrainSha256 != after.Key.CpuTerrainSha256 ||
            before.RailSegments.Count != after.RailSegments.Count ||
            before.Tunnels.Count != after.Tunnels.Count ||
            before.Pits.Count != after.Pits.Count ||
            !before.RotaryCuts98.SequenceEqual(after.RotaryCuts98)) return false;
        for (int n = 0; n < before.RailSegments.Count; n++)
        {
            var a = before.RailSegments[n];
            var b = after.RailSegments[n];
            if (!SameFitPoint08(a.A, b.A) || !SameFitPoint08(a.B, b.B)) return false;
        }
        for (int n = 0; n < before.Tunnels.Count; n++)
        {
            var a = before.Tunnels[n];
            var b = after.Tunnels[n];
            if (a.Kuid != b.Kuid || a.Points.Count != b.Points.Count) return false;
            for (int p = 0; p < a.Points.Count; p++)
                if (!SameFitPoint08(a.Points[p], b.Points[p])) return false;
        }
        for (int n = 0; n < before.Pits.Count; n++)
            if (!ReferenceEquals(before.Pits[n], after.Pits[n])) return false;
        return true;
    }
    internal void BindSource21(SurveyorSourcePacket20 actualCurrent, IReadOnlyList<LocalRotaryTurntable98.Cut> rotaryCuts)
    {
        Owner();
        if (ReferenceEquals(_boundPacket97f11, actualCurrent) && _boundRevision == _source.Revision &&
            _bound is { } prior && ReferenceEquals(prior.Snapshot, _source.Current) &&
            prior.RotaryCuts98.SequenceEqual(rotaryCuts))
        {
            _splinePreview98?.RestoreCommitted(_scene);
            _splinePreview98 = null;
            return;
        }
        var basis = _bound;
        // The scene advances this revision whenever it publishes replacement CPU terrain.
        var editorBasis = basis is not null && _boundRevision == _source.Revision &&
            ReferenceEquals(basis.Snapshot,_source.Current) && PublishedKey21 == basis.Key &&
            _source.ActualRenderKey21 == basis.Key
            ? basis : null;
        var input=new SurveyorTerrainInputs21(_scene.Assets,actualCurrent,_source.Current,
            _scene.Turntables.Tables.Where(t => t.Record.CompoundOwner98 is null ||
                !t.Record.AuthoredGridOpening98).Select(t=>t.Record).ToArray(),editorBasis,rotaryCuts);
        if (Environment.GetEnvironmentVariable("TRAINZLAB_TRACE_SURVEYOR_SPLINE98") == "1")
            Console.WriteLine($"Surveyor fit input reuse: CPU snapshot {input.ReusedCpuSnapshot98}, {input.ReusedPaths98} native paths");
        bool reuseLand = basis is not null && _publishedGeometry97f11 is not null && _committedBoards98 is not null &&
            PublishedKey21 == basis.Key && _source.ActualRenderKey21 == basis.Key && _published is not null &&
            ReferenceEquals(_scene.TerrainMesh,_published) && SameFitInputs97f11(basis,input);
        bool reuseAll = reuseLand && SameWaterInputs08(basis!, input);
        _waterOnlyLand08 = reuseLand && !reuseAll
            ? new(input.Key, _publishedGeometry97f11!, _committedBoards98!) : null;
        if (!reuseLand && _publishedGeometry97f11 is { } priorPicking &&
            _splinePreview98?.TakeCurrentCommit98(_scene,input,priorPicking) is { } latest)
        {
            _waterOnlyLand08 = latest;
            CommittedSplinePreviewBoards98 += _splinePreview98.RefittedBoards98;
        }
        _splinePreview98 = null;
        _source.RequireRenderedKey21(input.Key);_bound=input;_boundRevision=_source.Revision;_boundPacket97f11=actualCurrent;
        if (reuseAll)
        {
            // The two terrain kernels consume the same snapshot, rail
            // segments, tunnel paths and pit records. An isolated new track
            // knot changes the TRK key without changing those inputs.
            _source.AttachActualRenderedSurface21(input.Key, _publishedGeometry97f11!);
            if (_committedBoards98 is { } committed && !ReferenceEquals(_scene.Boards97f1,committed))
                _scene.SetSurveyorPreviewBoards98(committed);
            _previewSnapshot98 = null;
            PublishedKey21 = input.Key;
            PublishedHash = input.Key.GndSha256;
        }
    }
    internal sealed record ReopenGeometry97f11(SurveyorTerrainKey21 Key, SurveyorTerrainRenderGeometry Geometry,
        TerrainBoards97f1 Boards);

    internal RosworthEditorTerrain97f11? CaptureDriver97f11()
    {
        Owner();
        if (!IsCurrent || _bound is not { } input || _scene.Boards97f1 is not { } boards) return null;
        input.AssertUnchanged();
        return new(input, boards);
    }

    internal ReopenGeometry97f11? CaptureReopen97f11()
    {
        Owner();
        return IsCurrent && PublishedKey21 is { } key && _publishedGeometry97f11 is { } geometry && _scene.Boards97f1 is { } boards
            ? new(key, geometry, boards) : null;
    }

    internal bool IsCurrent=>!_disposed&&_bound is {} input&&_boundRevision==_source.Revision&&ReferenceEquals(input.Snapshot,_source.Current)&&PublishedKey21==input.Key&&_source.ActualRenderKey21==input.Key&&PublishedHash==_source.Current.CurrentGndSha256&&_published is not null&&ReferenceEquals(_scene.TerrainMesh,_published);
    internal Update? Prepare()
    {Owner();if(_bound is null||_boundRevision!=_source.Revision||!ReferenceEquals(_bound.Snapshot,_source.Current))throw new InvalidOperationException("Bind actual current TRK/GND/CPU terrain before GPU preparation.");if(IsCurrent)return null;return new(this,_bound,_source.Revision);}
    internal sealed class Update : IDisposable
    {
        private readonly SurveyorEditorTerrain _owner;private readonly SurveyorTerrainInputs21 _input;private readonly long _revision;
        private readonly SurveyorOwnedResources21 _staged=new();
        private Mesh? _terrain;private TerrainBoards97f1? _boards97f1;private readonly List<(Mesh Mesh,Vector3 Centre)> _water=new();
        private readonly SurveyorTerrainRenderGeometry _geometry;
        private readonly bool _reuseWater98;
        private bool _done;
        internal Update(SurveyorEditorTerrain owner,SurveyorTerrainInputs21 input,long revision)
        {
            _owner=owner;_input=input;_revision=revision;input.AssertUnchanged();var snapshot=input.Snapshot;
            if (owner._waterOnlyLand08 is { } reused && reused.Key == input.Key)
            {
                _geometry = reused.Geometry;
                _boards97f1 = reused.Boards;
            }
            else if (owner._scene.ReopenTerrain97f11 is { } saved && saved.Key == input.Key)
            {
                _geometry = saved.Geometry;
                _boards97f1 = saved.Boards;
            }
            else
            {
                bool trace = Environment.GetEnvironmentVariable("TRAINZLAB_TRACE_SURVEYOR_SPLINE98") == "1";
                (float[] Vertices, uint[] Indices) fit;
                using (trace ? new LoadTiming("Surveyor committed terrain rail fit") : null)
                    // This owner validates the native/CPU keys before the
                    // synchronous kernels and again at commit.
                    fit = RailGroundFit.FitSegments21(input.RailSegments, snapshot.TerrainGpuVertices, snapshot.Terrain.Indices, 12);
                (float[] Vertices, uint[] Indices) cut;
                using (trace ? new LoadTiming("Surveyor committed terrain openings") : null)
                    cut = TerrainOpenings.CutBoundSurveyor98(input, fit.Vertices, fit.Indices, 12);
                // Draw and pick the same final fit/cut triangles.
                using (trace ? new LoadTiming("Surveyor committed terrain picking geometry") : null)
                    _geometry = new(snapshot, cut.Vertices, cut.Indices, 12, takeOwnership: true);
                using (trace ? new LoadTiming("Surveyor committed terrain board partition") : null)
                    _boards97f1 = TerrainBoards97f1.Build(cut.Vertices, cut.Indices, snapshot.Terrain.Sections,
                        sector => snapshot.NativeBoards.GetValueOrDefault(sector));
            }
            try
            {
                _terrain = _staged.Own(TerrainBoards97f1.CreateToken());
                _reuseWater98 = owner.HasIdenticalLiveWater98(input);
                if (!_reuseWater98)
                {
                    foreach (var packet in snapshot.Water)
                        _water.Add((_staged.Own(Mesh.Create(packet.Vertices,packet.Indices,8,PrimitiveType.Triangles)),packet.Centre));
                    owner._scene.WaterMeshes.EnsureCapacity(_water.Count);
                }
            }
            catch(Exception error){_staged.Abort(error);throw;}
        }
        internal void Commit()
        {
            _owner.Owner();_input.AssertUnchanged();
            if(_done||_terrain is null||_owner._source.Revision!=_revision||!ReferenceEquals(_owner._bound,_input)||!ReferenceEquals(_owner._source.Current,_input.Snapshot))throw new InvalidOperationException("Stale current-source terrain GPU publication.");
            if(!ReferenceEquals(_owner._scene.TerrainMesh,_owner._published??_owner._original))throw new InvalidOperationException("Another owner replaced editor terrain.");
            if (_reuseWater98 && !_owner.HasIdenticalLiveWater98(_input))
                throw new InvalidOperationException("Current Surveyor water ownership changed before terrain commit.");
            var oldTerrain=_owner._published;
            var oldWater=_owner._water;
            var nextWater=_reuseWater98 ? oldWater : _water.ToArray();
            _owner._scene.SetSurveyorBoards97f1(_terrain,_boards97f1!,nextWater);
            _owner._source.AttachActualRenderedSurface21(_input.Key,_geometry);
            _owner._published=_terrain;_owner._water=nextWater;_owner.PublishedHash=_input.Key.GndSha256;_owner.PublishedKey21=_input.Key;
            _owner._publishedGeometry97f11 = _geometry;
            _owner._publishedWaterInput98 = _input;
            _owner._committedBoards98 = _owner._scene.Boards97f1;
            _owner._previewSnapshot98 = null;
            _terrain=null;_water.Clear();_done=true;_staged.TransferAll();
            using var retired=new SurveyorOwnedResources21();
            if (oldTerrain is not null) retired.Own(oldTerrain);
            if (!_reuseWater98)
                foreach (var water in oldWater) retired.Own(water.Mesh);
        }
        public void Dispose()
        {if(_done)return;try{_staged.Dispose();}finally{_done=true;_terrain=null;_water.Clear();}}
    }
    public void Dispose()
    {
        if(_disposed)return;Owner();
        try
        {
            if(_published is not null&&!ReferenceEquals(_scene.TerrainMesh,_published))throw new InvalidOperationException("Editor terrain ownership changed before retirement.");
            if(_originalBoards97f1 is not null)_scene.SetSurveyorBoards97f1(_original,_originalBoards97f1,_originalWater);else _scene.SetSurveyorTerrain17(_original,_originalWater,_originalChunks);
            using var retired=new SurveyorOwnedResources21();if(_published is not null)retired.Own(_published);foreach(var row in _water)retired.Own(row.Mesh);
            _published=null;_water=Array.Empty<(Mesh,Vector3)>();PublishedHash="";PublishedKey21=null;_publishedGeometry97f11=null;
            _publishedWaterInput98=null;
        }
        finally{_disposed=true;}
    }
}
#endif
