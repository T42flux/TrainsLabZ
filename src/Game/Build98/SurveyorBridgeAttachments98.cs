#if TRAINZLAB_SURVEYOR_90S1
using TrainzLab.Engine.Surveyor.Backend20;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.SceneIntegration;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

public sealed partial class SurveyorEditorSession
{
    private SurveyorSourcePacket20? _attachmentRefitSource98;
    private readonly Dictionary<uint,float> _attachmentLengths98=new();

    private uint WriteBridgeAndRefreshAttachments98(uint start,uint? end,SurveyorNativeCoordinate? position,
        SurveyorNativeKuid resource,SurveyorBridgePlan97f11 plan,byte layer,bool straight,byte startSide,byte endSide,
        bool originalAdd)
    {
        var before = _routeTrack18.CurrentSource20!;
        var rebuilds = new Dictionary<uint,List<NativePortCurveState>>();
        // The original Add history writer sees a parent with no lanes yet.
        // Its tSkt writer sets bit 0x10 before fitting propagates it to lanes.
        if (originalAdd) plan = plan with { Flags = plan.Flags | 0x10u };
        uint result = _routeTrack18.WriteBridge97f11(start,end,position,resource,plan,layer,straight,startSide,endSide,Capture);
        RefreshSplineAttachmentPoses98(before,_routeTrack18.CurrentSource20!,rebuilds,bridgeJunctions:true,stockJunctions:true);
        return result;

        void Capture(NativePortCurveCatalog curves,byte[] knot)
        {
            for (int slot = 0; slot < 4; slot++)
            {
                uint handle = NativeBytes.U32(knot,40+slot*5);
                if (handle == uint.MaxValue || !before.Links.ContainsKey(handle)) continue;
                if (!rebuilds.TryGetValue(handle,out var states)) rebuilds.Add(handle,states = []);
                states.Add(curves.Build(handle));
            }
        }
    }

    internal void BeginSplineMoveStroke98(byte layer)
    {
        Destination(layer>=128,layer);
        BeginJunctionTrackStroke27();
    }

    internal void MoveSplineKnotSource98(uint point,SurveyorNativeCoordinate position)
        => MoveSplineKnotSourceCore98(point, position, refreshPlain: true);

    private SurveyorNativeCoordinate ConstrainMovedSplineKnot98(uint point, SurveyorNativeCoordinate requested)
    {
        var packet = _routeTrack18.CurrentSource20!;
        if (packet.Source?.Knots.GetValueOrDefault(point) is not { } knot) return requested;
        var fitted = requested;
        foreach (uint handle in knot.Handles)
        {
            // 0x5f4a88 passes the same position to each physical port's
            // +0x80 callback. Only the TrackBridge virtual can constrain it.
            if (!packet.Links.TryGetValue(handle, out var link) || link.Kind != "rBkt" ||
                !_actualScene18.Assets.SplineAssets.TryGetValue(link.Kuid, out var asset) ||
                !packet.Points.TryGetValue(link.Start == point ? link.End : link.Start, out var opposite))
                continue;
            fitted = BridgeGuideGeometry97f11.ConstrainEndpoint98(_actualScene18.Assets, asset, fitted, opposite,
                normalize: false);
        }
        return fitted == requested ? requested : BridgeGuideGeometry97f11.NormalizeEndpoint98(fitted);
    }

    private void MoveSplineKnotSourceCore98(uint point,SurveyorNativeCoordinate position,bool refreshPlain)
    {
        var before=_routeTrack18.CurrentSource20!;
        var rebuilds=_routeTrack18.MovePointAndReadBridgeRebuilds98(point,position);
        var after=_routeTrack18.CurrentSource20!;
        bool bridgeJunctions = rebuilds.Count != 0;
        if (refreshPlain) CollectPlainRailRefresh98(before, after, point, rebuilds);
        RefreshSplineAttachmentPoses98(before, after, rebuilds, bridgeJunctions,stockJunctions:refreshPlain);
    }

    private void RefreshSplineAttachmentPoses98(SurveyorSourcePacket20 before, SurveyorSourcePacket20 after,
        Dictionary<uint, List<NativePortCurveState>> rebuilds, bool bridgeJunctions, bool joining = false,
        bool stockJunctions = false)
    {
        if (rebuilds.Count == 0) return;

        // The serialized span has a traversal arc, while its attachment
        // length starts at -1 until a native pose refresh warms that owner.
        // Keep the measured baseline only for subsequent refits of this packet.
        if(!ReferenceEquals(_attachmentRefitSource98,before))_attachmentLengths98.Clear();
        var attachments=SplineAttachments98(rebuilds.Keys,bridgeJunctions,stockJunctions);
        foreach(var group in attachments.GroupBy(actor=>actor.Source))
        {
            var updates=new List<(uint Id,uint Handle,float Distance,SurveyorNativeCoordinate Position)>();
            foreach(var actor in group)
            {
                var curves=rebuilds[actor.Handle];
                float previous = _attachmentLengths98.GetValueOrDefault(actor.Handle,
                    joining ? before.NativeCurves[actor.Handle].TraversalLength : -1f);
                float distance = RefittedAttachmentDistance98(actor.Distance, previous, curves);
                // The dedicated junction anchor is sampled on the live rail
                // after refit. Its height is the original Actor1 height word.
                var poseCurve=actor.JunctionHeight.HasValue?after.NativeCurves[actor.Handle]:curves[^1];
                bool plain = before.Links[actor.Handle].Kind == "tSkt" &&
                    before.Source?.CompositeParents.ContainsKey(actor.Handle) != true;
                SurveyorNativeCoordinate pose;
                if (poseCurve.TraversalLength == 0 && after.Source?.CompositeParents.ContainsKey(actor.Handle) == true &&
                    after.HasPointLink97f11(actor.Handle))
                    pose = after.Points[after.Links[actor.Handle].Start];
                else if (TryOriginalTracksideOffset98(actor.Asset, out float side))
                    // The native pose callback uses the actor's saved height for a carried lane too.
                    pose = CompositeTracksidePoseCore98(before, after, actor, actor.Handle, poseCurve, distance, side,
                        actor.TracksideHeight);
                else if (plain)
                    pose = CompositeTracksidePoseCore98(before, after, actor, actor.Handle, poseCurve, distance,
                        StoredSplineSide98(before, actor), actor.TracksideHeight);
                else
                    pose = CarrySplineAttachmentPose98(before, after, actor, curves[^1], distance);
                if(pose==actor.Position&&distance==actor.Distance)continue;
                LoadedPosition(pose);
                updates.Add((actor.Id,actor.Handle,distance,pose));
            }
            if(updates.Count!=0)group.Key.ApplySplineAttachments98(updates,bridgeJunctions,stockJunctions:stockJunctions);
        }
        foreach(var pair in rebuilds)_attachmentLengths98[pair.Key]=pair.Value[^1].TraversalLength;
        _attachmentRefitSource98=after;
    }

    internal static float RefittedAttachmentDistance98(float distance, float previous,
        IReadOnlyList<NativePortCurveState> curves)
    {
        foreach (var curve in curves)
        {
            float next = curve.TraversalLength;
            if (previous > .001f && next > 0f && next != previous)
            {
                float scaled = distance * (next / previous);
                if (MathF.Abs(scaled - distance) >= .001f) distance = scaled;
            }
            previous = next;
        }
        return distance;
    }

    private static SurveyorNativeCoordinate CarrySplineAttachmentPose98(SurveyorSourcePacket20 before,
        SurveyorSourcePacket20 after,SplineAttachment98 actor,NativePortCurveState rebuilt,float distance)
    {
        float oldLength=before.NativeCurves[actor.Handle].TraversalLength;
        float oldArc=actor.Forward?actor.Distance:oldLength-actor.Distance;
        float newArc=actor.Forward?distance:rebuilt.TraversalLength-distance;
        var from=SplinePosition98(before,actor.Handle,Math.Clamp(oldArc,0,oldLength));
        var to=SplinePosition98(after,actor.Handle,Math.Clamp(newArc,0,after.NativeCurves[actor.Handle].TraversalLength));
        return Native97(SurveyorSourcePacketView96.World(actor.Position)+(to-from));
    }
}
#endif
