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

namespace TrainzLab.Engine.Surveyor.Backend20
{
    public sealed partial class SurveyorSourceGeometry20
    {
        private const uint SplitSecondDraft98 = uint.MaxValue - 4;

        private sealed record PlainSplitBranchDraft98(NativePortCurveState Guide,
            IReadOnlyList<(AuthoredRouteLink Link, NativePortCurveState Curve)> Neighbours);

        private PlainSplitBranchDraft98? PendingPlainSplitBranch98(SurveyorSourcePacket20 packet,
            SurveyorSplineDraft98 draft)
        {
            var pendingTip = draft.EndKnot is null ? draft.End : draft.HeldFreeEnd98;
            if (draft.SplitStartHost98 is not uint host || pendingTip is not { } tip ||
                packet.Source is not { } source || packet.Projection is not { } projection ||
                !source.Links.TryGetValue(host,out var stock) || !Eligible(stock)) return null;

            var knots = new Dictionary<uint, NativePortKnot>();
            var links = new Dictionary<uint, NativePortLink>();
            var exterior = new List<(AuthoredRouteLink Link, NativePortKnot Knot)>();
            foreach (uint endpoint in new[] { stock.Start, stock.End })
            {
                var outer = source.Knots[endpoint];
                if (endpoint == stock.End)
                    outer = outer with { Handles = outer.Handles.Select(h => h == host ? SplitSecondDraft98 : h).ToArray() };
                knots[endpoint] = outer;
                foreach (uint handle in outer.Handles)
                {
                    if (handle == host || handle == SplitSecondDraft98 || handle == uint.MaxValue) continue;
                    if (!source.Links.TryGetValue(handle,out var link) || !Eligible(link)) return null;
                    uint far = link.Start == endpoint ? link.End : link.Start;
                    if (far == stock.Start || far == stock.End) return null;
                    knots[far] = source.Knots[far];
                    links[handle] = new(handle,link.Start,link.End,new(link.Flags));
                    exterior.Add((link,outer));
                }
            }

            // SplitPlainStretch98 retains the original start half and assigns
            // the former end slot to the second half. Both carry the stock
            // mesh handle in this preview. The center is a temporary knot.
            links[host] = new(host,stock.Start,DraftStart98,new(stock.Flags));
            links[SplitSecondDraft98] = new(SplitSecondDraft98,DraftStart98,stock.End,new(stock.Flags & 0x10u));
            links[DraftHandle98] = new(DraftHandle98,DraftStart98,DraftEnd98,new(0));
            var center = SurveyorTrackGraph20.GroupOriginalSplineDirections98(new[]
            {
                (host, SurveyorTrackGraph20.OriginalSplineGroupDirection98(draft.Start,packet.Points[stock.Start])),
                (SplitSecondDraft98, SurveyorTrackGraph20.OriginalSplineGroupDirection98(draft.Start,packet.Points[stock.End])),
                (DraftHandle98, SurveyorTrackGraph20.OriginalSplineGroupDirection98(draft.Start,tip)),
            });
            knots[DraftStart98] = new(DraftStart98,Point(draft.Start),[..center.Select(x => x.Handle),uint.MaxValue],
                [..center.Select(x => x.Group),(byte)0]);
            knots[DraftEnd98] = new(DraftEnd98,Point(tip),[DraftHandle98,uint.MaxValue,uint.MaxValue,uint.MaxValue],new byte[4]);

            var catalog = new NativePortCurveCatalog(links,knots,new Dictionary<uint, NativeBridgePortOwner>());
            var replacements = new List<(AuthoredRouteLink Link, NativePortCurveState Curve)>
            {
                (stock,catalog.Build(host)),
                (stock,catalog.Build(SplitSecondDraft98)),
            };
            if (replacements.Any(piece => piece.Curve.Curve is not { Length: > 0 })) return null;
            foreach (var (link,knot) in exterior)
            {
                var target = NativePortSelector.Select(knot,link.Id,links[link.Id].Owner,links,knots);
                if (RefitPendingPlainNeighbour98(packet,source,knot,link,target.Point) is { } changed)
                    replacements.Add(changed);
            }
            return new(catalog.Build(DraftHandle98),replacements);

            bool Eligible(AuthoredRouteLink span) => span.Kind == "tSkt" &&
                _actual.SplineAssets.TryGetValue(span.Kuid,out var stockAsset) &&
                (stockAsset.IsTrack97f11 ?? stockAsset.Class=="rail") && !stockAsset.IsTunnelSnap98 &&
                (span.Flags & ~0x10u) == 0 && !source.CompositeParents.ContainsKey(span.Id) &&
                !packet.ExternallyRendered.Contains(span.Id) && !_preferred.Contains(span.Id) &&
                projection.Owners.ContainsKey(span.Id) &&
                packet.NativeCurves.TryGetValue(span.Id,out var curve) && curve.Curve is { Length: > 0 };

            static NativeSectorPoint Point(SurveyorNativeCoordinate point) => new(
                (ushort)point.SectorX | ((uint)(ushort)point.SectorY << 16),new(point.X,point.Y,point.Z));
        }

        private IEnumerable<(AuthoredRouteLink Link, NativePortCurveState Curve)> PendingPlainBranchNeighbours98(
            SurveyorSourcePacket20 packet, SurveyorSplineDraft98 draft)
        {
            if (draft.StartKnot is not uint attached || packet.Source is not { } source ||
                !source.Knots.TryGetValue(attached, out var shared) || packet.Projection is null)
                yield break;
            var ports = shared.Handles.ToArray();
            int pending = Array.IndexOf(ports, uint.MaxValue);
            int occupied = ports.Count(id => id != uint.MaxValue);
            var tip = draft.EndKnot is null ? draft.End : draft.HeldFreeEnd98;
            if (pending < 0 || occupied < 2 || ports.Any(_preferred.Contains) || tip is not { } end)
                yield break;

            var knots = new Dictionary<uint, NativePortKnot>();
            var links = new Dictionary<uint, NativePortLink>();
            var directions = new List<(uint Handle, Vector3 Direction)>(4);
            ports[pending] = DraftHandle98;
            var freePoint = new NativeSectorPoint((ushort)end.SectorX | ((uint)(ushort)end.SectorY << 16),
                new(end.X, end.Y, end.Z));
            knots[DraftEnd98] = new(DraftEnd98, freePoint, Array.Empty<uint>(), Array.Empty<byte>());
            links[DraftHandle98] = new(DraftHandle98, attached, DraftEnd98, new(0));
            foreach (uint handle in ports)
            {
                if (handle == uint.MaxValue) continue;
                if (handle == DraftHandle98)
                {
                    directions.Add((handle, SurveyorTrackGraph20.OriginalSplineGroupDirection98(draft.Start, end)));
                    continue;
                }
                if (!source.Links.TryGetValue(handle, out var link) || link.Kind != "tSkt" ||
                    !_actual.SplineAssets.TryGetValue(link.Kuid,out var incident) ||
                    !(incident.IsTrack97f11 ?? incident.Class=="rail") || incident.IsTunnelSnap98 ||
                    (link.Flags & 0x28) != 0 || source.CompositeParents.ContainsKey(handle) ||
                    packet.ExternallyRendered.Contains(handle) ||
                    !packet.NativeCurves.TryGetValue(handle, out var prior) || prior.Curve is not { Length: > 0 })
                    yield break;
                uint far = link.Start == attached ? link.End : link.Start;
                knots[far] = source.Knots[far];
                links[handle] = new(handle, link.Start, link.End, new(link.Flags));
                directions.Add((handle, SurveyorTrackGraph20.OriginalSplineGroupDirection98(draft.Start, packet.Points[far])));
            }

            // 0x5f4a88 dirties the shared knot via the pending stretch. Its
            // ordinary controls use the regrouped opposite ports' far points.
            var groups = new byte[4];
            var order = SurveyorTrackGraph20.GroupOriginalSplineDirections98(directions.ToArray());
            for (int i = 0; i < order.Length; i++)
                (ports[i], groups[i]) = order[i];
            for (int i = order.Length; i < ports.Length; i++)
                ports[i] = uint.MaxValue;
            var regrouped = shared with { Handles = ports, Groups = groups };
            foreach (var port in order)
            {
                if (port.Handle == DraftHandle98) continue;
                var link = source.Links[port.Handle];
                var target = NativePortSelector.Select(regrouped, link.Id, links[link.Id].Owner, links, knots);
                if (RefitPendingPlainNeighbour98(packet, source, shared, link, target.Point) is { } replacement)
                    yield return replacement;
            }
        }

        private static (AuthoredRouteLink Link, NativePortCurveState Curve)? PendingPlainNeighbour98(
            SurveyorSourcePacket20 packet, SurveyorSplineDraft98 draft)
        {
            // The original held callback moves the provisional span's free
            // end. At an attached one-port start the pending link is the
            // old ordinary link's only compatible opposite port.
            if (draft.StartKnot is not uint attached || packet.Source is not { } source ||
                !source.Knots.TryGetValue(attached,out var shared))
                return null;
            var ports = shared.Handles.Where(id => id != uint.MaxValue).ToArray();
            if (ports.Length != 1 || !source.Links.TryGetValue(ports[0],out var link) ||
                link.Kind != "tSkt" || (link.Flags & 0x20) != 0 ||
                source.CompositeParents.ContainsKey(link.Id) || packet.ExternallyRendered.Contains(link.Id) ||
                !packet.NativeCurves.TryGetValue(link.Id,out var prior) || prior.Curve is not { Length: > 0 })
                return null;

            // A highlighted target remains its own knot until the Add commits.
            // Continue refitting only the knot already owned by the pending span.
            var freeEnd = draft.EndKnot is null ? draft.End : draft.HeldFreeEnd98;
            if (freeEnd is not { } tip) return null;
            var target = new NativeSectorPoint((ushort)tip.SectorX | ((uint)(ushort)tip.SectorY << 16),
                new(tip.X,tip.Y,tip.Z));
            return RefitPendingPlainNeighbour98(packet, source, shared, link, target);
        }

        private static (AuthoredRouteLink Link, NativePortCurveState Curve)? RefitPendingPlainNeighbour98(
            SurveyorSourcePacket20 packet, AuthoredRouteData source, NativePortKnot shared,
            AuthoredRouteLink link, NativeSectorPoint target)
        {
            var prior = packet.NativeCurves[link.Id];
            var previous = prior.Curve!;
            bool attachedAtStart = link.Start == shared.Id;
            var start = source.Knots[link.Start].Point;
            var end = source.Knots[link.End].Point;
            Vector3 direction = NativePortDirection.FromPoints(target,shared.Point,attachedAtStart ? end : start);
            var next = new NativePortCurveState
            {
                Sector = prior.Sector,
                StartDirection = attachedAtStart ? direction : prior.StartDirection,
                EndDirection = attachedAtStart ? prior.EndDirection : direction
            };
            Vector3 InSector(NativeSectorPoint p) => new(
                p.Position.X + ((short)p.Sector - (short)next.Sector) * 720f,
                p.Position.Y + ((short)(p.Sector >> 16) - (short)(next.Sector >> 16)) * 720f,
                p.Position.Z + 0f);
            var curve = NativeRailCurve.FromPortDirections(InSector(start),next.StartDirection,
                InSector(end),-next.EndDirection);
            return curve.HasSameCoefficientBits98(previous) ? null :
                (link,NativePortCurveCatalog.FinishSplineControls98(next,curve));
        }
    }
}

namespace TrainzLab.Engine.Surveyor.Backend21
{
    internal sealed record SurveyorPlacementNeighbourWorld98(
        IReadOnlyList<(Mesh Mesh,SceneMaterial Material)> DrawList, List<Mesh> TemporaryMeshes,
        IReadOnlySet<uint> Handles) : IDisposable
    {
        public void Dispose()
        {
            foreach (var mesh in TemporaryMeshes) mesh.Dispose();
        }
    }

    public sealed partial class SurveyorSourcePublication21
    {
        internal SurveyorPlacementNeighbourWorld98? BuildPlacementNeighbourWorld98(IReadOnlyList<SurveyorSourceMesh20> parts)
        {
            var requested = parts.Where(part => part.Handle.HasValue).Select(part => part.Handle!.Value).ToHashSet();
            if (requested.Count == 0) return null;

            // A combined cell may contain unaffected authored splines. Replace
            // the draw entry with precisely those current members and their
            // original material, then add the new shape of the changed member.
            var remainder = new Dictionary<Mesh,List<SurveyorSourceMesh20>>(ReferenceEqualityComparer.Instance);
            var handles = new HashSet<uint>();
            foreach (var pair in _packedSources98)
                if (pair.Key.Handle is uint handle && requested.Contains(handle))
                {
                    remainder.TryAdd(pair.Value,new());
                    handles.Add(handle);
                }
            foreach (var cell in _mergedCells98.Values)
            {
                if (!cell.Sources.Any(part => part.Handle is uint handle && requested.Contains(handle))) continue;
                var kept = new List<SurveyorSourceMesh20>();
                foreach (var part in cell.Sources)
                    if (part.Handle is uint handle && requested.Contains(handle)) handles.Add(handle);
                    else kept.Add(part);
                remainder.Add(cell.Mesh,kept);
            }
            if (handles.Count == 0) return null;

            Context();
            var stage = new List<(Mesh Mesh,SceneMaterial Material)>(_active.Count + parts.Count);
            var temporary = new List<Mesh>();
            using var owners = new SurveyorOwnedResources21();
            Mesh Upload(float[] vertices,uint[] indices,float[]? tangents = null)
            {
                var mesh = owners.Own(Mesh.CreateSplineSurface98(vertices,indices,tangents));
                _scene.Bounds97f10(mesh,vertices);
                temporary.Add(mesh);
                return mesh;
            }
            foreach (var entry in _active)
            {
                if (!remainder.TryGetValue(entry.Mesh,out var kept)) stage.Add(entry);
                else if (kept.Count != 0)
                {
                    var merged = SplineMerge97f10.MergeCell(kept);
                    stage.Add((Upload(merged.Vertices,merged.Indices),entry.Material));
                }
            }
            foreach (var part in parts)
                if (part.Handle is uint handle && handles.Contains(handle) && part.Indices.Length != 0)
                    stage.Add((Upload(part.Vertices,part.Indices,part.Tangents98),_scene.Materials[part.Material]));
            var result = new SurveyorPlacementNeighbourWorld98(stage,temporary,handles);
            owners.TransferAll();
            return result;
        }
    }
}

namespace TrainzLab.Engine
{
    public sealed partial class Renderer
    {
        internal IReadOnlyList<(Mesh Mesh,SceneMaterial Material)>? SurveyorPlacementWorld98 { get; set; }
    }
}
#endif
