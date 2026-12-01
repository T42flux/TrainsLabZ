#if TRAINZLAB_SURVEYOR_90S1
using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.Backend20;

public sealed partial class SurveyorTrackGraph20
{
    internal sealed record BridgeLaneFit98(NativePortCurveState InitialCurve,List<NativePortCurveState> Rebuilds);

    internal (uint Knot, (uint Old, uint First, uint Second)[] Spans, Dictionary<uint,BridgeLaneFit98> LaneFit) SplitBridge98(
        uint handle, SurveyorNativeCoordinate position,
        SurveyorNativeKuid resource, SurveyorBridgePlan97f11 plan,
        Func<SurveyorNativeKuid, SurveyorBridgePlan97f11?> resolvePlan)
    {
        Position(position);
        MembershipTail();
        uint knot=uint.MaxValue;
        uint firstParent=uint.MaxValue, secondParent=uint.MaxValue;
        uint parentFlags=0;
        var spans=new List<(uint Old, uint First, uint Second)>();
        var madeLinks=new List<uint>();
        var madePoints=new List<uint>();
        var laneFit=new Dictionary<uint,BridgeLaneFit98>();
        Change((model,links,points)=>
        {
            var original=Link(model,handle);
            if(Tag(original)!=0x746b4272||Parents20(model).ContainsKey(handle))
                throw new InvalidOperationException("The selected bridge has a different native owner layout.");
            int labelEnd=CountOffset20(original);
            if(labelEnd!=SurveyorTrackWire98.EmptyLabelEnd(original,49))
                throw new InvalidOperationException("The selected bridge has a named native owner.");
            var members=Children20(original);
            if(members.Count!=plan.Offsets.Length)
                throw new InvalidOperationException("The bridge lanes differ from the original resource specification.");
            byte layer=original[48];
            parentFlags=NativeBytes.U32(original,44);
            // Original composite 0x60b698 carries fixed-height bit 0x10
            // forward on both replacement parents and on both carried lanes.
            if((parentFlags&~0x30u)!=plan.Flags)
                throw new InvalidOperationException("The bridge has an additional authored flag.");
            uint start=NativeBytes.U32(original,28),end=NativeBytes.U32(original,32);
            byte startSide=RemovePort(start,handle),endSide=RemovePort(end,handle);
            knot=AddPointRow97f11(model,points,position,layer);
            firstParent=Parent(start,knot,startSide,0);
            secondParent=Parent(knot,end,1,endSide);

            var firstChildren=new List<(uint Start,uint End,uint Link)>(members.Count);
            var secondChildren=new List<(uint Start,uint End,uint Link)>(members.Count);
            for(int lane=0;lane<members.Count;lane++)
            {
                var member=members[lane];
                var child=Link(model,member.Link);
                uint physicalStart=NativeBytes.U32(child,24),physicalEnd=NativeBytes.U32(child,28);
                bool followsTable=physicalStart==member.Start&&physicalEnd==member.End;
                bool againstTable=physicalStart==member.End&&physicalEnd==member.Start;
                if(!SurveyorTrackWire98.NewPlainStretch(child,parentFlags)||child[44]!=layer||
                    (!followsTable&&!againstTable)||
                    NativeBytes.U32(child,8)!=plan.Carried.Content||NativeBytes.U32(child,12)!=plan.Carried.PackedUser)
                    throw new InvalidOperationException("The selected carried lane has a different native owner layout.");
                // ANG1 0x60b698 internally flips a reversed old lane, then
                // issues both successor frames in the parent table's order.
                byte nearSide=RemovePort(member.Start,member.Link);
                byte farSide=RemovePort(member.End,member.Link);
                // 0x60b698 constructs every split knot at the parent point.
                // The carried centres move during the later bridge fit.
                uint childKnot=AddPointRow97f11(model,points,position,layer);
                bool straight=(NativeBytes.U32(child,40)&0x20u)!=0;
                uint first=AddStretchRow97f11(model,links,member.Start,childKnot,plan.Carried,layer,straight,nearSide,0);
                uint second=AddStretchRow97f11(model,links,childKnot,member.End,plan.Carried,layer,straight,1,farSide);
                PreserveLane(first,member.Start,childKnot);
                PreserveLane(second,childKnot,member.End);
                firstChildren.Add((member.Start,childKnot,first));
                secondChildren.Add((childKnot,member.End,second));
                spans.Add((member.Link,first,second));
                model.Links.Remove(member.Link);

                void PreserveLane(uint newHandle,uint a,uint b)
                {
                    var row=child.AsSpan(0,49).ToArray();
                    NativeBytes.U32(row,0,newHandle);
                    NativeBytes.U32(row,16,29);
                    NativeBytes.U32(row,24,a);
                    NativeBytes.U32(row,28,b);
                    NativeBytes.U32(row,45,0);
                    model.Links[newHandle]=row;
                }
            }
            SetChildren20(model,firstParent,firstChildren);
            SetChildren20(model,secondParent,secondChildren);
            model.Links.Remove(handle);
            FitBridgeKnots98(model,position,plan,firstParent,secondParent,resolvePlan,laneFit);
            madeLinks.AddRange(links);
            madePoints.AddRange(points);

            byte RemovePort(uint point,uint span)
            {
                MutablePoint(model,point);
                var row=Point(model,point);
                byte side=Ports(row).Single(port=>port.Handle==span).Group;
                Detach(row,span);
                return side;
            }
            uint Parent(uint a,uint b,byte aSide,byte bSide)
            {
                uint parent=_linkIds.Allocate(layer);
                links.Add(parent);
                // The original split creates fresh parent and lane records.
                // The original writer emits zero bytes for their empty labels.
                var row=new byte[54];
                original.AsSpan(0,53).CopyTo(row);
                NativeBytes.U32(row,0,parent);
                NativeBytes.U32(row,16,(uint)(row.Length-20));
                NativeBytes.U32(row,28,a);
                NativeBytes.U32(row,32,b);
                NativeBytes.U32(row,49,0);
                model.Links.Add(parent,row);
                Attach(Point(model,a),parent,aSide);
                Attach(Point(model,b),parent,bSide);
                return parent;
            }
        });
        _createdLinks.UnionWith(madeLinks);
        _createdPoints.UnionWith(madePoints);
        _createdBridges97f11[firstParent]=new(resource,plan.Carried,plan.Offsets.Length,parentFlags&~0x20u);
        _createdBridges97f11[secondParent]=new(resource,plan.Carried,plan.Offsets.Length,parentFlags&~0x20u);
        spans.Add((handle,firstParent,secondParent));
        return (knot,spans.ToArray(),laneFit);
    }

    internal static Func<uint, uint, bool> BridgeJunctionReopenProof98(byte[] original, byte[] current)
    {
        var direction = BridgeJunctionSplitDirectionProof98(original, current);
        return (previous, successor) => direction(previous, successor).HasValue;
    }

    internal static Func<uint, uint, bool?> BridgeJunctionSplitDirectionProof98(byte[] original, byte[] current)
    {
        if (VerifyUnchangedHighlandHistory98(original, current)) return (_, _) => null;
        // Null is an unproved successor. Otherwise report whether the
        // retained terminal changed physical start/end roles.
        var before = new Lazy<Model>(() => Read(original));
        var after = new Lazy<Model>(() => Read(current));
        var originalParents = new Lazy<Dictionary<uint, uint>>(() => Parents20(before.Value));
        var currentParents = new Lazy<Dictionary<uint, uint>>(() => Parents20(after.Value));
        return (previous, successor) =>
        {
            if (!originalParents.Value.TryGetValue(previous, out uint parent) ||
                !currentParents.Value.TryGetValue(successor, out uint next)) return null;
            var oldParent = Link(before.Value, parent);
            var newParent = Link(after.Value, next);
            var oldLane = Link(before.Value, previous);
            var newLane = Link(after.Value, successor);
            if (!SameResource(oldParent, newParent) || !SameResource(oldLane, newLane) ||
                DetachedLink98(oldLane) || DetachedLink98(newLane))
                return null;
            var oldLanes = Children20(oldParent);
            var newLanes = Children20(newParent);
            if (oldLanes.Count != newLanes.Count) return null;
            int lane = Array.FindIndex(oldLanes.ToArray(), member => member.Link == previous);
            uint oldStart = NativeBytes.U32(oldParent, 28), oldEnd = NativeBytes.U32(oldParent, 32);
            uint newStart = NativeBytes.U32(newParent, 28), newEnd = NativeBytes.U32(newParent, 32);
            if (lane < 0 || !OneTerminal(oldStart, oldEnd, newStart, newEnd, out bool parentReversed))
                return null;
            int nextLane = parentReversed ? newLanes.Count - 1 - lane : lane;
            if (newLanes[nextLane].Link != successor) return null;
            return OneTerminal(NativeBytes.U32(oldLane, 24), NativeBytes.U32(oldLane, 28),
                NativeBytes.U32(newLane, 24), NativeBytes.U32(newLane, 28), out bool laneReversed)
                ? laneReversed : null;

            static bool OneTerminal(uint a, uint b, uint x, uint y, out bool reversed)
            {
                reversed = a == y || b == x;
                int matches = (a == x ? 1 : 0) + (a == y ? 1 : 0) + (b == x ? 1 : 0) + (b == y ? 1 : 0);
                return matches == 1;
            }
        };

        static bool SameResource(byte[] before, byte[] after) =>
            before.AsSpan(4, 12).SequenceEqual(after.AsSpan(4, 12));
    }

    private void FitBridgeKnots98(Model model,SurveyorNativeCoordinate dividedAt,SurveyorBridgePlan97f11 plan,
        uint first,uint second,Func<SurveyorNativeKuid, SurveyorBridgePlan97f11?> resolvePlan,
        Dictionary<uint,BridgeLaneFit98> laneFit)
    {
        var sourceGeometry=_source20??throw new InvalidOperationException("Bridge editing requires source geometry.");
        sourceGeometry.InspectBridgeCurves98(Encode(model),(source,curves)=>
        {
            foreach(uint parent in new[]{first,second})
                foreach(var lane in Children20(Link(model,parent)))
                    laneFit.Add(lane.Link,new(curves.Build(lane.Link),[]));

            // The end of 0x60b698 issues a three-by-three cell query to 0x6165cc.
            // It visits intersecting owners in registry order, including neighboring
            // bridges whose carried knots can alter the new links' tangents.
            int splitX=(int)(dividedAt.X*.05f)+dividedAt.SectorX*36;
            int splitY=(int)(dividedAt.Y*.05f)+dividedAt.SectorY*36;
            foreach(var owner in source.Links.Values.Where(owner=>owner.Kind=="rBkt").OrderBy(owner=>owner.Id))
            {
                var bounds=curves.Build(owner.Id).Bounds;
                if(bounds.Empty!=0||bounds.MinX>splitX+1||bounds.MaxX<splitX-1||
                    bounds.MinY>splitY+1||bounds.MaxY<splitY-1)continue;
                var row=Link(model,owner.Id);
                var ownerPlan=owner.Id==first||owner.Id==second?plan:
                    resolvePlan(new SurveyorNativeKuid(NativeBytes.U32(row,8),NativeBytes.U32(row,12)));
                if(ownerPlan is null)continue;
                RefitBridgeLanes98(model,source,curves,owner,ownerPlan.Offsets, CaptureLane);
            }

            // 0x6165cc follows the link pass with an independent ascending
            // knot-registry pass. Read the post-fit coordinates in the same
            // cells. 0x5f86f0 writes Z without dispatching a lane refit.
            var projection = sourceGeometry.BuildSplitKnotProjection98(source);
            foreach (uint point in source.Knots.Keys.Order())
            {
                var row = Point(model, point);
                var position = SurveyorNativeCoordinate.Read(row, 24);
                int x = (int)(position.X * .05f) + position.SectorX * 36;
                int y = (int)(position.Y * .05f) + position.SectorY * 36;
                if (x < splitX - 1 || x > splitX + 1 || y < splitY - 1 || y > splitY + 1) continue;
                uint sector = (uint)(ushort)position.SectorX | ((uint)(ushort)position.SectorY << 16);
                float height = projection.RefreshSplitKnotHeight98(source, point, sector, position.X, position.Y, position.Z);
                uint heightWord = BitConverter.SingleToUInt32Bits(height);
                if (heightWord == NativeBytes.U32(row, 36)) continue;
                MutablePoint(model, point);
                NativeBytes.U32(Point(model, point), 36, heightWord);
            }

            void CaptureLane(byte[] row)
            {
                foreach(var port in Ports(row))
                    if(laneFit.TryGetValue(port.Handle,out var lane))
                        lane.Rebuilds.Add(curves.Build(port.Handle));
            }
        });
    }

    private void RefitBridgeLanes98(Model model,TrainzLab.Assets.AuthoredRouteData source,NativePortCurveCatalog curves,
        TrainzLab.Assets.AuthoredRouteLink owner,ReadOnlySpan<float> offsets,Action<byte[]>? trackRebuild=null)
    {
        var lanes=Children20(Link(model,owner.Id));
        if(offsets.Length!=lanes.Count||lanes.Count==0)return;
        Vector2 near=Normal(owner.Start),far=Normal(owner.End);
        for(int i=0;i<lanes.Count;i++)
        {
            var lane=lanes[i];
            MoveLaneKnot(lane.Start,owner.Start,near*offsets[i]);
            MoveLaneKnot(lane.End,owner.End,far*offsets[i]);
        }

        Vector2 Normal(uint knot)
        {
            // Native bridge fit 0x60cefc samples the first occupied port
            // through 0x5f1118 and 0x34964c at cubic parameter .01 or .99.
            uint incident=source.Knots[knot].Handles.First(source.Links.ContainsKey);
            var curve=curves.Build(incident).Curve??throw new InvalidDataException("Bridge endpoint has no native cubic.");
            var row=Link(model,incident);
            var tangent=curve.PlanarTangentAtParameter98(NativeBytes.U32(row,BaseOffset20(row)+4)==knot?.99f:.01f);
            return new(-tangent.Y,tangent.X);
        }

        void MoveLaneKnot(uint laneKnot,uint parentKnot,Vector2 shift)
        {
            MutablePoint(model,laneKnot);
            var row=Point(model,laneKnot);
            var anchor=SurveyorNativeCoordinate.Read(Point(model,parentKnot),24);
            var fitted=BridgeGuideGeometry97f11.OffsetKnot(anchor,shift);
            Position(fitted);
            fitted.Bytes().CopyTo(row,24);
            uint sector=(uint)(ushort)fitted.SectorX|((uint)(ushort)fitted.SectorY<<16);
            curves.MoveSurveyorKnot98(laneKnot,new(sector,new(fitted.X,fitted.Y,fitted.Z)));
            trackRebuild?.Invoke(row);
        }
    }
}
#endif
