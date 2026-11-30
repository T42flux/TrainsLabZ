#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.Linq;
using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.Backend20;
using TrainzLab.Engine.Surveyor.Backend21;
using TrainzLab.Engine.Surveyor.TerrainIntegration;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

/// <summary>Visual fit of the current ordinary rail into the unchanged GND during a held drag.</summary>
internal sealed class SurveyorSplineTerrainPreview98(SurveyorTerrainInputs21 committed, TerrainBoards97f1 committedBoards)
{
    private readonly record struct Cells(int MinX, int MaxX, int MinZ, int MaxZ)
    {
        internal Cells((int MinX, int MaxX, int MinZ, int MaxZ) bounds)
            : this(bounds.MinX, bounds.MaxX, bounds.MinZ, bounds.MaxZ) { }

        internal bool Intersects(Cells other) =>
            MaxX >= other.MinX && MinX <= other.MaxX && MaxZ >= other.MinZ && MinZ <= other.MaxZ;
    }

    private readonly record struct Segment(Vector3 A, Vector3 B, Cells Bounds)
    {
        internal Segment((Vector3 A, Vector3 B) positions)
            : this(positions.A, positions.B, new(RailGroundFit.FitCells98(positions.A,positions.B))) { }
    }

    private readonly Dictionary<uint, Segment[]> _committedRails = committed.RailsByHandle98.ToDictionary(
        pair => pair.Key, pair => ToSegments(pair.Value));
    private readonly Cells[] _sectionCells = committed.Snapshot.Terrain.Sections.Select(section =>
        new Cells(RailGroundFit.FitBoardCells98(section.H*720f,(section.H+1)*720f,
            -(section.V+1)*720f,-section.V*720f))).ToArray();
    private Func<float[],uint[],(float[] Vertices,uint[] Indices)>? _cut;
    private HashSet<int> _dirty = new();
    private Dictionary<int,(float[] Vertices,uint[] Indices)> _displayedCuts = new();
    private TerrainBoards97f1? _displayedBoards;
    private SurveyorSourcePacket20? _displayedSource;
    private string? _displayedTrack;
    internal int RefittedBoards98 { get; private set; }

    private static Segment[] ToSegments((Vector3 A,Vector3 B)[] rows)
        => Array.ConvertAll(rows, static positions => new Segment(positions));

    internal void Publish(Scene scene, SurveyorSourcePacket20 track)
    {
        if (_displayedTrack == track.TrkSha256) return;
        RefittedBoards98 = 0;
        var visible = scene.Boards97f1;
        if (visible is null) return;

        // The stroke keeps GND and external pit owners fixed. Moving a tunnel
        // uses the canonical cut transaction at release.
        if (track.GndSha256 != committed.Source.GndSha256 || track.TerrainSha256 != committed.Source.TerrainSha256 ||
            track.Projection is not { } projection || committed.Source.Projection is not { } priorProjection ||
            !projection.Projection.HasSameHeightBoards98(priorProjection.Projection) ||
            !TryCollect(track,out var rails,out var dirty))
        {
            Restore(scene,visible,track.TrkSha256);
            return;
        }
        if (dirty.Count == 0)
        {
            Restore(scene,visible,track.TrkSha256);
            return;
        }

        var replacements = visible.Boards.ToList();
        var cuts = new Dictionary<int,(float[] Vertices,uint[] Indices)>(dirty.Count);
        foreach (int board in _dirty)
            if (!dirty.Contains(board)) replacements[board] = committedBoards.Boards[board];
        foreach (int board in dirty)
        {
            var localSegments = new List<(Vector3 A,Vector3 B)>();
            foreach (var group in rails)
                foreach (var segment in group)
                    if (segment.Bounds.Intersects(_sectionCells[board])) localSegments.Add((segment.A,segment.B));
            if (BuildBoard(board,localSegments,out var cut) is not { } fitted)
            {
                Restore(scene,visible,track.TrkSha256);
                return;
            }
            cuts.Add(board,cut);
            replacements[board] = fitted;
        }
        PublishBoards(scene, visible, new(replacements), _dirty.Concat(dirty).Distinct());
        _dirty = dirty;
        _displayedCuts = cuts;
        _displayedBoards = scene.Boards97f1;
        _displayedSource = track;
        _displayedTrack = track.TrkSha256;
        RefittedBoards98 = dirty.Count;
    }

    internal SurveyorEditorTerrain.ReopenGeometry97f11? TakeCurrentCommit98(Scene scene,
        SurveyorTerrainInputs21 input, SurveyorTerrainRenderGeometry committedPicking)
    {
        // The displayed cuts were computed from the ordered rails and exact
        // current snapshot. TryCollect rejects changed tunnels and BuildBoard
        // rejects cross-section triangles. Check the live pit cohort as well.
        if (_displayedBoards is not { } boards || _displayedCuts.Count == 0 ||
            !ReferenceEquals(scene.Boards97f1,boards) ||
            !ReferenceEquals(input.Source,_displayedSource) ||
            !ReferenceEquals(input.Snapshot,committed.Snapshot) ||
            !input.Pits.SequenceEqual(committed.Pits,ReferenceEqualityComparer.Instance))
            return null;
        var picking = committedPicking.WithSplineCuts98(_displayedCuts);
        return picking is null ? null : new(input.Key,picking,boards);
    }

    internal void RestoreCommitted(Scene scene)
    {
        if (scene.Boards97f1 is { } visible) Restore(scene,visible,committed.Source.TrkSha256);
    }

    private void Restore(Scene scene, TerrainBoards97f1 visible, string track)
    {
        if (_dirty.Count != 0) PublishBoards(scene,visible,committedBoards,_dirty);
        _dirty.Clear();
        _displayedCuts.Clear();
        _displayedBoards = null;
        _displayedSource = null;
        _displayedTrack = track;
    }

    private bool TryCollect(SurveyorSourcePacket20 track, out List<Segment[]> rails, out HashSet<int> dirty)
    {
        rails = new(_committedRails.Count);
        dirty = new();
        var changed = new List<Segment>();
        var remaining = _committedRails.Count;
        var tunnels = 0;
        foreach (var link in track.Links.Values.OrderBy(link => link.Id))
        {
            var asset = committed.Assets.SplineAssets[link.Kuid];
            if (SurveyorTerrainInputs21.CutsTunnel98(link,asset))
            {
                if (!SurveyorTerrainInputs21.SamePathInputs98(committed.Source,track,link.Id)) return false;
                tunnels++;
            }
            if (!SurveyorTerrainInputs21.FitsRail98(track,link,asset)) continue;
            if (_committedRails.TryGetValue(link.Id,out var basis))
            {
                remaining--;
                if (SurveyorTerrainInputs21.SamePathInputs98(committed.Source,track,link.Id))
                {
                    rails.Add(basis);
                    continue;
                }
                changed.AddRange(basis);
            }
            var next = ToSegments(SurveyorTerrainInputs21.Segments98(SurveyorTerrainInputs21.CurrentPath98(track,link.Id)));
            rails.Add(next);
            changed.AddRange(next);
        }
        if (tunnels != committed.Tunnels.Count) return false;
        if (remaining != 0)
            foreach (var prior in _committedRails)
                if (!track.Links.TryGetValue(prior.Key,out var link) ||
                    !SurveyorTerrainInputs21.FitsRail98(track,link,committed.Assets.SplineAssets[link.Kuid]))
                    changed.AddRange(prior.Value);
        for (int board = 0; board < _sectionCells.Length; board++)
            foreach (var segment in changed)
                if (segment.Bounds.Intersects(_sectionCells[board]))
                {
                    dirty.Add(board);
                    break;
                }
        return true;
    }

    private TerrainBoards97f1.Board? BuildBoard(int board, List<(Vector3 A,Vector3 B)> segments,
        out (float[] Vertices,uint[] Indices) cut)
    {
        cut = default;
        const int stride = TerrainBoards97f1.Stride;
        var snapshot = committed.Snapshot;
        var terrain = snapshot.Terrain;
        var section = terrain.Sections[board];
        // Each fitted or clipped triangle must belong to its source section.
        // If an unusual source crosses board ownership, keep the committed
        // preview until the general release build can partition it.
        if (committedBoards.Boards[board].CrossSectionTriangles98) return null;
        var vertices = snapshot.TerrainGpuVertices.AsSpan(section.VertexStart*stride,section.VertexCount*stride).ToArray();
        float minX = section.H*720f, maxX = (section.H+1)*720f;
        float minZ = -(section.V+1)*720f, maxZ = -section.V*720f;
        for (int i = 0; i < vertices.Length; i += stride)
            if (vertices[i] < minX || vertices[i] > maxX || vertices[i+2] < minZ || vertices[i+2] > maxZ) return null;
        int indexEnd = board + 1 == terrain.Sections.Count ? terrain.Indices.Length : terrain.Sections[board + 1].IndexStart;
        var indices = terrain.Indices.AsSpan(section.IndexStart,indexEnd-section.IndexStart).ToArray();
        for (int i = 0; i < indices.Length; i++)
        {
            uint local = indices[i] - (uint)section.VertexStart;
            if (local >= section.VertexCount) return null;
            indices[i] = local;
        }
        var fit = RailGroundFit.FitSegments21(segments,vertices,indices,stride,preview98:true);
        _cut ??= TerrainOpenings.PrepareSplineCuts98(committed);
        cut = _cut(fit.Vertices,fit.Indices);
        return TerrainBoards97f1.BuildSplinePreviewBoard98(cut.Vertices,cut.Indices,terrain.Sections,
            sector => snapshot.NativeBoards.GetValueOrDefault(sector), board);
    }

    private static void PublishBoards(Scene scene, TerrainBoards97f1 previous, TerrainBoards97f1 next,
        IEnumerable<int> changed)
    {
        // A previously resident board should stay drawable immediately, even
        // when the index layout changes and the renderer's cold upload cap is full.
        var staged = new List<TerrainBoards97f1.Board>();
        try
        {
            foreach (int index in changed)
            {
                var prior = previous.Boards[index];
                var board = next.Boards[index];
                if (!prior.Resident || board.Resident || ReferenceEquals(prior,board) ||
                    prior.Vertices.Length == board.Vertices.Length && prior.Indices.AsSpan().SequenceEqual(board.Indices)) continue;
                next.Upload(board);
                staged.Add(board);
            }
            scene.SetSurveyorPreviewBoards98(next);
        }
        catch
        {
            foreach (var board in staged) next.Release(board);
            throw;
        }
    }
}
#endif
