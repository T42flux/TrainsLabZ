#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;
public sealed partial class SurveyorEditorSession
{
    // ANG1 uses the coordinate tangent after facing is applied, at either endpoint.
    internal static float JunctionFacingYaw98(OpenTK.Mathematics.Vector3 facedTangent)
        => MathF.Atan2(-facedTangent.X, facedTangent.Y);

    private (SurveyorNativeCoordinate Position,uint Yaw) JunctionPose28(uint handle,bool atEnd,bool forward)
    {
        var packet=_routeTrack18.CurrentSource20??throw new InvalidOperationException("Missing actual source geometry.");var curve=packet.NativeCurves[handle];var sampling=curve.Cache.SamplingCurve();
        var position = sampling.PositionAt(atEnd ? sampling.Length : 0);
        var tangent = sampling.PlanarTangentAt(atEnd ? curve.TraversalLength : 0);
        if (!forward) tangent = -tangent;
        uint sector=curve.Sector;if(packet.Projection is{}projection)position=projection.Projection.Project(handle,ref sector,position,out _);
        float length=MathF.Sqrt(tangent.X*tangent.X+tangent.Y*tangent.Y);if(!float.IsFinite(length)||length<=0)throw new InvalidDataException("Actual junction attachment has no source tangent.");
        position.X+=2*tangent.Y/length;position.Y-=2*tangent.X/length;var normalized=NativeTerrainProjection.Normalize(sector,position);
        var native=SurveyorNativeCoordinate.FromLocal((short)normalized.Sector,(short)(normalized.Sector>>16),normalized.Local.X,normalized.Local.Y,normalized.Local.Z);LoadedPosition(native);
        float yaw = JunctionFacingYaw98(tangent);
        return (native, BitConverter.SingleToUInt32Bits(yaw));
    }
    private void SynchronizeJunctionPoses28()
    {
        if(_junctionRecovery28 is null)return;var packet=_routeTrack18.CurrentSource20??throw new InvalidOperationException("No current native graph.");var native=packet.Source??(packet.Links.Count==0?TrainzLab.Assets.AuthoredRouteData.Empty97f1:throw new InvalidOperationException("No actual native controls."));var occupied=new HashSet<uint>();
        foreach(var frame in _junctionRecovery28.Current28())
        {
            if (!packet.NativeCurves.TryGetValue(frame.Handle, out var curve) ||
                !packet.Links.TryGetValue(frame.Handle, out var link))
                throw new InvalidDataException("Track edit left a typed junction without its live span.");
            bool fullSpan = frame.DistanceBits != 0;
            bool atEnd = fullSpan == frame.Forward;
            uint knot = atEnd ? link.End : link.Start;
            if (_routeTrack18.PointPorts20(knot).Count < 3)
                throw new InvalidDataException("Track edit left a typed junction without its live turnout; retire it in the same group.");
            uint distance = fullSpan ? BitConverter.SingleToUInt32Bits(curve.TraversalLength) : 0;
            if(!occupied.Add(knot))throw new InvalidOperationException("Connect would merge two typed junction owners onto one native knot.");
            foreach (var original in StockJunctionRows98())
                if(packet.NativeCurves.TryGetValue(original.Handle,out var oldCurve)&&NativeJunctionDisplay.TryResolveKnot(native,original.Handle,BitConverter.UInt32BitsToSingle(original.DistanceBits),original.Forward,oldCurve.TraversalLength,out uint oldKnot)&&oldKnot==knot)throw new NotSupportedException("Connect would replace a protected original junction owner.");
            var pose = JunctionPose28(frame.Handle, atEnd, frame.Forward);
            if (frame.Position == pose.Position && frame.YawBits == pose.Yaw && frame.DistanceBits == distance) continue;
            Destination(frame.Session,frame.Layer);
            Source(frame.Session).RepositionJunction28(frame.Id, pose.Position, pose.Yaw, distance);
        }
    }
    private SurveyorProtectedJunction28? ProtectedJunctionAtKnot98(
        Backend20.SurveyorSourcePacket20 packet, uint point)
    {
        if (packet.Source is not { } native) return null;
        foreach (var original in StockJunctionRows98())
            if (packet.NativeCurves.TryGetValue(original.Handle, out var curve) &&
                NativeJunctionDisplay.TryResolveKnot(native, original.Handle,
                    BitConverter.UInt32BitsToSingle(original.DistanceBits), original.Forward,
                    curve.TraversalLength, out uint knot) && knot == point)
                return original;
        return null;
    }

    private void RequireStockJunctionRefit98(uint point)
    {
        var packet = _routeTrack18.CurrentSource20!;
        if (ProtectedJunctionAtKnot98(packet,point) is not { } original) return;
        Destination(original.Session,original.Layer);
        if (!Source(original.Session).HasDirectStockJunctionIdentity98(original.Id) ||
            packet.Source?.CompositeParents.ContainsKey(original.Handle) == true ||
            packet.Links.GetValueOrDefault(original.Handle)?.Kind != "tSkt")
            RequireProtectedJunctionPoint28(point);
    }

    private void RequireProtectedJunctionPoint28(uint point)
    {
        var packet = _routeTrack18.CurrentSource20!;
        if (ProtectedJunctionAtKnot98(packet, point) is not { } original) return;
        Destination(original.Session, original.Layer);
        throw new NotSupportedException("Moving/merging this point requires the protected original junction's own relocation lifecycle: " + original.Id);
    }
    private void RequireJunctionConnect28(uint survivor,uint removed)
    {
        if(_routeTrack18.PointPosition20(survivor)!=_routeTrack18.PointPosition20(removed))RequireProtectedJunctionPoint28(removed);
    }
}
#endif
