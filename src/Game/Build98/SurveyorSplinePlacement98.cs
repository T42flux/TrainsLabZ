#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Backend20;
using TrainzLab.Engine.Surveyor.Backend21;
using TrainzLab.Engine.Surveyor.EditorIntegration;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.SceneIntegration;

namespace TrainzLab.Engine.Surveyor.EditorIntegration
{
    internal readonly record struct SurveyorSplineDraft98(SurveyorNativeKuid Resource,
        SurveyorNativeCoordinate Start, SurveyorNativeCoordinate End, uint? StartKnot, uint? EndKnot,
        byte StartSide, byte EndSide)
    {
        internal SurveyorNativeCoordinate? HeldFreeEnd98 { get; init; }
        internal byte HeldEndSide98 { get; init; }
        internal byte ActiveLayer98 { get; init; }
        internal uint? SplitStartHost98 { get; init; }
    }

    internal readonly record struct SurveyorSplineDraftInput98(SurveyorNativeKuid Resource,
        SurveyorNativeCoordinate Start, uint? StartKnot, byte StartSide, byte EndSide,
        SurveyorEditorDesktop.SplineHelpers98 Helpers, int Detail, bool FixedHeight, bool Dragging)
    {
        internal uint? SplitStartHost98 { get; init; }
    }

    public sealed partial class SurveyorEditorDesktop
    {
        internal bool ShowsSplineControl98(SurveyorSplineControlPoint93 point, Vector3 eye, SplineHelpers98 helpers)
        {
            var kind = point.Rail ? SplineHelpers98.Track : SplineHelpers98.Objects;
            // ANG1 0x1e7cd0 bounds the helper query 500 m from the eye in each axis.
            return (helpers & kind) != 0 && (!OriginalMode93 || Math.Abs(point.X - eye.X) <= 500 &&
                Math.Abs(point.Y - eye.Y) <= 500 && Math.Abs(point.Z - eye.Z) <= 500);
        }

        private uint? PickPlacementKnot98(Camera? camera, Vector2 pixel, Vector2 viewport)
            => PickSplineEditKnot98(camera, pixel, viewport, 12f);

        private uint? PickSplineEditKnot98(Camera? camera,Vector2 pixel,Vector2 viewport,float radius)
        {
            var scope = SplineToolTrackScope98;
            return PickSplineToolKnot98(camera,pixel,viewport,radius,visibleScope:scope);
        }

        private uint? PickSplineAddKnot98(Camera? camera, Vector2 pixel, Vector2 viewport, SurveyorNativeKuid resource)
        {
            var selected = _editor.SplineAsset96(resource);
            return selected is null ? null : PickSplineToolKnot98(camera, pixel, viewport, 12f,
                point => _editor.CanSnapSpline98(point, selected), directSnap: true);
        }

        private uint? PickSplineToolKnot98(Camera? camera, Vector2 pixel, Vector2 viewport, float fallbackRadius,
            Func<uint,bool>? snapEligible = null, bool? visibleScope = null, bool directSnap = false)
        {
            if (!OriginalMode93 || camera is null || viewport.X <= 0 || viewport.Y <= 0) return null;
            var helpers = VisibleSplineHelpers98;
            if (helpers == SplineHelpers98.None) return null;
            bool Visible(SurveyorSplineControlPoint93 point) =>
                ShowsSplineControl98(point, camera.Position, helpers) &&
                (!directSnap || !point.IsCarried98) &&
                (visibleScope is not bool track || _editor.SplineKnotMatchesScope98(point.Id,track)) &&
                (ProjectUi96 is not { } project || EditorPanelLeft93 <= 0 ||
                    project(new((float)point.X, point.RingHeight98, (float)point.Z)) is { } projected &&
                    projected.X < EditorPanelLeft93 + 40);
            return snapEligible is null
                ? _editor.PickSplineControl98(camera, pixel, viewport, fallbackRadius, Visible)
                : _editor.PickSplineSnapControl98(camera, pixel, viewport, fallbackRadius, Visible, snapEligible);
        }

        private SurveyorNativeCoordinate? PlacementStart98 =>
            _trackStart18 is uint point ? _editor.PublishedPlacementPoint98(point) : _splineDraft98;

        private SurveyorNativeCoordinate? PlacementKnotPosition98(SurveyorWorldRay ray, uint? existing)
        {
            if (existing is uint knot) return _editor.PublishedPlacementPoint98(knot);
            var ground = Ground(ray);
            if (ground is { } point && _editor.Preferences93?.Values.FixedTrackVertexHeight == true &&
                PlacementStart98 is { } start)
                return point with { ZBits = start.ZBits };
            return ground;
        }

        internal SurveyorSplineDraftInput98? PlacementInput98
        {
            get
            {
                if (_modal || Tool != SurveyorEditorTool.TrackAdd || _tool96 is not null ||
                    _trackAsset18 is not { } resource || PlacementStart98 is not { } start) return null;
                return new(resource, start, _trackStart18, _startSide90, _endSide90, VisibleSplineHelpers98,
                    Preferences93.Values.SplineEditingDetail, Preferences93.Values.FixedTrackVertexHeight, TrackDragging97f10)
                {
                    SplitStartHost98 = _splineDraftSplit98 is { } split && split.Revision == _editor.Revision
                        ? split.Placement.Handle : null
                };
            }
        }

        internal SurveyorSplineDraft98? CaptureSplineDraft98(SurveyorSplineDraftInput98 input, SurveyorWorldRay ray,
            Camera camera, Vector2 pixel, Vector2 viewport)
        {
            uint? knot = PickSplineAddKnot98(camera, pixel, viewport, input.Resource);
            if (knot is uint existing && existing == input.StartKnot) return null;
            if (input.StartKnot is uint owner && knot is uint linked && _editor.SplineEndpointsAlreadyConnected98(owner, linked))
                knot = null; // ANG1 clears a directly adjacent Add target before falling back to the terrain point.
            if (PlacementKnotPosition98(ray, knot) is not { } end) return null;
            var start = input.Start;
            var chord = new Vector2((end.SectorX - start.SectorX) * 720f + end.X - start.X,
                (end.SectorY - start.SectorY) * 720f + end.Y - start.Y);
            if (chord.LengthSquared <= 0) return null;
            return new(input.Resource, start, end, input.StartKnot, knot,
                input.StartKnot is uint startId ? OpenEndpointSide97f11(startId, input.StartSide) : input.StartSide,
                knot is uint endId ? OpenEndpointSide97f11(endId, input.EndSide) : input.EndSide)
            {
                // The guide can show a snap target before it owns that
                // knot. Use the free end to refit the already attached start.
                SplitStartHost98 = input.SplitStartHost98,
                HeldEndSide98 = input.EndSide,
                ActiveLayer98 = ActiveLayer,
                HeldFreeEnd98 = (input.StartKnot.HasValue || input.SplitStartHost98.HasValue) && knot.HasValue
                    ? PlacementKnotPosition98(ray, null) : null
            };
        }
    }

    public sealed partial class SurveyorEditorSession
    {
        internal SurveyorNativeCoordinate? PublishedPlacementPoint98(uint id) =>
            _currentTrack18 is { } packet && packet.Points.TryGetValue(id, out var point) ? point : null;

        internal SurveyorDraftMesh98 BuildPlacementDraft98(SurveyorSplineDraft98 draft)
        {
            var asset = SplineAsset96(draft.Resource) ?? throw new InvalidOperationException("The selected spline asset is unavailable.");
            var packet = _routeTrack18.CurrentSource20!;
            var plan = BridgeGuideGeometry97f11.AuthoringPlan(_actualScene18.Assets,asset);
            var tip = draft.EndKnot is null ? draft.End : draft.HeldFreeEnd98;
            SurveyorBridgeDraftFit98? compound = null;
            if (plan is not null && draft.StartKnot is uint start && tip is { } pending && packet.Source is not null)
            {
                var assets = _actualScene18.Assets;
                pending = BridgeGuideGeometry97f11.ConstrainEndpoint98(assets,asset,pending,draft.Start);
                if (pending != draft.Start)
                {
                    var seed = BridgeGuideGeometry97f11.OffsetKnot(draft.Start,new Vector2(.1f,.1f));
                    seed = BridgeGuideGeometry97f11.ConstrainEndpoint98(assets,asset,seed,draft.Start);
                    compound = _routeTrack18.BuildHeldBridgeDraft98(packet,draft with { EndSide = draft.HeldEndSide98 },
                        plan,start,seed,pending,draft.ActiveLayer98);
                }
            }
            else _routeTrack18.ClearHeldBridgeDraft98();
            return _sourceGeometry20.BuildPlacementDraft98(draft,packet,asset,compound);
        }

        internal void ClearHeldBridgeDraft98() => _routeTrack18.ClearHeldBridgeDraft98();

        internal SurveyorPlacementNeighbourWorld98? BuildPlacementNeighbourWorld98(SurveyorDraftMesh98 geometry)
            => _trackPublication18.BuildPlacementNeighbourWorld98(geometry.Meshes);
    }
}

namespace TrainzLab.Engine.Surveyor.Backend20
{
    internal sealed record SurveyorDraftMesh98(NativePortCurveState Guide, IReadOnlyList<SurveyorSourceMesh20> Meshes,
        IReadOnlyList<ExternalSplineLodModule98> ExternalLod);

    public sealed partial class SurveyorSourceGeometry20
    {
        internal float[]? LocalBridgeOffsets98(AuthoredRouteLink link) =>
            _actual.SplineAssets.GetValueOrDefault(link.Kuid)?.LocalBridge98?.Offsets ??
            (_actual.AuthoredRoute?.Links.ContainsKey(link.Id) == true ? null :
                _actual.RouteBridgeConstruction98(link.Kuid)?.Offsets);

        // AuthoredRouteData accepts signed 32-bit identities. These local-only values
        // cannot alias a committed handle or knot.
        private const uint DraftHandle98 = uint.MaxValue - 1, DraftStart98 = uint.MaxValue - 2,
            DraftEnd98 = uint.MaxValue - 3;

        private SurveyorSourcePacket20? _draftProjectionPacket98;
        private NativeTerrainProjection? _draftTerrain98;

        internal SurveyorDraftMesh98 BuildPlacementDraft98(SurveyorSplineDraft98 draft,
            SurveyorSourcePacket20 packet, SplineAssetInfo asset, SurveyorBridgeDraftFit98? compound = null)
        {
            var plan = BridgeGuideGeometry97f11.AuthoringPlan(_actual, asset);
            float? parentHeight = plan is null ? null : asset.LocalBridge98?.Height ??
                _actual.SourceBridgeSpecifications!.Specifications[asset.Kuid].Height;
            var meshes = new List<SurveyorSourceMesh20>();
            var externalLod = new List<ExternalSplineLodModule98>();
            var split = plan is null && asset.Class == "rail" ? PendingPlainSplitBranch98(packet,draft) : null;
            // A snap guide may point to the highlighted target. The source
            // refit above uses the pending span's still unjoined free endpoint.
            var main = (draft.EndKnot is null ? compound?.Guide ?? split?.Guide : null) ??
                PlacementCurve98(packet, draft, plan?.Flags ?? 0, new(parentHeight, null));
            if (compound is not null)
            {
                foreach (var part in compound.Parts)
                {
                    if (!_actual.SplineAssets.TryGetValue(part.Link.Kuid,out var resource)) continue;
                    bool bridge = part.Owner.AssetHeight.HasValue;
                    bool roadDeck = bridge && part.Link.Children.Any(child => compound.Source.Links.TryGetValue(child.Link,out var link) &&
                        _actual.SplineAssets.TryGetValue(link.Kuid,out var childAsset) && childAsset.Class=="road");
                    if (bridge && resource.SourceType.Equals("Rails",StringComparison.OrdinalIgnoreCase) &&
                        part.Link.Children.Any(child => compound.Source.Links.TryGetValue(child.Link,out var link) &&
                            _actual.SplineAssets.TryGetValue(link.Kuid,out var childAsset) && childAsset.Class=="rail" &&
                            resource.CarriedTrackContent is int id && link.Kuid.EndsWith(":" + id,StringComparison.Ordinal))) continue;
                    Emit(part.Curve,draft,resource,part.Owner.AssetHeight,part.Owner.CompositeHeight,roadDeck,
                        part.Installed ? part.Link : null);
                }
                return new(main, meshes, externalLod);
            }
            SplineAssetInfo? carried = null;
            if (plan is { Offsets.Length: > 0 })
                _actual.SplineAssets.TryGetValue(LocalBridgeDefinition98.Wire(plan.Carried), out carried);
            // The production class routes a Rails composite's surface through its carried rail.
            if (!(asset.SourceType.Equals("Rails", StringComparison.OrdinalIgnoreCase) &&
                carried?.Class == "rail" && asset.CarriedTrackContent is int content && (uint)content == plan!.Carried.Content))
                Emit(main, draft, asset, parentHeight, null, carried?.Class == "road");
            if (plan is not null && carried is not null)
            {
                var normal = BridgeGuideGeometry97f11.ChildNormal(draft.Start, draft.End);
                for (int lane = 0; lane < plan.Offsets.Length; lane++)
                {
                    var offset = normal * plan.Offsets[lane];
                    var a = ChildEndpoint(draft.StartKnot, true, draft.Start, offset, lane, plan, asset.Kuid, draft.StartSide);
                    var b = ChildEndpoint(draft.EndKnot, false, draft.End, offset, lane, plan, asset.Kuid, draft.EndSide);
                    var child = new SurveyorSplineDraft98(plan.Carried, a.Position, b.Position, a.Id, b.Id, a.Side, b.Side);
                    var childCurve = PlacementCurve98(packet, child, 0, new(null, parentHeight));
                    Emit(childCurve, child, carried, null, parentHeight, false);
                }
            }
            if (plan is null)
            {
                if (PendingPlainNeighbour98(packet,draft) is { } old &&
                    _actual.SplineAssets.TryGetValue(old.Link.Kuid,out var neighbourAsset))
                    Emit(old.Curve,draft,neighbourAsset,null,null,false,old.Link);
                else if (asset.Class == "rail")
                    foreach (var neighbour in PendingPlainBranchNeighbours98(packet,draft))
                        Emit(neighbour.Curve,draft,_actual.SplineAssets[neighbour.Link.Kuid],null,null,false,neighbour.Link);
            }
            if (split is { } preview)
                foreach (var piece in preview.Neighbours)
                    Emit(piece.Curve,draft,_actual.SplineAssets[piece.Link.Kuid],null,null,false,piece.Link);
            return new(main, meshes, externalLod);

            (uint? Id, SurveyorNativeCoordinate Position, byte Side) ChildEndpoint(uint? parentId, bool atStart,
                SurveyorNativeCoordinate parent, Vector2 offset, int lane, SurveyorBridgePlan97f11 bridge,
                string bridgeKuid, byte fallback)
            {
                var position = BridgeGuideGeometry97f11.OffsetKnot(parent, offset);
                if (parentId is not uint id || packet.Source is not { } source ||
                    !source.Knots.TryGetValue(id, out var parentKnot)) return (null, position, fallback);
                foreach (uint handle in parentKnot.Handles)
                {
                    if (!source.Links.TryGetValue(handle, out var link) || link.Kind != "rBkt") continue;
                    bool fromStart = link.Start == id;
                    if (fromStart != atStart && link.Children.Count == bridge.Offsets.Length &&
                        link.Kuid == bridgeKuid)
                    {
                        var member = link.Children[lane];
                        uint knot = fromStart ? member.Start : member.End;
                        if (source.SerializedLinks98[member.Link].Kuid == carried!.Kuid &&
                            ChildSide(knot) is byte side) return (knot, packet.Points[knot], side);
                    }
                    foreach (var member in link.Children)
                    {
                        uint knot = fromStart ? member.Start : member.End;
                        if (packet.Points[knot] == position && ChildSide(knot) is byte side)
                            return (knot, position, side);
                    }
                }
                return (null, position, fallback);

                byte? ChildSide(uint knot)
                {
                    var point = source.Knots[knot];
                    int ports = 0, sole = -1;
                    for (int n = 0; n < point.Handles.Count; n++)
                        if (point.Handles[n] != uint.MaxValue) { ports++; sole = n; }
                    return ports == 4 ? null : ports == 1 ? (byte)(point.Groups[sole] == 0 ? 1 : 0) : fallback;
                }
            }

            void Emit(NativePortCurveState state, SurveyorSplineDraft98 span, SplineAssetInfo selected,
                float? bridgeHeight, float? compositeHeight, bool roadDeck, AuthoredRouteLink? original = null)
            {
                var curve = state.Curve!;
                if (curve.Length <= 0) return;
                bool bridge = bridgeHeight.HasValue, composite = compositeHeight.HasValue;
                float? height = bridgeHeight ?? compositeHeight;
                var projectionOwner = original is { } retained ? packet.Projection!.Owners[retained.Id] :
                    new NativeProjectionOwner(bridge, composite, height.HasValue,
                    height > 0, height < 0, KnotFlags(span.StartKnot), KnotFlags(span.EndKnot),
                    Elevated(span.StartKnot) || Elevated(span.EndKnot));
                var projection = PlacementTerrain98(packet);
                Vector3 Project(ref uint sector, Vector3 point) => projection.ProjectDraft98(projectionOwner, ref sector, point, out _);
                float Height(Vector3 point)
                {
                    uint sector = state.Sector;
                    return Project(ref sector, point).Z;
                }
                if (_actual.ExternalSplineLod98?.Styles.TryGetValue(selected.Kuid, out var lod) == true)
                {
                    // The committed renderer still owns existing neighbours during a draft.
                    if (original is null)
                        SplineBuilder.EmitExternalRouteLodModules98(lod, _terrain, state, arc =>
                        {
                            uint sector = state.Sector;
                            var local = Project(ref sector, curve.PositionAt(arc));
                            return PlacementWorld98(sector, local);
                        }, externalLod);
                    return;
                }
                var link = original ?? new AuthoredRouteLink(0, 0, 1, 0, bridge ? "rBkt" : "tSkt", selected.Kuid, 0, []);
                if (!bridge && selected.ChunkyTrack is { } profile)
                {
                    var generated = NativeChunkyTrack.Generate(curve, state.TraversalLength,
                        profile.Period, profile.Profile, projectionOwner.PreservesCurve ? null : Height, profile.BumpBallast98);
                    meshes.Add(ChunkySplineSurface98(original?.Id, generated.Rails, generated.Origin, state.Sector, profile.RailMaterialId));
                    meshes.Add(ChunkySplineSurface98(original?.Id, generated.Ballast, generated.Origin, state.Sector, profile.BallastMaterialId));
                    return;
                }
                Vector3 AtArc(float distance)
                {
                    uint sector = state.Sector;
                    var local = Project(ref sector, curve.PositionAt(distance));
                    return PlacementWorld98(sector, local);
                }
                var path = new List<Vector3>();
                int steps = Math.Max(32, checked((int)MathF.Ceiling(curve.Length / 2)));
                if (steps > 1000000) return;
                for (int i = 0; i <= steps; i++)
                {
                    var world = AtArc(curve.Length * i / steps);
                    if (path.Count == 0 || path[^1] != world) path.Add(world);
                }
                if (path.Count < 2) return;
                var view = View(original is null ? null : packet.Source, link, selected, path,
                    original is null ? null : NativeTerrain(packet.TrkSha256));
                bool capStart98 = true, capEnd98 = true;
                if (selected.Class == "other" && packet.Source is { } graph98)
                {
                    bool Open(uint? endpoint, sbyte branch)
                    {
                        if (endpoint is not uint id || !graph98.Knots.TryGetValue(id, out var knot)) return true;
                        // Use the draft's authored slot and side, as PlacementCurve98 does for the live refit.
                        if (span.StartKnot == id || span.EndKnot == id)
                        {
                            var handles = knot.Handles.ToArray();
                            int free = Array.IndexOf(handles, uint.MaxValue);
                            if (free >= 0)
                            {
                                var groups = knot.Groups.ToArray();
                                handles[free] = DraftHandle98;
                                groups[free] = span.StartKnot == id ? span.StartSide : span.EndSide;
                                knot = knot with { Handles = handles, Groups = groups };
                            }
                        }
                        uint current = original?.Id ?? DraftHandle98;
                        return !knot.Handles.Contains(current) ||
                            NativeJunctionController.SelectExit(knot, branch, current) is not uint replacement ||
                            replacement != DraftHandle98 && !graph98.Links.ContainsKey(replacement);
                    }
                    capStart98 = Open(original is null ? span.StartKnot : original.Start, state.PlacementStartBranch98);
                    capEnd98 = Open(original is null ? span.EndKnot : original.End, state.PlacementEndBranch98);
                }
                SplineBuilder.LegacyBentRoadSpan98? exactRoad = selected.FitLegacyBentRoadBody98
                    ? new(curve, state.TraversalLength, AtArc) : null;
                var parts = SplineBuilder.BuildSurveyorSourceWithShades98(view, link, path,
                    projectionOwner.PreservesCurve, roadDeck, null, capStart98: capStart98, capEnd98: capEnd98,
                    exactRoad: exactRoad);
                meshes.AddRange(parts.Select(part => part with { Handle = original?.Id }));
            }

            byte KnotFlags(uint? point) => point is uint id && packet.Projection is { } source
                ? source.KnotFlags.GetValueOrDefault(id) : (byte)0;
            bool Elevated(uint? point) => point is uint id && packet.Source is { } source &&
                source.Knots[id].Handles.Any(h => source.Links.TryGetValue(h, out var link) && (link.Flags & 16) != 0);
        }

        private NativeTerrainProjection PlacementTerrain98(SurveyorSourcePacket20 packet)
        {
            if (packet.Projection is { } scene) return scene.Projection;
            if (!ReferenceEquals(_draftProjectionPacket98, packet))
            {
                var emptyRouteTerrain = NativeTerrain(packet.TrkSha256);
                _draftTerrain98 = new(emptyRouteTerrain.Grids.ToDictionary(row => row.Key, row => row.Value.Board),
                    new Dictionary<uint, NativeProjectionOwner>());
                _draftProjectionPacket98 = packet;
            }
            return _draftTerrain98!;
        }

        internal static Vector3 PlacementWorld98(uint sector, Vector3 local) =>
            new(local.X + (short)sector * 720f, local.Z, -(local.Y + (short)(sector >> 16) * 720f));

        private static SurveyorSourceMesh20 ChunkySplineSurface98(uint? handle, NativeChunkyTrack.Surface surface,
            Vector3 origin, uint sector, int material)
        {
            var vertices = (float[])surface.Vertices.Clone();
            for (int i = 0; i < vertices.Length; i += 8)
            {
                var world = PlacementWorld98(sector, new Vector3(vertices[i], vertices[i+1], vertices[i+2]) + origin);
                vertices[i] = world.X;
                vertices[i+1] = world.Y;
                vertices[i+2] = world.Z;
                (vertices[i+4], vertices[i+5]) = (vertices[i+5], -vertices[i+4]);
            }
            return new(handle, material, vertices, (uint[])surface.Indices.Clone()) { Tangents98 = surface.WorldTangents98() };
        }

        private NativePortCurveState PlacementCurve98(SurveyorSourcePacket20 packet, SurveyorSplineDraft98 draft,
            uint flags, NativeBridgePortOwner bridge)
        {
            var startId = draft.StartKnot ?? DraftStart98;
            var endId = draft.EndKnot ?? DraftEnd98;
            var links = new Dictionary<uint, NativePortLink>
            {
                [DraftHandle98] = new(DraftHandle98, startId, endId, new(flags, HasComposite: bridge.CompositeHeight.HasValue))
            };
            var knots = new Dictionary<uint, NativePortKnot>();
            var bridges = new Dictionary<uint, NativeBridgePortOwner> { [DraftHandle98] = bridge };
            knots[startId] = End(draft.Start, draft.StartSide, startId);
            knots[endId] = End(draft.End, draft.EndSide, endId);
            var catalog = new NativePortCurveCatalog(links, knots, bridges, _preferred.Where(links.ContainsKey).ToHashSet());
            catalog.SeedPlacementNeighbours98(packet.NativeCurves, links.Keys, DraftHandle98);
            return catalog.Build(DraftHandle98);

            NativePortKnot End(SurveyorNativeCoordinate point, byte side, uint id)
            {
                var local = new NativeSectorPoint((uint)(ushort)point.SectorX | (uint)(ushort)point.SectorY << 16,
                    new(point.X, point.Y, point.Z));
                var source = packet.Source;
                var existing = source?.Knots.GetValueOrDefault(id);
                var handles = existing?.Handles.ToArray() ?? Enumerable.Repeat(uint.MaxValue, 4).ToArray();
                var groups = existing?.Groups.ToArray() ?? new byte[4];
                int free = Array.IndexOf(handles, uint.MaxValue);
                if (free < 0) throw new InvalidOperationException("Original knot already has four ports.");
                handles[free] = DraftHandle98;
                groups[free] = side;
                sbyte branch = existing?.SelectedBranch ?? 0;
                if (existing is not null && source is not null)
                    foreach (uint handle in existing.Handles)
                    {
                        if (!source.Links.TryGetValue(handle, out var link)) continue;
                        bool composite = source.CompositeParents.TryGetValue(handle, out uint parent);
                        links[handle] = new(handle, link.Start, link.End,
                            new(link.Flags, ResourceLoaded: packet.ExternallyRendered.Contains(handle), HasComposite: composite));
                        bool fromStart = link.Start == id;
                        uint far = fromStart ? link.End : link.Start;
                        knots[far] = source.Knots[far];
                        if (packet.NativeCurves.TryGetValue(handle, out var state))
                            branch = fromStart ? state.PlacementStartBranch98 : state.PlacementEndBranch98;
                        bridges[handle] = new(BridgeHeight(link), composite ? BridgeHeight(source.Links[parent]) : null);
                    }
                return new(id, local, handles, groups, branch);
            }

            float? BridgeHeight(AuthoredRouteLink link) => link.Kind == "rBkt" &&
                _actual.SourceBridgeSpecifications is { } specifications &&
                specifications.Specifications.TryGetValue(link.Kuid, out var definition) ? definition.Height : null;
        }
    }
}

namespace TrainzLab.Engine
{
    public sealed partial class TrainzLabWindow
    {
        private readonly List<(Mesh Mesh, int Material)> _placementMeshes98 = new();
        private SurveyorSplineDraft98? _placementDraft98;
        private SurveyorDraftMesh98? _placementGeometry98;
        private (Vector2 Pixel, Matrix4 View, Matrix4 Projection, Vector2 Viewport, long Revision,
            SurveyorSplineDraftInput98 Input, byte Layer) _placementPick98;
        private SurveyorSplineDraft98? _placementPickResult98;
        private long _placementGeometryRevision98 = -1;
        private bool _placementDraftVisible98;
        private SurveyorPlacementNeighbourWorld98? _placementNeighbourWorld98;
        private ExternalSplineLodDraw98? _placementExternalLod98;

        private void ClearSurveyorPlacementPiece97f11()
        {
            _surveyorEditor90?.ClearHeldBridgeDraft98();
            foreach (var item in _placementMeshes98) item.Mesh.Dispose();
            _placementMeshes98.Clear();
            _placementDraft98 = null;
            _placementGeometry98 = null;
            _placementGeometryRevision98 = -1;
            _placementDraftVisible98 = false;
            _placementNeighbourWorld98?.Dispose();
            _placementNeighbourWorld98 = null;
            _placementExternalLod98?.Dispose();
            _placementExternalLod98 = null;
            _placementPick98 = default;
            _placementPickResult98 = null;
        }

        private void DrawSurveyorPlacementPiece97f11(float aspect, bool prepareWorld = false)
        {
            _placementDraftVisible98 = false;
            if (SurveyorDialogBlocksWorld97f11 || _shellSettingsOpen || _driverSettingsOpen || _surveyorDiscard90 ||
                _surveyorNavigationHelp93 || _camera is null || _ui is null || _renderer is not { } renderer ||
                _surveyorDesktop90 is not { PlacementInput98: { } input } desktop ||
                _surveyorEditor90 is not { HasFault: false } editor) return;
            Vector2 pixel = _pointerRouter.Pixel, viewport = new(ClientSize.X, ClientSize.Y);
            if (viewport.X <= 0 || viewport.Y <= 0 || pixel.X < 0 || pixel.Y < 0 ||
                pixel.X >= viewport.X || pixel.Y >= viewport.Y ||
                !desktop.TrackDragging97f10 && (_pointerRouter.IsTouch || !SurveyorWorldPoint96(pixel / _ui.Scale))) return;

            var pick = (pixel, _camera.ViewMatrix, _camera.ProjectionMatrix(aspect), viewport, editor.Revision, input, desktop.ActiveLayer);
            if (_placementPick98 != pick)
            {
                _placementPick98 = pick;
                var ray = desktop.TrackDragging97f10 ? desktop.TrackDragRay97f10 :
                    SurveyorWorldRay.FromCamera(_camera, pixel, Vector2.Zero, viewport);
                try { _placementPickResult98 = desktop.CaptureSplineDraft98(input, ray, _camera, pixel, viewport); }
                catch (Exception error) when (SurveyorInputFailure90(error)) { _placementPickResult98 = null; }
            }
            if (_placementPickResult98 is not { } draft) return;
            if (_placementDraft98 == draft && _placementGeometryRevision98 == editor.Revision &&
                (prepareWorld || (_placementMeshes98.Count == 0 && _placementExternalLod98 is null)))
            {
                _placementDraftVisible98 = _placementGeometry98 is not null;
                if (prepareWorld)
                    renderer.SurveyorPlacementWorld98 = _placementNeighbourWorld98?.DrawList;
                return;
            }
            int program = GL.GetInteger(GetPName.CurrentProgram), vao = GL.GetInteger(GetPName.VertexArrayBinding);
            int activeTexture = GL.GetInteger(GetPName.ActiveTexture);
            GL.ActiveTexture(TextureUnit.Texture0);
            int texture = GL.GetInteger(GetPName.TextureBinding2D);
            bool cull = GL.IsEnabled(EnableCap.CullFace), blend = GL.IsEnabled(EnableCap.Blend);
            bool depthWrite = GL.GetBoolean(GetPName.DepthWritemask);
            try
            {
                var scene = editor.ActualScene96;
                if (_placementDraft98 != draft || _placementGeometryRevision98 != editor.Revision)
                {
                    foreach (var item in _placementMeshes98) item.Mesh.Dispose();
                    _placementMeshes98.Clear();
                    _placementDraft98 = draft;
                    _placementGeometryRevision98 = editor.Revision;
                    _placementGeometry98 = null;
                    _placementNeighbourWorld98?.Dispose();
                    _placementNeighbourWorld98 = null;
                    _placementExternalLod98?.Dispose();
                    _placementExternalLod98 = null;
                    try
                    {
                        _placementGeometry98 = editor.BuildPlacementDraft98(draft);
                        foreach (var part in _placementGeometry98.Meshes)
                            if (!part.Handle.HasValue && part.Indices.Length > 0 && (uint)part.Material < (uint)scene.Materials.Count)
                                _placementMeshes98.Add((Mesh.CreateSplineSurface98(part.Vertices, part.Indices, part.Tangents98), part.Material));
                        _placementNeighbourWorld98 = editor.BuildPlacementNeighbourWorld98(_placementGeometry98);
                        if (_placementGeometry98.ExternalLod.Count != 0)
                            _placementExternalLod98 = scene.CreateExternalSplineLodDraw98(_placementGeometry98.ExternalLod);
                    }
                    catch (Exception error) when (SurveyorInputFailure90(error))
                    {
                        foreach (var item in _placementMeshes98) item.Mesh.Dispose();
                        _placementMeshes98.Clear();
                        _placementNeighbourWorld98?.Dispose();
                        _placementNeighbourWorld98 = null;
                        _placementExternalLod98?.Dispose();
                        _placementExternalLod98 = null;
                        _placementGeometry98 = null;
                        DebugLog.Add(DebugSeverity.Warning, "surveyor98", "Spline draft unavailable: " + error.Message);
                    }
                }
                _placementDraftVisible98 = _placementGeometry98 is not null;
                if (prepareWorld)
                {
                    renderer.SurveyorPlacementWorld98 = _placementNeighbourWorld98?.DrawList;
                    return;
                }
                if (_placementMeshes98.Count == 0 && _placementExternalLod98 is null) return;
                var sourceRgb = (BlendingFactorSrc)GL.GetInteger(GetPName.BlendSrcRgb);
                var destinationRgb = (BlendingFactorDest)GL.GetInteger(GetPName.BlendDstRgb);
                var sourceAlpha = (BlendingFactorSrc)GL.GetInteger(GetPName.BlendSrcAlpha);
                var destinationAlpha = (BlendingFactorDest)GL.GetInteger(GetPName.BlendDstAlpha);
                try
                {
                    var viewProjection = _camera.ViewMatrix * _camera.ProjectionMatrix(aspect);
                    renderer.DrawSurveyorSplineDraft98(scene, _placementMeshes98, viewProjection, depthWrite);
                    if (_placementExternalLod98 is { } external && scene.Assets.ExternalSplineLod98 is { } lod)
                        renderer.DrawExternalSplineLod98(external,
                            ExternalSplineLodView98.FromObserver(_camera.Position, 0, Renderer.TrackDetail94 * .5f, 0)
                                with { LegacyCameraView98 = _camera.ViewMatrix },
                            Frustum.FromViewProj(viewProjection), false, lod.Climate);
                }
                finally { GL.BlendFuncSeparate(sourceRgb, destinationRgb, sourceAlpha, destinationAlpha); }
            }
            finally
            {
                Toggle96(EnableCap.CullFace, cull);
                Toggle96(EnableCap.Blend, blend);
                GL.DepthMask(depthWrite);
                GL.UseProgram(program);
                GL.BindVertexArray(vao);
                GL.ActiveTexture(TextureUnit.Texture0);
                GL.BindTexture(TextureTarget.Texture2D, texture);
                GL.ActiveTexture((TextureUnit)activeTexture);
            }
        }
    }

    public sealed partial class Renderer
    {
        // Called after the world draw and before the Surveyor helpers/capture, using the
        // same frame's route lighting and fog. The placement mesh is already in world space.
        internal void DrawSurveyorSplineDraft98(Scene scene, List<(Mesh Mesh, int Material)> parts,
            Matrix4 viewProjection, bool depthWrite)
        {
            _shader.Use();
            _shader.SetMatrix("uViewProj", viewProjection);
            _shader.SetMatrix("uModel", _identity);
            _shader.SetInt("uInstanced", 0);
            _shader.SetInt("uUseVertexColor", 0);
            try
            {
                Draw(false);
                Draw(true);
            }
            finally
            {
                SetBlend(false);
                BindMaterialFinish97f12(null, null);
                BindStockBump98(null);
            }

            void Draw(bool transparent)
            {
                MaterialSubmission89 submission = default;
                foreach (var (mesh, materialId) in parts)
                {
                    var material = scene.Materials[materialId];
                    if (material.Blend != transparent) continue;
                    ApplyMaterialScoped89(material, debugFlat: false, forceOpaque: false, ref submission);
                    GL.DepthMask(!transparent && depthWrite);
                    mesh.Draw();
                }
            }
        }
    }
}
#endif
