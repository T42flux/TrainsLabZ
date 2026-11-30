#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TrainzLab.Engine.Surveyor.SceneIntegration;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;
public sealed partial class SurveyorEditorSession
{
    public SurveyorJunctionFrame28 ReadJunctionActor28(SurveyorActorKey key)
    {
        Ready(false);return (_junctionRecovery28??throw new InvalidOperationException(JunctionFactoryStatus27)).Current28().SingleOrDefault(f=>f.Session==key.Session&&f.Id==key.Id)
            ??throw new NotSupportedException("Actor is not owned by the exact typed bOnj constructor/provider: "+key);
    }
    public void DeleteJunction28(SurveyorActorKey key)
    {
        Ready();var actor=ReadJunctionActor28(key);Destination(key.Session,actor.Layer);
        AuthorJunctionTrack27("Retire typed native Junction",() =>
        {
            Source(key.Session).DeleteJunction28(key.Id);
            if (Selection == new SurveyorEditorActor(key.Session,key.Id)) Selection = null;
        });
    }
    private SurveyorActorKey[] JunctionRetirements28(IReadOnlySet<uint> handles,uint? onlyPoint=null)
    {
        var packet=_routeTrack18.CurrentSource20??throw new InvalidOperationException("Actual current native graph is missing.");
        var native=packet.Source??(packet.Links.Count==0?TrainzLab.Assets.AuthoredRouteData.Empty97f1:throw new InvalidOperationException("Actual source knot controls are missing."));
        foreach(var original in _junctionRecovery28?.Protected28()??Array.Empty<SurveyorProtectedJunction28>())
        {
            if(!packet.NativeCurves.TryGetValue(original.Handle,out var curve)||!NativeJunctionDisplay.TryResolveKnot(native,original.Handle,BitConverter.UInt32BitsToSingle(original.DistanceBits),original.Forward,curve.TraversalLength,out uint knot))throw new InvalidDataException("Protected original junction has unresolved source attachment: "+original.Id);
            if(onlyPoint is{}selected&&knot!=selected)continue;
            var ports=_routeTrack18.PointPorts20(knot);
            if(handles.Contains(original.Handle)||ports.Count(p=>!handles.Contains(p.Handle))<3&&ports.Any(p=>handles.Contains(p.Handle)))
            {
                Destination(original.Session,original.Layer);
                throw new NotSupportedException("Track retirement would remove a protected original junction/script/radius owner: "+original.Id);
            }
        }
        var result=new List<SurveyorActorKey>();
        foreach(var item in _junctionActors27)
        {
            var actor=item.Value;if(onlyPoint is{}point&&actor.Knot!=point)continue;
            var ports=_routeTrack18.PointPorts20(actor.Knot);
            if(!handles.Contains(actor.Handle)&&!(ports.Any(p=>handles.Contains(p.Handle))&&ports.Count(p=>!handles.Contains(p.Handle))<3))continue;
            Destination(item.Key.Session,actor.Layer);_=ReadJunctionActor28(item.Key);result.Add(item.Key);
        }
        return result.ToArray();
    }
    private void RequireNoOrphanTrackside09(IReadOnlySet<uint> spans)
    {
        if (spans.Count != 0 && SplineAttachments98(spans).Length != 0)
            throw new InvalidOperationException("Move or remove the attached trackside objects before deleting this track.");
    }

    private void DeleteTrackWithJunctions28(uint handle,bool removeOrphanEndpoints)
    {
        Ready();CheckStretchEditable96(handle);var closure=_routeTrack18.AssemblyHandles20(handle).ToHashSet();
        RequireNoOrphanTrackside09(closure);
        var retire=JunctionRetirements28(closure);
        AuthorJunctionTrack27("Retire native track and dependent Junction owners",()=>
        {foreach(var key in retire)Source(key.Session).DeleteJunction28(key.Id);_routeTrack18.DeleteStretch(handle,removeOrphanEndpoints);});
    }
    private void DeleteTrackPointWithJunctions28(uint point,bool deleteConnected,bool removeOtherOrphans,byte layer)
    {
        Ready();Destination(layer>=128,layer);RequireUnoccupiedSplineMove98(point);PointEditable20(point);
        var ports=_routeTrack18.PointPorts20(point);if(ports.Count>0&&!deleteConnected)throw new InvalidOperationException("Explicitly select connected native track retirement.");
        var closure=ports.SelectMany(p=>_routeTrack18.AssemblyHandles20(p.Handle)).ToHashSet();
        RequireNoOrphanTrackside09(closure);
        var retire=JunctionRetirements28(closure);
        AuthorJunctionTrack27("Retire native point/assemblies and dependent Junction owners",()=>
        {foreach(var key in retire)Source(key.Session).DeleteJunction28(key.Id);_routeTrack18.DeletePoint20(point,deleteConnected,removeOtherOrphans);});
    }
    private uint DisconnectTrackWithJunctions28(uint handle,uint point,byte layer)
    {
        Ready();RequireUnoccupiedSplinePoint98(point);TrackEditable18(handle);PointEditable20(point);Destination(layer>=128,layer);var retire=JunctionRetirements28(new HashSet<uint>{handle},point);uint created=uint.MaxValue;
        AuthorJunctionTrack27("Disconnect native track and retire affected Junction",()=>
        {foreach(var key in retire)Source(key.Session).DeleteJunction28(key.Id);created=_routeTrack18.DisconnectEndpoint(handle,point,layer);});return created;
    }
}
#endif
