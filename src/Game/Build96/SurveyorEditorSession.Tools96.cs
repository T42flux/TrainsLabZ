#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.Linq;
using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.SceneIntegration;
using TrainzLab.Engine.Surveyor.TerrainIntegration;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

/// <summary>build96 session-level operations for the remaining original Surveyor tools. Every edit goes through
/// the existing typed owners (terrain controller, track graph, OBS sources, native trains) and the global history
/// (one undo entry per tool action or per pointer stroke).</summary>
public sealed partial class SurveyorEditorSession
{
    // ---- publication throttling while a terrain stroke is open (plan 4.1) ------------------------------------------
    private readonly System.Diagnostics.Stopwatch _strokePublish96 = System.Diagnostics.Stopwatch.StartNew();
    private bool _strokePublishPending96;
    /// <summary>Desktop 90 ms / phones 160 ms between terrain GPU refreshes while dragging; always refreshed at the end.</summary>
    public static double StrokePublishMilliseconds96 { get; set; } = OperatingSystem.IsAndroid() ? 160 : 90;
    private bool _strokePaintPending98;
    private bool _strokeWaterPublished05;

    private void PublishTerrainStroke96(bool paint,bool water)
    {
        _strokePaintPending98 |= paint;
        bool waitingForInterval = water ? _strokeWaterPublished05 : _strokePublishPending96;
        _strokePublishPending96 = true;
        if (waitingForInterval && _strokePublish96.Elapsed.TotalMilliseconds < StrokePublishMilliseconds96)
            return;
        try
        {
            if (water)
            {
                Publish();
                _strokeWaterPublished05 = true;
                _strokePublishPending96 = _strokePaintPending98 = false;
                return;
            }
            _terrainGpu21!.PreviewHeights98();
            if (_strokePaintPending98)
            {
                _groundPublication18.Publish(_terrain.GroundMaterialSnapshot98, _terrainScene.Current.Terrain);
                _strokePaintPending98 = false;
            }
        }
        catch (Exception error)
        {
            _fault = error;
            _retryPublication = true;
            throw;
        }
        finally { _strokePublish96.Restart(); }
    }
    private void FlushTerrainStroke96()
    {
        if (_strokePublishPending96) Publish();
        _strokePublishPending96 = _strokePaintPending98 = _strokeWaterPublished05 = false;
    }

    /// <summary>Placed-train previews are refreshed once a (track/object) stroke has ended, not from inside it.</summary>
    private void RefreshTrainsAfterStroke96() => RefreshNativeTrainPreviewSafe96();
    private void RefreshNativeTrainPreviewSafe96()
    {
        if (_nativeTrains93 is null || InStroke) return;
        for (int attempt = 0; attempt < 2; attempt++)
        {
            try { RefreshNativeTrainPreviewUi93(); return; }
            catch (Exception error) when (error is InvalidOperationException or System.IO.InvalidDataException or ArgumentException or KeyNotFoundException)
            {
                global::TrainzLab.Engine.DebugLog.Add(global::TrainzLab.Engine.DebugSeverity.Warning, "surveyor96", "Train preview refresh (" + attempt + "): " + error);
                _trainSourceUi93 = null; _trainPublishedUi93 = null; // rebuild the route binding from the current track once
            }
        }
    }

    // ---- terrain ----------------------------------------------------------------------------------------------------
    internal byte[] GroundBytes96 { get { Ready(false); return _terrain.GroundBytes96; } }
    internal SurveyorNativeGround GroundOwner06()
    {
        RequirePointerRead98(idle: false);
        return _terrain.GroundMaterialSnapshot98;
    }
    internal List<SurveyorGndFast96.Board> Boards96() { Ready(false); return SurveyorGndFast96.Read(_terrain.GroundBytes96); }
    internal SurveyorTerrainHit? PickTerrain96(SurveyorWorldRay ray) { RequirePointerRead98(idle: false); return _terrainScene.Pick(ray); }

    /// <summary>One-shot terrain edit = one history entry.</summary>
    internal void TerrainEdit96(string label, byte routeLayer, Func<SurveyorTerrainController, bool> edit)
    {
        Ready(); TerrainPermission(routeLayer);
        try { Change(Domain.Terrain, label, () => edit(_terrain)); }
        finally { _terrainLayer = null; }
    }

    /// <summary>Edit inside the open terrain stroke (BeginTerrainStroke ... EndStroke).</summary>
    internal void TerrainStroke96(Func<SurveyorTerrainController, bool> edit) => TerrainPreview(() => edit(_terrain));
    internal void TerrainWaterStroke05(Func<SurveyorTerrainController, bool> edit)
        => TerrainPreview(() => edit(_terrain),water:true);

    internal void RefreshHeldWaterPreview05()
    {
        if(_strokePublishPending96)PublishTerrainStroke96(paint:false,water:true);
    }

    internal void AddGround96(int x, int y, int sourceX, int sourceY, float height, SurveyorNativeKuid? material, byte routeLayer)
    {
        Ready(); TerrainPermission(routeLayer);
        try
        {
            var candidate = _boards20.AddFlat96(new(_terrain.SnapshotOriginalGround18()), sourceX, sourceY, x, y, height, material);
            Change(Domain.Terrain, "Add ground", () => _terrain.ApplyBoardBytes20(candidate));
        }
        finally { _terrainLayer = null; }
    }

    private byte[]? _minimapBase96;
    private Func<byte[], SurveyorGndFast96.Board, ushort[]>? _renderMinimap98;
    internal void BindMinimapRenderer98(Func<byte[], SurveyorGndFast96.Board, ushort[]> render)
    {
        Thread();
        _renderMinimap98 = render;
        _minimapBase96 ??= _baseline.Ground.Encode();
    }

    internal List<(int X, int Y)> ChangedBoards96()
        => ChangedMinimapBoards98(_terrain.GroundBytes96).Select(board => (board.X, board.Y)).ToList();

    private List<SurveyorGndFast96.Board> ChangedMinimapBoards98(byte[] current)
    {
        if (_minimapBase96 is not { } baseline) return new();
        var before = SurveyorGndFast96.Read(baseline).ToDictionary(board => (board.X, board.Y));
        return SurveyorGndFast96.Read(current).Where(board =>
            !before.TryGetValue((board.X, board.Y), out var old) ||
            !current.AsSpan(board.Start, board.Trailer - board.Start)
                .SequenceEqual(baseline.AsSpan(old.Start, old.Trailer - old.Start))).ToList();
    }

    private sealed record PreparedMinimapTile07(byte[] Pixels, int SectionStart, int SectionLength);
    private sealed record PreparedMinimap98(string SourceHash, byte[] Ground,
        Dictionary<(int X, int Y), PreparedMinimapTile07> Tiles);
    private PreparedMinimap98? _publishedMinimap98;

    private PreparedMinimap98? PrepareMinimaps98(string sourceHash, byte[] current)
    {
        if (_renderMinimap98 is not { } render) return null;
        if (_publishedMinimap98 is { } previous && previous.SourceHash == sourceHash) return previous;
        var tiles = new Dictionary<(int X, int Y), PreparedMinimapTile07>();
        var boards = ChangedMinimapBoards98(current);
        if (boards.Count == 0) return new(sourceHash, current, tiles);
        byte[] output = (byte[])current.Clone();
        foreach (var board in boards)
        {
            ushort[] pixels = render(current, board);
            if (pixels.Length != 64 * 64) throw new InvalidDataException("Minimap tile must be 64x64.");
            for (int i = 0; i < pixels.Length; i++)
                System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(output.AsSpan(board.Trailer + i * 2, 2), pixels[i]);
            tiles.Add((board.X, board.Y), new(SurveyorGndFast96.MinimapRgba(output, board),
                board.Start, board.Trailer - board.Start));
        }
        return new(sourceHash, output, tiles);
    }

    private SurveyorNativeGround? _minimapDisplayGround06;
    private PreparedMinimap98? _minimapDisplayPublication06;
    private (int X, int Y, byte[] Pixels, string Hash)[] _minimapDisplayTiles06 = [];

    internal IReadOnlyList<(int X, int Y, byte[] Pixels, string Hash)> MinimapTiles06()
    {
        var owner = GroundOwner06();
        var publication = _publishedMinimap98;
        if (ReferenceEquals(owner, _minimapDisplayGround06) &&
            ReferenceEquals(publication, _minimapDisplayPublication06))
            return _minimapDisplayTiles06;
        byte[] ground = owner.Encode();
        // Only the display adopts this transient render. Save still takes the
        // authoritative GND edit and commits its independently prepared tiles.
        var display = PrepareMinimaps98(NativeBytes.Hash(ground), ground) ?? publication;
        var boards = owner.Sections;
        var tiles = new (int X, int Y, byte[] Pixels, string Hash)[boards.Count];
        for (int i = 0; i < boards.Count; i++)
        {
            var board = boards[i];
            var pixels = display is not null && display.Tiles.TryGetValue((board.X, board.Y), out var tile) &&
                ground.AsSpan(board.VertexOffset, board.TrailerOffset - board.VertexOffset)
                    .SequenceEqual(display.Ground.AsSpan(tile.SectionStart, tile.SectionLength))
                ? tile.Pixels : SurveyorGndFast96.MinimapRgba06(ground, board.TrailerOffset);
            tiles[i] = (board.X, board.Y, pixels, Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(pixels)));
        }
        _minimapDisplayTiles06 = tiles;
        _minimapDisplayGround06 = owner;
        _minimapDisplayPublication06 = publication;
        return tiles;
    }

    // ---- track / splines (original spline tools) --------------------------------------------------------------------
    internal SurveyorSourcePacketView96 TrackView96()
    {
        Ready(false);
        var source = _routeTrack18.CurrentSource20 ?? throw new InvalidOperationException("Actual current track source is not prepared.");
        return new(source.Points, source.Links);
    }
    private Dictionary<string, SurveyorNativeKuid> SplineGetPalette98(bool rails) => TrackPalette18
        .Where(key => SplineAssetIsTrack98(key) == rails)
        // Keyed like the link records (signed packed user word with the revision, then content), so a versioned
        // style is found and two revisions of one asset no longer collide (Claude, 2 Dec 2026).
        .ToDictionary(key => FormattableString.Invariant($"{unchecked((int)key.PackedUser)}:{key.Content}"), StringComparer.Ordinal);

    internal SurveyorNativeKuid? PickSplinePaletteResource98(SurveyorWorldRay ray, bool rails)
    {
        RequirePointerRead98(idle: true, track: true);
        var palette = SplineGetPalette98(rails);
        var source=CurrentSource20;
        return PickPublishedTrackStretch98(ray,handle=>source.Source?.CompositeParents.ContainsKey(handle)!=true) is { } hit &&
            SplineSpanMatchesScope98(hit,rails) && palette.TryGetValue(source.Links[hit].Kuid, out var picked) ? picked : null;
    }

    internal SurveyorNativeKuid? PickSplineKnotPaletteResource98(uint knot, bool rails)
    {
        RequirePointerRead98(idle: true, track: true);
        var palette = SplineGetPalette98(rails);
        var source = CurrentSource20;
        SurveyorNativeKuid? chosen = null;
        foreach (var port in _routeTrack18.PointPorts20(knot))
        {
            if (source.Source?.CompositeParents.ContainsKey(port.Handle) == true ||
                !source.Links.TryGetValue(port.Handle, out var link) || !HandleVisible20(port.Handle) ||
                !palette.TryGetValue(link.Kuid, out var key)) continue;
            if (chosen is { } prior && prior != key) return null;
            chosen = key;
        }
        return chosen;
    }

    internal uint? PickPropertiesSpline98(SurveyorWorldRay ray, bool track)
    {
        RequirePointerRead98(idle: true, track: true);
        var links = CurrentSource20.Links;
        return PickPublishedTrackStretch98(ray, handle => links.TryGetValue(handle, out var link) &&
            _actualScene18.Assets.SplineAssets.TryGetValue(link.Kuid, out var asset) &&
            (NativeTopologyGraph93.SourceClass93(_actualScene18.Assets, link, asset) == "rail") == track);
    }

    internal bool TrackHandleEditable96(uint handle) { try { AssemblyEditable20(handle); return true; } catch (Exception error) when (error is InvalidOperationException or ArgumentException or KeyNotFoundException) { return false; } }
    internal bool TrackHandleVisible96(uint handle) { try { return HandleVisible20(handle); } catch (Exception error) when (error is InvalidOperationException or System.IO.InvalidDataException) { return false; } }

    /// <summary>One original track/junction transaction (one history entry, one publication) for the spline tools:
    /// raw graph edits, then junction pose sync and automatic junctions exactly like the existing track tools.</summary>
    internal void SplineTransaction96(string label, byte layer, Action edit, params uint[] junctionCandidates)
    {
        Ready(); Destination(layer >= 128, layer);
        AuthorJunctionTrack27(label, edit, junctionCandidates);
    }
    internal TrainzLab.Engine.Surveyor.Backend20.SurveyorTrackGraph20 Graph96 => _routeTrack18;
    internal void CheckStretchEditable96(uint handle)
    {
        RequireUnoccupiedSplineStretch98(handle);
        AssemblyEditable20(handle);
    }
    internal bool TryRemovePlainSplinePoint12(uint point, byte layer)
    {
        Ready();
        var ports = _routeTrack18.PointPorts20(point);
        if (ports.Count != 2 || IsJunctionPoint96(point)) return false;
        uint first = ports[0].Handle, second = ports[1].Handle;
        if (!_routeTrack18.CanSplicePlainSpline12(first, second)) return false;
        var links = _routeTrack18.CurrentSource20!.Links;
        var firstSpan = links[first];
        var secondSpan = links[second];
        // ANG1 0x460f88 and 0x460f9c refuse either span with flag 4.
        if (((firstSpan.Flags | secondSpan.Flags) & 4u) != 0)
            throw new InvalidOperationException("A fixed attachment owns one of these spline spans.");
        uint end = firstSpan.Start == point ? firstSpan.End : firstSpan.Start;
        uint start = secondSpan.Start == point ? secondSpan.End : secondSpan.Start;
        if (start == end) return false;
        PointEditable20(point);
        Destination(layer >= 128, layer);
        CheckStretchEditable96(first);
        CheckStretchEditable96(second);
        var attached = SplineAttachments98(new[] { first, second });
        foreach (var owner in attached)
            Destination(ReferenceEquals(owner.Source, _session), owner.Source.TracksideActor97(owner.Id).Layer);

        var turns = JunctionsForPlainSplice98(first, second);
        uint replacement = uint.MaxValue;
        // ANG1 retires the actors on both spans before it offers the new
        // stretch to each exterior knot's junction factory, start then end.
        AuthorJunctionTrack27("Remove spline knot and attached actors", () =>
        {
            foreach (var owner in attached)
            {
                owner.Source.DeleteTrackside98(owner.Id);
                if (Selection == new SurveyorEditorActor(ReferenceEquals(owner.Source, _session), owner.Id))
                    Selection = null;
            }
            foreach (var (key, handle) in turns)
            {
                Source(key.Session).RetireSplicedJunction98(key.Id, handle);
                if (Selection == new SurveyorEditorActor(key.Session, key.Id)) Selection = null;
            }
            replacement = _routeTrack18.SplicePlainSpline12(point, first, second, layer);
        }, [], null, afterPoseSync: () =>
        {
            if (!_automaticJunctions27 || !(Preferences93?.Values.AutomaticJunctionPlacement ?? true)) return;
            CreateSpliceJunction98(start, replacement, layer, forward: true);
            CreateSpliceJunction98(end, replacement, layer, forward: false);
        });
        return true;
    }

    internal void CheckSplineSplice09(uint drop)
        => RequireNoOrphanTrackside09(_routeTrack18.AssemblyHandles20(drop).ToHashSet());
    internal bool TrackCarriesTrain96(uint handle) => _nativeTrains93?.Trains.Any(t => t.Vehicles.Any(v => v.Coordinate.Edge == (int)handle)) == true;
    internal void CheckPointMovable96(uint point)
    {
        RequireUnoccupiedSplineMove98(point);
        PointEditable20(point);
        RequireStockJunctionRefit98(point);
    }
    internal bool IsJunctionPoint96(uint point) => _routeTrack18.PointPorts20(point).Count >= 3 || _junctionActors27.Values.Any(a => a.Knot == point);
    /// <summary>Move a spline point inside an open track stroke (Adjust spline height drags).</summary>
    private bool _splineMovePublicationPending98;
    private bool _splineTerrainPreviewPending98;
    private static readonly bool TraceSplineDrag98 =
        Environment.GetEnvironmentVariable("TRAINZLAB_TRACE_SURVEYOR_SPLINE98") == "1";

    internal void MovePointInStroke96(uint point, SurveyorNativeCoordinate position)
    {
        if (InHighlandEndpointStroke98) StageHighlandEndpoint98(point, position);
        else MovePointInStrokeCore98(point, position, refreshPlain: true, deferPublication: true);
    }

    internal bool CanCancelSplineRelease98 => _fault is null || _retryPublication;

    internal SurveyorNativeCoordinate SplineDragPointPosition98(uint point)
    {
        RequireReadyOwner98(idle: false);
        return _routeTrack18.PointPosition20(point);
    }

    internal void FlushSplineMovePublication98(bool commitTerrain = false)
    {
        if (!_splineMovePublicationPending98 && !(commitTerrain && _splineTerrainPreviewPending98)) return;
        _splineMovePublicationPending98 = false;
        Publish(splineDragPreview: !commitTerrain && !InHighlandEndpointStroke98);
    }

    private void MovePointInStrokeCore98(uint point, SurveyorNativeCoordinate position, bool refreshPlain,
        bool deferPublication = false)
    {
        // Only the successive native Move samples in this owner-thread frame
        // can see the unflushed geometry. Their previous edit is in _expected.
        if (deferPublication && _splineMovePublicationPending98) RequireReadyOwner98(idle: false);
        else Ready(false);
        if (_strokeDomain != Domain.TrackFactory27 && _strokeDomain != Domain.Track18) throw new InvalidOperationException("No open track stroke.");
        using (TraceSplineDrag98 ? new LoadTiming("Surveyor spline editability") : null)
        {
            PointEditable20(point);
            if (refreshPlain)
            {
                RequireStockJunctionRefit98(point);
                position = ConstrainMovedSplineKnot98(point, position);
            }
            else RequireProtectedJunctionPoint28(point);
            LoadedPosition(position);
        }
        try
        {
            using (TraceSplineDrag98 ? new LoadTiming("Surveyor spline refit and attachments") : null)
                MoveSplineKnotSourceCore98(point, position, refreshPlain);
            using (TraceSplineDrag98 ? new LoadTiming("Surveyor spline junction positions") : null)
                SynchronizeJunctionPoses28();
            using (TraceSplineDrag98 ? new LoadTiming("Surveyor spline history capture") : null)
                Observe(Capture());
        }
        catch (Exception error)
        {
            _splineMovePublicationPending98 = false;
            _fault = error; _retryPublication = false; throw;
        }
        if (deferPublication) _splineMovePublicationPending98 = true;
        else Publish();
    }

    /// <summary>Runs several track edits as ONE history entry.</summary>
    internal void TrackBatch96(string label, byte layer, Action edit)
    {
        Ready();
        if (InStroke) throw new InvalidOperationException("Finish the current editor stroke first.");
        BeginTrackStroke20(layer);
        try { edit(); EndStroke(); }
        catch { if (InStroke && !HasFault) CancelStroke(); throw; }
    }

    internal bool CanCopyStandaloneBridge98(TrainzLab.Assets.AuthoredRouteLink owner,SurveyorNativeKuid key)
    {
        if (BridgeAuthoringPlan97f11(key) is not { } plan ||
            owner.Children.Count != plan.Offsets.Length ||
            owner.Flags != (plan.Flags | (owner.Flags&0x20u))) return false;
        string laneKey = SplineAsset96(key)?.LocalBridge98 is not null
            ? TrainzLab.Assets.LocalBridgeDefinition98.Wire(plan.Carried) : $"{plan.Carried.User}:{plan.Carried.Content}";
        uint legacyFlags = owner.Flags & 0x20u;
        uint authoredFlags = legacyFlags | (plan.Flags & 0x18u);
        var packet = CurrentSource20;
        foreach (var child in owner.Children)
        {
            if (!packet.Links.TryGetValue(child.Link,out var lane) || lane.Kind != "tSkt" ||
                lane.Kuid != laneKey || (lane.Flags != legacyFlags && lane.Flags != authoredFlags) ||
                !HandleVisible20(child.Link) ||
                _routeTrack18.PointPorts20(child.Start).Count != 1 ||
                _routeTrack18.PointPorts20(child.End).Count != 1) return false;
            if (!(lane.Start == child.Start && lane.End == child.End ||
                lane.Start == child.End && lane.End == child.Start)) return false;
        }
        return true;
    }

    internal void RetainPastedElevation98(IReadOnlyList<uint> handles)
        => EditTrack18("Retain copied spline elevation", () => _routeTrack18.SetSplineElevation98(handles, true, []));

    // ---- objects ----------------------------------------------------------------------------------------------------
    internal IReadOnlyList<(SurveyorEditorActor Actor, SurveyorNativeActor Record)> Actors96(bool session)
    {
        Ready(false);
        return Source(session).ActorsForTools04()
            .Select(record=>(new SurveyorEditorActor(session,record.Id),record)).ToArray();
    }
    internal SurveyorNativeCoordinate? WorldOriginMarker98()
    {
        Ready(false);
        var markers = WorldOriginActors98().Take(2).ToArray();
        return markers.Length == 1 ? markers[0].Position : null;
    }

    internal (SurveyorEditorActor Actor,string Name,Vector3 World)[] FindIndustryRows98(bool session)
    {
        Ready(false);
        return Source(session).FindIndustryRows98().Select(item =>
            (new SurveyorEditorActor(session,item.Id), item.Name.Length > 0 ? item.Name : ResourceName96(item.Asset),
                SurveyorSourcePacketView96.World(item.Position))).ToArray();
    }

    internal (SurveyorEditorActor Actor,string Name,Vector3 World,bool Selectable)[] FindTracksideRows98(bool session)
    {
        Ready(false);
        var source=Source(session);
        return source.TracksidePositions97(includeNames:true).Select(item=>
            (new SurveyorEditorActor(session,item.Id),item.Name.Length>0?item.Name:ResourceName96(item.Asset),
                item.World,source.UserTrackside97(item.Id))).ToArray();
    }

    /// <summary>Spline class of a track-palette resource ("rail", "road", "fence", ...).</summary>
    public string SplineClass96(SurveyorNativeKuid key)
    {
        if (SplineAsset96(key) is not { } asset) return "";
        if (asset.LocalBridge98 is { } bridge && bridge.Offsets.Length != 0)
            return _actualScene18.Assets.SplineAssets.GetValueOrDefault(
                TrainzLab.Assets.LocalBridgeDefinition98.Wire(bridge.Carried))?.Class ?? asset.Class;
        if (asset.Class is "bridge" or "road-bridge")
            return asset.CarriedClass97f11 == "rail" || asset.IsTrack97f11 == true ? "rail" : asset.CarriedClass97f11 ?? asset.Class;
        return asset.Class;
    }
    internal string ResourceName96(SurveyorNativeKuid key)
    {
        try { return _resources.Palette.FirstOrDefault(r => r.Key == key)?.Name ?? key.ToString(); }
        catch (Exception error) when (error is InvalidOperationException) { return key.ToString(); }
    }
}

/// <summary>Read-only view of the current track graph for the build96 spline tools.</summary>
internal sealed record SurveyorSourcePacketView96(IReadOnlyDictionary<uint, SurveyorNativeCoordinate> Points, IReadOnlyDictionary<uint, TrainzLab.Assets.AuthoredRouteLink> Links)
{
    internal static Vector3 World(SurveyorNativeCoordinate c) => new((float)(c.SectorX * 720d + c.X), c.Z, -(float)(c.SectorY * 720d + c.Y));
    internal IEnumerable<uint> LinksAt(uint point) => Links.Values.Where(l => l.Start == point || l.End == point).Select(l => l.Id);
}
#endif
