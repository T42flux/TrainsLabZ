#if TRAINZLAB_SURVEYOR_90S1
using OpenTK.Mathematics;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.EditorIntegration
{

public sealed partial class SurveyorEditorDesktop
{
    private void JoinMovedSpline98()
    {
        if(_trackPoint18 is not uint moving||_viewCamera90 is not { } camera||
            _viewSize90.X<=0||_viewSize90.Y<=0||_editor.SplineMoveSourceForSnap98(moving) is not { } source)return;

        var helpers=VisibleSplineHelpers98;
        uint? destination=_editor.PickSplineMoveDestination98(camera,_viewPixel90,_viewSize90,12,
            point=>point.Id!=moving&&!point.IsCarried98&&ShowsSplineControl98(point,camera.Position,helpers),
            point=>_editor.CanSnapSpline98(point, source));
        if (destination is uint target) _editor.JoinSplineMove98(moving, target, ActiveLayer);
    }
}

public sealed partial class SurveyorEditorSession
{
    private bool IsRailSplineKnot98(uint point)
    {
        var links=_routeTrack18.CurrentSource20!.Links;
        return _routeTrack18.PointPorts20(point).All(port=>links.TryGetValue(port.Handle,out var link)&&
            _actualScene18.Assets.SplineAssets.TryGetValue(link.Kuid,out var asset)&&
            (asset.Class=="rail"||asset.CarriedClass97f11=="rail"||asset.IsTrack97f11==true));
    }

    internal SplineAssetInfo? SplineMoveSourceForSnap98(uint moving)
    {
        var ports = _routeTrack18.PointPorts20(moving);
        return ports.Count == 1 && CurrentSource20.Links.TryGetValue(ports[0].Handle, out var span)
            ? _actualScene18.Assets.SplineAssets.GetValueOrDefault(span.Kuid) : null;
    }

    private static bool SplineSnapTrack98(SplineAssetInfo asset) => asset.IsTrack97f11 ?? asset.Class == "rail";
    private static bool SplineSnapRoad98(SplineAssetInfo asset) => asset.IsRoadSnap98 ?? asset.Class == "road";

    internal bool CanSnapSpline98(uint knot, SplineAssetInfo selected, bool moving = false)
    {
        var assets = _actualScene18.Assets;
        var links = CurrentSource20.Links;
        foreach (var port in _routeTrack18.PointPorts20(knot))
        {
            if (!links.TryGetValue(port.Handle, out var span) ||
                !assets.SplineAssets.TryGetValue(span.Kuid, out var incident) ||
                (moving && SplineSnapTrack98(incident) != SplineSnapTrack98(selected)) ||
                !SplineSnapResourcesMatch98(selected, incident)) return false;
        }
        return true;
    }

    private bool SplineSnapResourcesMatch98(SplineAssetInfo left, SplineAssetInfo right)
    {
        if (left.Kuid == right.Kuid) return true;
        bool leftBridge = left.Class is "bridge" or "road-bridge";
        bool rightBridge = right.Class is "bridge" or "road-bridge";
        if (leftBridge || rightBridge)
        {
            if (left.Class != right.Class) return false;
            // The supported bridge plans retain the authored ordered offsets and
            // a single carried resource for all lanes. Unsupported plans cannot
            // establish cross-asset compatibility.
            var assets = _actualScene18.Assets;
            var first = BridgeGuideGeometry97f11.AuthoringPlan(assets, left);
            var second = BridgeGuideGeometry97f11.AuthoringPlan(assets, right);
            if (first is null || second is null || !first.Offsets.SequenceEqual(second.Offsets)) return false;
            if (first.Offsets.Length == 0) return true;
            var firstChild = SplineAsset96(first.Carried);
            var secondChild = SplineAsset96(second.Carried);
            return firstChild is not null && secondChild is not null &&
                (firstChild.Kuid == secondChild.Kuid || PlainSplineSnapResourcesMatch98(firstChild, secondChild));
        }
        return PlainSplineSnapResourcesMatch98(left, right);
    }

    private static bool PlainSplineSnapResourcesMatch98(SplineAssetInfo left, SplineAssetInfo right)
        => !left.IsTunnelSnap98 && !right.IsTunnelSnap98 &&
            ((SplineSnapTrack98(left) && SplineSnapTrack98(right)) ||
             (SplineSnapRoad98(left) && SplineSnapRoad98(right)));

    internal bool JoinSplineMove98(uint moving, uint destination, byte activeLayer)
    {
        var incoming=_routeTrack18.PointPorts20(moving);
        var target=_routeTrack18.PointPorts20(destination);
        if(incoming.Count!=1||target.Count is <1 or >3||SplineEndpointsAlreadyConnected98(moving,destination))
            return false;

        var packet=_routeTrack18.CurrentSource20!;
        if (SplineMoveSourceForSnap98(moving) is not { } source ||
            !CanSnapSpline98(destination, source, moving:true)) return false;

        uint survivor=moving,removed=destination;
        // A fixed/attached destination owns its existing location. For ordinary
        // knots the original release receiver retains the moved knot.
        if (_junctionActors27.Values.Any(actor => actor.Knot == destination) ||
            ProtectedJunctionAtKnot98(packet, destination) is not null ||
            (packet.Projection?.KnotFlags.GetValueOrDefault(destination)&2)==2||
            target.Any(port=>(packet.Source?.Links[port.Handle].Flags&4)==4))
        {
            survivor=destination;
            removed=moving;
        }

        RequireUnoccupiedSplinePoint98(destination);
        PointEditable20(destination);
        var sides=target.ToDictionary(port=>port.Handle,port=>port.Side);
        sides.Add(incoming[0].Handle,incoming[0].Side);
        uint physicalFirst = uint.MaxValue;
        AuthorJunctionTrack27("Join spline knots",
            () =>
            {
                var before = _routeTrack18.CurrentSource20!;
                var detachedLanes = new HashSet<uint>();
                var attachmentRefits = new Dictionary<uint, List<NativePortCurveState>>();
                physicalFirst = _routeTrack18.ConnectMovePointsWithLaneValidation98(
                    survivor, removed, sides, (retained, retired, detached) =>
                    {
                        ValidateMoveBridgeLane98(retained, retired, detached);
                        if (detached is uint lane) detachedLanes.Add(lane);
                    }, attachmentRefits);
                if (attachmentRefits.Count != 0)
                    RefreshSplineAttachmentPoses98(before, _routeTrack18.CurrentSource20!, attachmentRefits,
                        bridgeJunctions: true, joining: true);
                if (detachedLanes.Count != 0)
                {
                    _route.ResetDetachedMoveActors98("route/mapfile.obs", detachedLanes);
                    _session.ResetDetachedMoveActors98("session/profile.obs", detachedLanes);
                }
            },
            [survivor], addDestination: null, moveDestination: (survivor, () => physicalFirst, activeLayer));
        return true;
    }

    private void ValidateMoveBridgeLane98(uint survivor, uint removed, uint? detached)
    {
        PointEditable20(survivor);
        PointEditable20(removed);
        RequireUnoccupiedSplinePoint98(survivor);
        RequireUnoccupiedSplinePoint98(removed);
        if (_junctionActors27.Values.Any(actor => actor.Knot == removed))
            throw new InvalidOperationException("The carried bridge knot belongs to an existing switch.");
        if (detached is not uint handle)
        {
            RequireProtectedJunctionPoint28(removed);
            return;
        }
        var packet = _routeTrack18.CurrentSource20!;
        var native = packet.Source!;
        foreach (var original in StockJunctionRows98())
        {
            if (original.Handle == handle ||
                !packet.NativeCurves.TryGetValue(original.Handle, out var curve) ||
                !NativeJunctionDisplay.TryResolveKnot(native, original.Handle,
                    BitConverter.UInt32BitsToSingle(original.DistanceBits), original.Forward,
                    curve.TraversalLength, out uint knot) || knot != removed) continue;
            throw new NotSupportedException("The carried bridge join would relocate a protected switch.");
        }
        foreach (var actor in NativeObsPopulation93.ReadBank93("route/mapfile.obs", _route.Snapshot().Encode())
            .Concat(NativeObsPopulation93.ReadBank93("session/profile.obs", _session.Snapshot().Encode())))
        {
            if (actor.Coordinate is not { } coordinate || unchecked((uint)coordinate.Edge) != handle) continue;
            if (!ManagedS1.SurveyorS1Source.IsSupportedDetachedMoveActor98(actor))
                throw new NotSupportedException("The detached lane has an unsupported attached object.");
            Destination(actor.Key.Member == "session/profile.obs", actor.Layer);
        }
    }
}
}

namespace TrainzLab.Engine.Surveyor.Backend20
{
    public sealed partial class SurveyorTrackGraph20
    {
        // ANG1 0x5f9b08 rebuilds groups from outgoing endpoint vectors.
        // 0x5f70e0 writes the resulting port order and groups into TRK.
        private static void GroupOriginalSplinePorts98(Model model,uint knot)
        {
            var row=Point(model,knot);
            var centre=SurveyorNativeCoordinate.Read(row,24);
            var ports=Ports(row).Where(port=>port.Handle!=uint.MaxValue).Select(port=>
            {
                var linked=Link(model,port.Handle);
                int index=BaseOffset20(linked);
                uint start=NativeBytes.U32(linked,index),end=NativeBytes.U32(linked,index+4);
                var other=SurveyorNativeCoordinate.Read(Point(model,start==knot?end:start),24);
                return (port.Handle,Direction:OriginalSplineGroupDirection98(centre,other));
            }).ToArray();
            if(ports.Length==0)return;
            var order=GroupOriginalSplineDirections98(ports);
            for(int i=0;i<4;i++)
            {
                NativeBytes.U32(row,40+i*5,i<order.Length?order[i].Handle:uint.MaxValue);
                row[44+i*5]=i<order.Length?order[i].Group:(byte)0;
            }
        }

        internal static Vector3 OriginalSplineGroupDirection98(SurveyorNativeCoordinate centre,
            SurveyorNativeCoordinate other)
        {
            var chord=new Vector3((other.SectorX-centre.SectorX)*720f+other.X-centre.X,
                other.Z-centre.Z,-((other.SectorY-centre.SectorY)*720f+other.Y-centre.Y));
            return chord.LengthSquared>0?chord.Normalized():Vector3.Zero;
        }

        internal static (uint Handle, byte Group)[] GroupOriginalSplineDirections98(
            (uint Handle, Vector3 Direction)[] ports)
        {
            var order=ports.Select((port,index)=>(port.Handle,Group:(byte)(index==0?0:1))).ToArray();
            if(ports.Length>=3)
            {
                var reference=ports[0].Direction;
                var side=Vector3.Cross(Vector3.UnitY,reference);
                var planeNormal=Vector3.Cross(reference,side);
                static float Angle(Vector3 a,Vector3 b)=>MathF.Acos(Math.Clamp(Vector3.Dot(a,b),-1f,1f));
                var ranked = ports.Select((port, index) => (
                    port.Handle, port.Direction, Angle: index == 0 ? 0f : Angle(port.Direction, reference), Group: (byte)0))
                    .ToArray();
                // ANG1 0x5f9c40 first compares the unsigned angles and swaps
                // the whole port. An intervening swap can reorder equal angles.
                SortAngles(ranked);
                float maximum = ranked[^1].Angle;
                ranked[^1].Group = 1;
                for (int i = 1; i < ranked.Length - 1; i++)
                {
                    float angle = ranked[i].Angle;
                    ranked[i].Group = (byte)(maximum - angle < angle ? 1 : 0);
                }
                // 0x5f9e44 compares signed projected angles after assigning
                // groups. Carry the result of the first ordering into this pass.
                for (int i = 0; i < ranked.Length; i++)
                {
                    var projection = ranked[i].Direction - planeNormal * Vector3.Dot(planeNormal, ranked[i].Direction);
                    float angle = i == 0 ? 0f : Angle(projection.LengthSquared > 0 ? projection.Normalized() : Vector3.Zero, reference);
                    ranked[i].Angle = Vector3.Dot(projection, side) > 0 ? -angle : angle;
                }
                SortAngles(ranked);
                order = ranked.Select(port => (port.Handle, port.Group)).ToArray();

                static void SortAngles((uint Handle, Vector3 Direction, float Angle, byte Group)[] values)
                {
                    for (int first = 0; first < values.Length - 1; first++)
                        for (int next = first + 1; next < values.Length; next++)
                            if (values[next].Angle < values[first].Angle)
                                (values[first], values[next]) = (values[next], values[first]);
                }
                for(int n=0;n<order.Length&&order[0].Group==order[^1].Group;n++)
                    order=[..order.Skip(1),order[0]];
            }
            return order;
        }
    }
}
#endif
