#if TRAINZLAB_SURVEYOR_90S1
using System.Globalization;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.Backend20;
using TrainzLab.Engine.Surveyor.ManagedS1;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.SceneIntegration;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

public sealed partial class SurveyorEditorSession
{
    internal readonly record struct SplineInsertion98(uint Handle, SurveyorNativeCoordinate Position, Vector2 Normal);
    internal readonly record struct SplineAttachment98(SurveyorS1Source Source,uint Id,uint Handle,float Distance,
        bool Forward,SurveyorNativeCoordinate Position,SurveyorNativeKuid Asset,float? JunctionHeight=null)
    {
        public float? TracksideHeight { get; init; }
    }
    private Dictionary<string,uint>? _originalTracksideWords98;

    private static Vector3 SplinePosition98(SurveyorSourcePacket20 packet,uint handle,float arc)
        => SplineSampler98(packet,handle)(arc);

    private static Func<float,Vector3> SplineSampler98(SurveyorSourcePacket20 packet,uint handle,bool nativeArc=false)
    {
        var state=packet.NativeCurves[handle];
        var curve=state.Cache.SamplingCurve();
        return arc=>
        {
            var local=curve.PositionAt(nativeArc?arc:curve.Length*(arc/state.TraversalLength));
            uint sector=state.Sector;
            if(packet.Projection is { } projection)local=projection.Projection.Project(handle,ref sector,local,out _);
            return new Vector3((short)sector*720f+local.X,local.Z,-((short)(sector>>16)*720f+local.Y));
        };
    }

    private SplineInsertion98? SplineInsertionAt98(SurveyorWorldRay ray,uint picked)
    {
        var packet=_routeTrack18.CurrentSource20!;
        if(packet.Source?.CompositeParents.TryGetValue(picked,out uint parent)==true)picked=parent;
        if(!packet.NativeCurves.TryGetValue(picked,out var state)||!(state.TraversalLength>=4))return null;
        ray=ray.Normalized();
        float length=state.TraversalLength,best=0,score=float.PositiveInfinity;
        int samples=Math.Max(16,(int)MathF.Ceiling(length));
        float spacing=length/samples;
        var sample=SplineSampler98(packet,picked);
        float Score(float arc)
        {
            Vector3 offset=sample(arc)-ray.Origin;
            return (offset-ray.Direction*Vector3.Dot(offset,ray.Direction)).LengthSquared;
        }
        for(int i=0;i<=samples;i++)
        {
            float candidate=i*spacing,next=Score(candidate);
            if(next<score){best=candidate;score=next;}
        }
        for(int step=0;step<12;step++)
        {
            spacing*=.5f;
            float left=Math.Max(0,best-spacing),right=Math.Min(length,best+spacing);
            float leftScore=Score(left),rightScore=Score(right);
            if(leftScore<score&&leftScore<=rightScore){best=left;score=leftScore;}
            else if(rightScore<score){best=right;score=rightScore;}
        }
        if(best<2||length-best<2)return null;
        Vector3 at=sample(best);
        var tangent=state.Cache.SamplingCurve().PlanarTangentAt(best);
        var normal=new Vector2(-tangent.Y,tangent.X);
        if(!(normal.LengthSquared>0))return null;
        return new(picked,Native97(at),normal.Normalized());
    }

    private SplineAttachment98[] SplineAttachments98(IReadOnlyCollection<uint> spans,bool bridgeJunctions=false,bool stockJunctions=false)
    {
        var result=new List<SplineAttachment98>();
        _route.AppendSplineAttachments98(spans, bridgeJunctions, result, stockJunctions);
        _session.AppendSplineAttachments98(spans, bridgeJunctions, result, stockJunctions);
        return result.ToArray();
    }

    private void RebindSplineAttachments98(SurveyorSourcePacket20 before,SurveyorSourcePacket20 after,
        SplineAttachment98[] attachments,(uint Old,uint First,uint Second)[] replacements,
        IReadOnlyDictionary<uint,SurveyorTrackGraph20.BridgeLaneFit98>? laneFit)
    {
        var spans=replacements.ToDictionary(span=>span.Old);
        foreach(var group in attachments.GroupBy(row=>row.Source))
        {
            var updates=new List<(uint Id,uint Handle,float Distance,SurveyorNativeCoordinate Position)>();
            Dictionary<uint, bool>? reversedFacings = null;
            foreach(var actor in group)
            {
                var span=spans[actor.Handle];
                float original=before.NativeCurves[span.Old].TraversalLength;
                float first=after.NativeCurves[span.First].TraversalLength,second=after.NativeCurves[span.Second].TraversalLength;
                if(!(original>0&&first>0&&second>0&&float.IsFinite(actor.Distance)))
                    throw new InvalidOperationException("An attachment has no valid authored distance.");
                float originalArc=actor.Forward?actor.Distance:original-actor.Distance;
                (bool First,float Distance) coordinate;
                NativePortCurveState? poseCurve=null;
                bool forward = actor.Forward;
                if(laneFit is not null&&laneFit.TryGetValue(span.First,out var firstFit)&&
                    laneFit.TryGetValue(span.Second,out var secondFit))
                {
                    if (SplitChangesDirection98(before, after, span))
                    {
                        // 0x5fd8f0 complements the TrackCoordinate direction
                        // without changing the old endpoint-relative distance.
                        forward = !forward;
                        (reversedFacings ??= new()).Add(actor.Id, forward);
                    }
                    var split=SplitCompositeAttachment98(original,firstFit,secondFit,actor.Distance,forward);
                    coordinate=(split.First,split.Distance);
                    poseCurve=split.PoseCurve;
                }
                else coordinate=SplitAttachmentDistance98(original,first,second,actor.Distance,actor.Forward);
                bool firstHalf=coordinate.First;
                uint next=firstHalf?span.First:span.Second;
                float length=firstHalf?first:second;
                if(next==actor.Handle&&BitConverter.SingleToInt32Bits(coordinate.Distance)==BitConverter.SingleToInt32Bits(actor.Distance))
                    continue;
                SurveyorNativeCoordinate position;
                if(poseCurve is not null&&TryOriginalTracksideOffset98(actor.Asset,out float offset))
                    position=CompositeTracksidePoseCore98(before,after,actor,next,poseCurve,coordinate.Distance,
                        offset,null,forward);
                else
                {
                    float local=forward?coordinate.Distance:length-coordinate.Distance;
                    Vector3 from=SplinePosition98(before,span.Old,Math.Clamp(originalArc,0,original));
                    Vector3 to=SplinePosition98(after,next,local);
                    Vector3 pose=SurveyorSourcePacketView96.World(actor.Position);
                    position=Native97(pose+(to-from));
                }
                LoadedPosition(position);
                updates.Add((actor.Id,next,coordinate.Distance,position));
            }
            if(updates.Count!=0)group.Key.ApplySplineAttachments98(updates,
                bridgeJunctions: laneFit is not null, bridgeSplits: laneFit is null ? null : spans,
                splitFacings: reversedFacings);
        }
    }

    private bool TryOriginalTracksideOffset98(SurveyorNativeKuid asset,out float offset)
    {
        if (_actualScene18.Assets.LocalAddons98.Trackside.TryGetValue(asset, out var local) &&
            local.Template.InstalledOffset98 is float authored)
        {
            offset = authored;
            return true;
        }
        if(asset==new SurveyorNativeKuid(28155,46415))
        {
            // The Outback MOJunction runtime's lateral offset is binary32 0x40066666.
            offset=2.1f;
            return true;
        }
        if(_originalTracksideWords98 is null)
        {
            string catalog=Path.Combine(_actualScene18.Assets.AssetsDir,"catalog");
            const string name="surveyor-trackside-offsets98.json";
            string path=Path.Combine(catalog,"surveyor",name);
            if(!File.Exists(path))path=Path.Combine(catalog,name);
            _originalTracksideWords98=File.Exists(path)
                ?JsonSerializer.Deserialize<Dictionary<string,uint>>(File.ReadAllBytes(path))??new()
                :new();
        }
        int user=unchecked((int)(asset.PackedUser<<7))>>7;
        string identity=string.Create(CultureInfo.InvariantCulture,$"{user}:{asset.Content}:{asset.Version}");
        if(!_originalTracksideWords98.TryGetValue(identity,out uint word))
        {
            offset=0;
            return false;
        }
        offset=BitConverter.UInt32BitsToSingle(word);
        return float.IsFinite(offset);
    }

    private static SurveyorNativeCoordinate CompositeTracksidePose98(SurveyorSourcePacket20 before,
        SurveyorSourcePacket20 after,SplineAttachment98 actor,uint handle,NativePortCurveState movedCurve,float distance,float side)
        => CompositeTracksidePoseCore98(before, after, actor, handle, movedCurve, distance, side, null);

    private static SurveyorNativeCoordinate CompositeTracksidePoseCore98(SurveyorSourcePacket20 before,
        SurveyorSourcePacket20 after,SplineAttachment98 actor,uint handle,NativePortCurveState movedCurve,float distance,float side,
        float? authoredHeight,bool? forwardOverride = null)
    {
        // The position uses the full arc-cache length (0x5ef244). The
        // reverse-facing offset direction uses the traversal length (0x5eeda0).
        bool forward = forwardOverride ?? actor.Forward;
        var center=Center(after,handle,movedCurve,distance,forward,out uint sector);
        float height=actor.JunctionHeight??authoredHeight??
            (actor.Position.Z-Center(before,actor.Handle,before.NativeCurves[actor.Handle],actor.Distance,actor.Forward,out _).Z);
        float arc=forward?distance:movedCurve.TraversalLength-distance;
        var tangent=movedCurve.Cache.SamplingCurve().PlanarTangentAt(arc);
        if(!forward)tangent=-tangent;
        float square=tangent.Y*tangent.Y+tangent.X*tangent.X+0f;
        if(square!=0f)
        {
            float magnitude=square*(1f/MathF.Sqrt(square));
            if(magnitude>0)tangent=new(tangent.X/magnitude,tangent.Y/magnitude,0);
        }
        var native=SurveyorNativeCoordinate.FromLocal((short)sector,(short)(sector>>16),center.X,center.Y,center.Z+height);
        return BridgeGuideGeometry97f11.OffsetKnot(native,new(side*tangent.Y,-side*tangent.X));

        static Vector3 Center(SurveyorSourcePacket20 input,uint span,NativePortCurveState state,
            float offset,bool forward,out uint sector)
        {
            var curve=state.Cache.SamplingCurve();
            var position=curve.PositionAt(forward?offset:curve.Length-offset);
            sector=state.Sector;
            return input.Projection is { } projector
                ?projector.Projection.Project(span,ref sector,position,out _):position;
        }
    }

    private static (bool First,float Distance,NativePortCurveState PoseCurve) SplitCompositeAttachment98(float original,
        SurveyorTrackGraph20.BridgeLaneFit98 first,SurveyorTrackGraph20.BridgeLaneFit98 second,float distance,bool forward)
    {
        // Composite 0x60b698 takes the unscaled old lane arc. Its earlier
        // attachment rescale targets the parent bridge, not the carried lane.
        float arc=forward?distance:original-distance;
        float firstLength=first.InitialCurve.TraversalLength;
        bool firstHalf=arc<firstLength;
        var lane=firstHalf?first:second;
        float local=firstHalf?Math.Max(0,arc):Math.Min(arc-firstLength,second.InitialCurve.TraversalLength);
        float stored=forward?local:lane.InitialCurve.TraversalLength-local;

        // 0x60525c starts with a negative, uninitialized attachment length.
        // The first rebuild establishes its baseline. Before testing the
        // distance tolerance, each subsequent invalidation refreshes attached
        // poses via the receiver's +0x104 service. The actor can keep its exact
        // distance and still move by the new curve's pose.
        for(int i=1;i<lane.Rebuilds.Count;i++)
        {
            var rebuilt=lane.Rebuilds[i];
            float previous=lane.Rebuilds[i-1].TraversalLength,next=rebuilt.TraversalLength;
            if(!(previous>0&&next>0))throw new InvalidOperationException("Bridge fit produced an invalid carried length.");
            float adjusted=stored*(next/previous);
            if(MathF.Abs(adjusted-stored)>=.001f)
                stored=adjusted;
        }
        return (firstHalf,stored,lane.Rebuilds.LastOrDefault()??lane.InitialCurve);
    }

    private static (bool First,float Distance) SplitAttachmentDistance98(float original,float first,float second,
        float distance,bool forward)
    {
        // 0x5fd984 scales the prior TrackCoordinate. 0x4b9788 rejects
        // same-owner moves below the original 0.001 m receiver tolerance.
        float scaled=distance*((first+second)/original);
        if(MathF.Abs(scaled-distance)<.001f)scaled=distance;
        float remaining=scaled-(forward?first:second);
        if(forward)
            return remaining>0 ? (false,MathF.Min(remaining,second)) : (true,Math.Clamp(scaled,0,first));
        return remaining>=0 ? (true,MathF.Min(remaining,first)) : (false,Math.Clamp(scaled,0,second));
    }

    private void ApplyTypedJunctionSplit98(SurveyorSourcePacket20 before, SurveyorSourcePacket20 after,
        (uint Old, uint First, uint Second)[] replacements)
    {
        if (_junctionRecovery28 is null) return;
        var split = replacements.ToDictionary(span => span.Old);
        foreach (var frame in _junctionRecovery28.Current28())
        {
            if (!split.TryGetValue(frame.Handle, out var span)) continue;
            bool reversed = SplitChangesDirection98(before, after, span);
            // Zero starts at the facing end and full length reaches the
            // opposite end. A reversed split inverts both reference axes.
            bool wasAtEnd = (frame.DistanceBits != 0) == frame.Forward;
            bool atEnd = wasAtEnd ^ reversed;
            bool forward = frame.Forward ^ reversed;
            uint next = atEnd ? span.Second : span.First;
            if (next == frame.Handle) continue;
            Destination(frame.Session, frame.Layer);
            var pose = JunctionPose28(next, atEnd, forward);
            uint distance = frame.DistanceBits == 0 ? 0u :
                BitConverter.SingleToUInt32Bits(after.NativeCurves[next].TraversalLength);
            Source(frame.Session).ReattachJunctionAfterSplit98(frame.Id, pose.Position, pose.Yaw, distance, next, forward);
        }
    }

    private static bool SplitChangesDirection98(SurveyorSourcePacket20 before, SurveyorSourcePacket20 after,
        (uint Old, uint First, uint Second) span)
    {
        var old = before.Links[span.Old];
        var first = after.Links[span.First];
        var second = after.Links[span.Second];
        if (span.First != span.Second && first.End == second.Start)
        {
            if (first.Start == old.Start && second.End == old.End) return false;
            if (first.Start == old.End && second.End == old.Start) return true;
        }
        throw new InvalidDataException("Split does not retain the original outer span endpoints.");
    }

    internal uint SplitSpline98(SplineInsertion98 placement)
    {
        Ready(false);
        uint handle=placement.Handle;
        CheckStretchEditable96(handle);
        var before=_routeTrack18.CurrentSource20!;
        var link=before.Links[handle];
        var children=_routeTrack18.AssemblyHandles20(handle);
        foreach(uint member in children)
            if(TrackCarriesTrain96(member))
                throw new InvalidOperationException("A placed train stands on this spline.");
        var attachments=SplineAttachments98(children, bridgeJunctions: link.Kind == "rBkt");
        uint knot=uint.MaxValue;
        LoadedPosition(placement.Position);
        AuthorJunctionTrack27("Insert spline point",()=>
        {
            (uint Old,uint First,uint Second)[] changes;
            Dictionary<uint,SurveyorTrackGraph20.BridgeLaneFit98>? laneFit=null;
            if(link.Kind=="rBkt")
            {
                var key=link.Kuid.Split(':');
                var culture=System.Globalization.CultureInfo.InvariantCulture;
                var resource=new SurveyorNativeKuid(uint.Parse(key[1],culture),unchecked((uint)int.Parse(key[0],culture)));
                var plan=BridgeAuthoringPlan97f11(resource)??throw new InvalidOperationException("The bridge lacks its carried-lane specification.");
                (knot,changes,laneFit)=_routeTrack18.SplitBridge98(handle,placement.Position,resource,plan,
                    BridgeAuthoringPlan97f11);
            }
            else
            {
                var first=_routeTrack18.SplitPlainStretch98(handle,placement.Position);
                knot=first.Knot;
                changes=[(handle,handle,first.Second)];
            }
            ApplyTypedJunctionSplit98(before,_routeTrack18.CurrentSource20!,changes);
            RebindSplineAttachments98(before,_routeTrack18.CurrentSource20!,attachments,changes,laneFit);
        });
        return knot;
    }

    internal bool TryInsertSpline98(SurveyorWorldRay ray)
    {
        uint? picked=PickTrackStretch20(ray);
        if(picked is null||SplineInsertionAt98(ray,picked.Value) is not { } placement)return false;
        SplitSpline98(placement);
        return true;
    }

    // ANG1 0x41e3c0 ranks projected samples. 0x4164d4 refines only the
    // winning owner, so a nearby point on another track cannot replace it.
    internal (uint Owner,float Arc)? PickProjectedSpline98(Vector3 query,Vector3 eye,
        Func<Vector3,Vector2?> project,IEnumerable<uint> owners)
        => PickProjectedSplineCore98(query,eye,project,owners,false,0);

    private (uint Owner,float Arc)? PickProjectedSplineCore98(Vector3 query,Vector3 eye,
        Func<Vector3,Vector2?> project,IEnumerable<uint> owners,bool includeCarried,float tracksideOffset)
    {
        if (project(query) is not { } pointer) return null;
        var packet = _routeTrack18.CurrentSource20!;
        (uint Owner,float Arc)? best = null;
        float bestScreen = 0;
        foreach (uint handle in owners)
        {
            if (!packet.NativeCurves.TryGetValue(handle,out var state) || state.TraversalLength <= 0 ||
                !includeCarried && packet.Source!.CompositeParents.ContainsKey(handle) || !HandleVisible20(handle)) continue;
            var sample = SplineSampler98(packet,handle,nativeArc:true);
            var curve = tracksideOffset == 0 ? null : state.Cache.SamplingCurve();
            for (float arc=0;arc<state.TraversalLength;)
            {
                var point = sample(arc);
                if (curve is not null)
                {
                    var tangent = curve.PlanarTangentAt(arc);
                    float squareTangent = tangent.Y * tangent.Y + tangent.X * tangent.X;
                    if (squareTangent > 0)
                    {
                        float magnitude = squareTangent * (1f / MathF.Sqrt(squareTangent));
                        point += new Vector3(tracksideOffset * (tangent.Y / magnitude),0,tracksideOffset * (tangent.X / magnitude));
                    }
                }
                var delta = point - eye;
                float range = delta.Z*delta.Z + delta.X*delta.X + delta.Y*delta.Y;
                float square = float.PositiveInfinity;
                if (project(point) is { } screen)
                {
                    var offset = screen - pointer;
                    square = offset.Y*offset.Y + offset.X*offset.X;
                    float limit = best.HasValue ? bestScreen : range < 250000f ? .0009f : .0001f;
                    if (square < limit)
                    {
                        best = (handle,arc);
                        bestScreen = square;
                    }
                }
                arc += square < .0225f || range < 2500f ? .25f : 2f;
            }
        }
        if (best is not { } selected) return null;
        var winner = SplineSampler98(packet,selected.Owner,nativeArc:true);
        float closest = 10f;
        for (float arc=0;arc<packet.NativeCurves[selected.Owner].TraversalLength;arc+=.25f)
        {
            var delta = winner(arc) - query;
            float square = delta.Z*delta.Z + delta.X*delta.X + delta.Y*delta.Y;
            float distance = square > 0 ? square * (1f / MathF.Sqrt(square)) : 0f;
            if (distance < closest)
            {
                closest = distance;
                selected.Arc = arc;
            }
        }
        return selected;
    }

    internal bool TryInsertSplineFromView98(SurveyorWorldRay ray,Vector3? ground,Camera? camera,Vector2 viewport)
        => TryInsertSplineFromView98(ray,ground,camera,viewport,null);

    internal bool TryInsertSplineFromView98(SurveyorWorldRay ray,Vector3? ground,Camera? camera,Vector2 viewport,bool? track)
    {
        bool InsertAtRay()
        {
            if (track is null) return TryInsertSpline98(ray);
            if (PickSplineToolStretch98(ray,track) is not uint owner || SplineInsertionAt98(ray,owner) is not { } placement)
                return false;
            SplitSpline98(placement);
            return true;
        }
        if (ground is not { } query || camera is null || viewport.X<=0 || viewport.Y<=0)
            return InsertAtRay();
        var packet = _routeTrack18.CurrentSource20!;
        var owners = track is bool scope
            ? packet.NativeCurves.Keys.Where(handle => SplineSpanMatchesScope98(handle,scope))
            : packet.NativeCurves.Keys;
        if (ProjectedSplineAtView98(query,camera,viewport,owners) is not { } pick)
            return InsertAtRay();
        if (pick.Arc<2 || packet.NativeCurves[pick.Owner].TraversalLength-pick.Arc<2) return false;
        var position = SplineSampler98(packet,pick.Owner,nativeArc:true)(pick.Arc);
        SplitSpline98(new(pick.Owner,Native97(position),Vector2.Zero));
        return true;
    }

    internal (uint? Knot, SplineInsertion98? Insertion) FindPlainRailAddHost98(Vector3 query, Camera camera,
        Vector2 viewport, SurveyorNativeKuid resource, uint? start, uint? startHost)
    {
        // Add's original knot miss and the explicit Insert tool share the
        // projected span finder. Original Add verifies the spline type before
        // reusing an endpoint or invoking the Insert virtual for the winner.
        if (viewport.X<=0 || viewport.Y<=0 || SplineAsset96(resource) is not { Class: "rail", IsTunnelSnap98: false } asset ||
            BridgeAuthoringPlan97f11(resource) is not null) return default;
        var packet = _routeTrack18.CurrentSource20!;
        if (packet.Source is not { } source) return default;
        // A bridge or scenery owner can overlap the projected rail. Track Add
        // can only join compatible plain rail, so rank those spans directly.
        var eligible = packet.Links.Values.Where(link=>link.Kind=="tSkt" &&
            !source.CompositeParents.ContainsKey(link.Id) && !packet.ExternallyRendered.Contains(link.Id) &&
            _actualScene18.Assets.SplineAssets.TryGetValue(link.Kuid,out var host) && host.Class=="rail" &&
            !host.IsTunnelSnap98 && SplineSnapResourcesMatch98(asset,host)).Select(link=>link.Id);
        if (ProjectedSplineAtView98(query,camera,viewport,eligible) is not { } pick) return default;
        var link = packet.Links[pick.Owner];
        float length = packet.NativeCurves[pick.Owner].TraversalLength;
        if (pick.Arc < 2f || length-pick.Arc < 2f)
        {
            // Original 0x5ee6f4 chooses the starting endpoint at midpoint ties.
            uint knot = pick.Arc > length * .5f ? link.End : link.Start;
            return CanSnapSpline98(knot,asset) ? (knot,null) : default;
        }
        // Completion 0x48da98/0x48dac4 checks both endpoints before asking
        // Insert. A fixed stretch refuses its Insert virtual at 0x45e7d4.
        if ((link.Flags & 4u) != 0 || link.Id == startHost || link.Start == start || link.End == start)
            return default;
        var position = SplineSampler98(packet,pick.Owner,nativeArc:true)(pick.Arc);
        return (null,new SplineInsertion98(pick.Owner,Native97(position),Vector2.Zero));
    }

    private (uint Owner,float Arc)? ProjectedSplineAtView98(Vector3 query,Camera camera,Vector2 viewport,
        IEnumerable<uint>? owners = null)
    {
        var matrix = camera.ViewMatrix * camera.ProjectionMatrix(viewport.X/viewport.Y);
        Vector2? Project(Vector3 point)
        {
            var clip = Vector4.TransformRow(new Vector4(point,1),matrix);
            if (clip.W<=0) return null;
            float x=(1+clip.X/clip.W)*.5f, y=(1-clip.Y/clip.W)*.5f;
            return x is >0 and <1 && y is >0 and <1 ? new Vector2(x,y) : null;
        }
        return PickProjectedSpline98(query,camera.Position,Project,owners??_routeTrack18.CurrentSource20!.NativeCurves.Keys);
    }
}
#endif
