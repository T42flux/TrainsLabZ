#if TRAINZLAB_SURVEYOR_90S1
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.Backend20;

public sealed partial class SurveyorTrackGraph20
{
    internal Dictionary<uint,List<NativePortCurveState>> MovePointAndReadBridgeRebuilds98(
        uint point,SurveyorNativeCoordinate position)
    {
        var rebuilds=new Dictionary<uint,List<NativePortCurveState>>();
        MovePointCore98(point,position,rebuilds);
        return rebuilds;
    }

    private void RefitMovedBridgeOwners98(Model model,uint point,
        Dictionary<uint,List<NativePortCurveState>>? rebuilds,
        Action<NativePortCurveCatalog, byte[]>? afterLaneFit = null)
    {
        uint[] owners=BridgeMoveOwners98(model,point).ToArray();
        if(owners.Length==0)return;
        var geometry=_source20??throw new InvalidOperationException("Bridge editing requires source geometry.");
        geometry.InspectBridgeCurves98(Encode(model),(source,curves)=>
        {
            foreach(uint handle in owners)
            {
                var owner=source.Links[handle];
                var installedOffsets = geometry.LocalBridgeOffsets98(owner.Kuid);
                if(installedOffsets is not null || BridgeGuideGeometry97f11.UsesAuthoredChildren(owner.Kuid))
                    RefitBridgeLanes98(model,source,curves,owner, installedOffsets is not null ? installedOffsets :
                        BridgeGuideGeometry97f11.ChildOffsets(owner.Kuid,legacyTwoBands:false),
                        rebuilds is null && afterLaneFit is null ? null : CaptureLaneRebuild);
            }

            void CaptureLaneRebuild(byte[] row)
            {
                afterLaneFit?.Invoke(curves, row);
                if (rebuilds is null) return;
                // 0x60cefc calls the 0x5f0ed4 incident-port restorer after
                // assigning each carried endpoint, even an unchanged one.
                foreach(var port in Ports(row))
                {
                    if(port.Handle==uint.MaxValue)continue;
                    if(!rebuilds!.TryGetValue(port.Handle,out var states))
                        rebuilds.Add(port.Handle,states=[]);
                    states.Add(curves.Build(port.Handle));
                }
            }
        });
    }

    private void MergeMoveBridgeLanes98(Model model, uint survivor,
        Action<uint, uint, uint?>? validateLane, Dictionary<uint, List<NativePortCurveState>>? rebuilds)
    {
        var knot = Point(model, survivor);
        bool regrouped = false;
        var mergedLaneKnots = new HashSet<uint>();
        for (int slot = 0; slot < 4; slot++)
        {
            uint handle = NativeBytes.U32(knot, 40 + slot * 5);
            if (handle == uint.MaxValue || Tag(Link(model, handle)) != 0x746b4272) continue;
            // ANG1 0x5fca4c reads each physical slot as it visits it. The first
            // direct bridge callback can regroup the survivor before the next slot.
            if (!regrouped)
            {
                GroupOriginalSplinePorts98(model, survivor);
                regrouped = true;
            }

            var row = Link(model, handle);
            int endpoint = BaseOffset20(row);
            uint start = NativeBytes.U32(row, endpoint), end = NativeBytes.U32(row, endpoint + 4);
            uint? startPeer = CompositeMoveNeighbour98(model, start, handle);
            uint? endPeer = CompositeMoveNeighbour98(model, end, handle);
            int lanes = Children20(row).Count;
            for (int lane = 0; lane < lanes; lane++)
            {
                // 0x60c634 pairs the source's first word with the same lane's
                // second word in the Start peer, and swaps the roles at End.
                MergeMoveBridgeLane98(model, handle, startPeer, lane, lanes,
                    ownerStart: true, validateLane, mergedLaneKnots);
                MergeMoveBridgeLane98(model, handle, endPeer, lane, lanes,
                    ownerStart: false, validateLane, mergedLaneKnots);
            }
        }

        if (!regrouped) GroupOriginalSplinePorts98(model, survivor);
        if (mergedLaneKnots.Count == 0) return;
        var fitted = new HashSet<uint>();
        RefitMovedBridgeOwners98(model, survivor, rebuilds, (curves, row) =>
        {
            uint laneKnot = NativeBytes.U32(row, 0);
            if (!mergedLaneKnots.Contains(laneKnot)) return;
            // 0x5f0ed4 repairs dirty groups before rebuilding incident spans.
            GroupOriginalSplinePorts98(model, laneKnot);
            var handles = new uint[4];
            var groups = new byte[4];
            foreach (var port in Ports(row))
            {
                handles[port.Slot] = port.Handle;
                groups[port.Slot] = port.Group;
            }
            curves.PublishSurveyorRefitPorts98(laneKnot, handles, groups, unchecked((sbyte)row[60]));
            fitted.Add(laneKnot);
        });
        foreach (uint laneKnot in mergedLaneKnots.Except(fitted))
            GroupOriginalSplinePorts98(model, laneKnot);
    }

    private static uint? CompositeMoveNeighbour98(Model model, uint point, uint handle)
    {
        var row = Point(model, point);
        var ports = Ports(row).Where(port => port.Handle != uint.MaxValue).ToArray();
        byte ownGroup = ports.Single(port => port.Handle == handle).Group;
        var opposite = ports.Where(port => port.Group != ownGroup).ToArray();
        if (opposite.Length == 0) return null;
        int direction = unchecked((sbyte)row[60]);
        int index = direction >= 0 && direction < opposite.Length ? direction : opposite.Length - 1;
        uint peer = opposite[index].Handle;
        return Tag(Link(model, peer)) == 0x746b4272 ? peer : null;
    }

    private static void MergeMoveBridgeLane98(Model model, uint owner, uint? peer, int index, int count,
        bool ownerStart, Action<uint, uint, uint?>? validateLane, HashSet<uint> mergedLaneKnots)
    {
        if (peer is not uint neighbour) return;
        var peerLanes = Children20(Link(model, neighbour));
        if (peerLanes.Count != count) return;
        var ownerLane = Children20(Link(model, owner))[index];
        var peerLane = peerLanes[index];
        if (DetachedLink98(Link(model, ownerLane.Link)) || DetachedLink98(Link(model, peerLane.Link)))
            return;
        uint survivor = ownerStart ? ownerLane.Start : ownerLane.End;
        uint removed = ownerStart ? peerLane.End : peerLane.Start;
        if (survivor == removed) return;

        var survivorRow = Point(model, survivor);
        var retiredPorts = Ports(Point(model, removed)).Where(port => port.Handle != uint.MaxValue).ToArray();
        int freeSlots = Ports(survivorRow).Count(port => port.Handle == uint.MaxValue);
        var overflow = retiredPorts.Skip(freeSlots).ToArray();
        if (overflow.Length > 1 || overflow.Length == 1 && overflow[0].Handle != peerLane.Link)
            throw new NotSupportedException("This bridge join would disconnect a spline outside its paired carried lane.");
        uint? detached = overflow.Length == 0 ? null : overflow[0].Handle;
        if (retiredPorts.Any(port => Tag(Link(model, port.Handle)) == 0x746b4272) ||
            Ports(survivorRow).Any(port => port.Handle != uint.MaxValue && Tag(Link(model, port.Handle)) == 0x746b4272))
            throw new NotSupportedException("A nested bridge lane needs its own recursive merge.");

        foreach (var port in retiredPorts)
        {
            var row = Link(model, port.Handle);
            int offset = BaseOffset20(row);
            uint start = NativeBytes.U32(row, offset), end = NativeBytes.U32(row, offset + 4);
            if (start == survivor || end == survivor)
                throw new InvalidOperationException("The carried bridge join would collapse an existing stretch.");
            if (start != removed && end != removed)
                throw new InvalidDataException("The carried bridge knot has a nonreciprocal port.");
        }

        validateLane?.Invoke(survivor, removed, detached);
        foreach (var port in retiredPorts)
        {
            uint handle = port.Handle;
            var row = Link(model, handle);
            int offset = BaseOffset20(row);
            uint start = NativeBytes.U32(row, offset), end = NativeBytes.U32(row, offset + 4);
            if (handle == detached)
            {
                // The over-capacity paired lane has no saved live ports. Its
                // authored parent keeps both fitted control knots and the lane ID.
                Detach(Point(model, start == removed ? end : start), handle);
                NativeBytes.U32(row, offset, uint.MaxValue);
                NativeBytes.U32(row, offset + 4, uint.MaxValue);
            }
            else
            {
                NativeBytes.U32(row, start == removed ? offset : offset + 4, survivor);
                Attach(survivorRow, handle, 0);
            }
        }
        RebindTables20(model, removed, survivor);
        model.Knots.Remove(removed);
        mergedLaneKnots.Remove(removed);
        mergedLaneKnots.Add(survivor);
    }

    private static IEnumerable<uint> BridgeMoveOwners98(Model model,uint point)
    {
        // The setter's 0x5f0a38 walk updates each occupied port, then
        // updates every port at its opposite knot without recursing.
        // A bridge can be called more than once in that sequence.
        foreach(var port in Ports(Point(model,point)))
        {
            if(port.Handle==uint.MaxValue)continue;
            var link=Link(model,port.Handle);
            if(Tag(link)==0x746b4272)yield return port.Handle;
            int offset=BaseOffset20(link);
            uint start=NativeBytes.U32(link,offset),end=NativeBytes.U32(link,offset+4);
            uint other=start==point?end:start;
            foreach(var neighbor in Ports(Point(model,other)))
                if(neighbor.Handle!=uint.MaxValue&&Tag(Link(model,neighbor.Handle))==0x746b4272)
                    yield return neighbor.Handle;
        }
    }
}
#endif
