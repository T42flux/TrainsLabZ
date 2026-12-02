#if TRAINZLAB_SURVEYOR_90S1
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.EditorIntegration;
using TrainzLab.Engine.Surveyor.ManagedS1;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.Backend20;

internal sealed record SurveyorBridgeDraftPart98(AuthoredRouteLink Link, NativePortCurveState Curve,
    NativeBridgePortOwner Owner, bool Installed);

internal sealed record SurveyorBridgeDraftFit98(AuthoredRouteData Source, NativePortCurveState Guide,
    IReadOnlyList<SurveyorBridgeDraftPart98> Parts);

public sealed partial class SurveyorTrackGraph20
{
    private sealed record HeldBridgeDraft98(SurveyorSourcePacket20 Basis, uint Start, SurveyorNativeKuid Asset,
        byte Layer, byte StartSide, byte EndSide, Model Rows, AuthoredRouteData Source,
        NativePortCurveCatalog Curves, uint Guide, uint End, uint[] BridgeOrder, uint[] AffectedLinks);

    private HeldBridgeDraft98? _heldBridgeDraft98;

    internal void ClearHeldBridgeDraft98() => _heldBridgeDraft98 = null;

    internal SurveyorBridgeDraftFit98 BuildHeldBridgeDraft98(SurveyorSourcePacket20 packet,
        SurveyorSplineDraft98 draft, SurveyorBridgePlan97f11 plan, uint start,
        SurveyorNativeCoordinate seed, SurveyorNativeCoordinate tip, byte layer)
    {
        Owner();
        var state = _heldBridgeDraft98;
        if (state is null || !ReferenceEquals(state.Basis,packet) || state.Start != start ||
            state.Asset != draft.Resource || state.Layer != layer || state.StartSide != draft.StartSide ||
            state.EndSide != draft.EndSide)
        {
            // Each Add owns one private graph. Pointer samples refit its knots
            // without encoding, publishing, or reserving IDs in the editor.
            var model = Read(_bytes);
            var linkIds = new SurveyorS1Ids();
            var pointIds = new SurveyorS1Ids();
            foreach (uint handle in model.Links.Keys) linkIds.Restore(handle);
            foreach (uint knot in model.Knots.Keys) pointIds.Restore(knot);
            List<uint> addedLinks = [], addedPoints = [];
            var (guide, end) = WriteBridgeRows98(model,addedLinks,addedPoints,linkIds,pointIds,start,null,seed,
                draft.Resource,plan,layer,false,draft.StartSide,draft.EndSide);
            var bridgeOrder = BridgeMoveOwners98(model,end).ToArray();
            var affected = addedLinks.ToHashSet();
            AddIncident(start);
            foreach (uint owner in bridgeOrder)
            {
                affected.Add(owner);
                foreach (var lane in Children20(Link(model,owner)))
                {
                    affected.Add(lane.Link);
                    AddIncident(lane.Start);
                    AddIncident(lane.End);
                }
            }
            var geometry = _source20 ?? throw new InvalidOperationException("Bridge preview requires the active source geometry.");
            geometry.InspectBridgeCurves98(Encode(model),(source,curves) =>
            {
                state = new(packet,start,draft.Resource,layer,draft.StartSide,draft.EndSide,model,source,
                    curves,guide,end,bridgeOrder,affected.ToArray());
            },snapshotResources:true);
            _heldBridgeDraft98 = state;

            void AddIncident(uint knot)
            {
                foreach (var port in Ports(Point(model,knot)))
                    if (port.Handle != uint.MaxValue) affected.Add(port.Handle);
            }
        }
        var held = state!;
        tip.Bytes().CopyTo(Point(held.Rows,held.End),24);
        held.Curves.MoveSurveyorKnot98(held.End,new((uint)(ushort)tip.SectorX | ((uint)(ushort)tip.SectorY << 16),
            new(tip.X,tip.Y,tip.Z)));
        foreach (uint id in held.BridgeOrder)
        {
            var bridge = held.Source.Links[id];
            var installedOffsets = _source20?.LocalBridgeOffsets98(bridge.Kuid);
            if (installedOffsets is not null || BridgeGuideGeometry97f11.UsesAuthoredChildren(bridge.Kuid))
                RefitBridgeLanes98(held.Rows,held.Source,held.Curves,bridge, installedOffsets is not null ? installedOffsets :
                    BridgeGuideGeometry97f11.ChildOffsets(bridge.Kuid,legacyTwoBands:false));
        }

        var parts = new List<SurveyorBridgeDraftPart98>();
        foreach (uint id in held.AffectedLinks)
        {
            if (!held.Source.Links.TryGetValue(id,out var link) || packet.ExternallyRendered.Contains(id)) continue;
            var curve = held.Curves.Build(id);
            bool installed = packet.Links.ContainsKey(id);
            if (installed && packet.NativeCurves.TryGetValue(id,out var previous) && previous.Curve is { } installedCurve &&
                curve.Sector == previous.Sector && curve.Curve?.HasSameCoefficientBits98(installedCurve) == true) continue;
            parts.Add(new(link,curve,held.Curves.BridgeOwnerOf(id) ?? default,installed));
        }
        return new(held.Source,held.Curves.Build(held.Guide),parts);
    }
}
#endif
