#if TRAINZLAB_SURVEYOR_90S1
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.TrainAuthoring;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

public sealed partial class SurveyorEditorSession
{
    private readonly record struct RailInterval98(int Edge,float Minimum,float Maximum);

    internal void RequireUnoccupiedSplinePoint98(uint point)
    {
        var incident=_routeTrack18.PointDependencyHandles20(point);
        RequireUnoccupiedSplines98(incident);
    }

    private void RequireUnoccupiedSplineMove98(uint point)
    {
        var links=_routeTrack18.CurrentSource20!.Links;
        var neighbors=_routeTrack18.PointPorts20(point).Select(port=>
        {
            var link=links[port.Handle];
            return link.Start==point?link.End:link.Start;
        }).Distinct();
        RequireUnoccupiedSplines98(_routeTrack18.PointDependencyHandles20(point)
            .Concat(neighbors.SelectMany(_routeTrack18.PointDependencyHandles20)));
    }

    internal void RequireUnoccupiedSplineStretch98(uint handle)
    {
        var link=_routeTrack18.CurrentSource20!.Links[handle];
        var affected=_routeTrack18.AssemblyHandles20(handle)
            .Concat(_routeTrack18.PointDependencyHandles20(link.Start))
            .Concat(_routeTrack18.PointDependencyHandles20(link.End));
        RequireUnoccupiedSplines98(affected);
    }

    private void RequireUnoccupiedSplines98(IEnumerable<uint> handles)
    {
        if(_nativeTrains93 is null)return;
        var affected=handles.Select(handle=>unchecked((int)handle)).ToHashSet();
        if(affected.Count==0)return;
        var route=_trainRoute93?.Route;
        foreach(var train in _nativeTrains93.Trains)
        foreach(var vehicle in train.Vehicles)
        {
            bool occupied=affected.Contains(vehicle.Coordinate.Edge);
            if(!occupied&&route is not null&&_trainModels93 is not null&&
                _trainModels93.TryGetValue($"{vehicle.Resource.User}:{vehicle.Resource.Content}",out var model))
                occupied=Footprint98(route,vehicle.Coordinate,model.Offsets).Any(part=>affected.Contains(part.Edge));
            if(occupied)throw new InvalidOperationException("A train occupies this spline. Move the train before editing the spline.");
        }
    }

    private void RequireUnoccupiedTrainPlacement98(IReadOnlyList<NativeTrainVehicleEdit93> edits,
        IReadOnlyList<SurveyorNativeKuid> resources,NativeEditorTrainKey93? replaced=null,int? replacedOrdinal=null)
    {
        if (!UnoccupiedTrainPlacement98(edits, resources, replaced, replacedOrdinal))
            throw new InvalidOperationException("A train already occupies that rail position.");
    }

    private bool UnoccupiedTrainPlacement98(IReadOnlyList<NativeTrainVehicleEdit93> edits,
        IReadOnlyList<SurveyorNativeKuid> resources,NativeEditorTrainKey93? replaced,int? replacedOrdinal)
    {
        var route=_trainRoute93!.Route;
        var proposed=new Dictionary<int,List<RailInterval98>>();
        for(int i=0;i<edits.Count;i++)
        {
            if(!_trainModels93!.TryGetValue($"{resources[i].User}:{resources[i].Content}",out var model))
                throw new InvalidDataException("The new vehicle has no authored rail clearance.");
            foreach(var part in Footprint98(route,edits[i].Coordinate,model.Offsets))
            {
                if(!proposed.TryGetValue(part.Edge,out var entries))proposed.Add(part.Edge,entries=new());
                entries.Add(part);
            }
        }
        foreach(var train in NativeTrains93)
        {
            if(replaced==train.Key&&replacedOrdinal is null)continue;
            foreach(var vehicle in train.Vehicles)
            {
                if(replaced==train.Key&&vehicle.Ordinal==replacedOrdinal)continue;
                if(_trainModels93!.TryGetValue($"{vehicle.Resource.User}:{vehicle.Resource.Content}",out var model))
                {
                    foreach(var part in Footprint98(route,vehicle.Coordinate,model.Offsets))
                        if(proposed.TryGetValue(part.Edge,out var rows)&&
                            rows.Any(row=>row.Minimum<part.Maximum&&part.Minimum<row.Maximum))
                            return false;
                }
                else if(proposed.TryGetValue(vehicle.Coordinate.Edge,out var rows)&&
                    route.TryLength(vehicle.Coordinate.Edge,out float length))
                {
                    float at=vehicle.Coordinate.Flipped?vehicle.Coordinate.Distance:length-vehicle.Coordinate.Distance;
                    if(rows.Any(row=>row.Minimum<at&&at<row.Maximum))
                        return false;
                }
            }
        }
        return true;
    }

    // Compare distances only within the very same rail owner. Nearby parallel
    // lines and bridge decks are independent, even at coincident world points.
    private static IEnumerable<RailInterval98> Footprint98(INativeTrackRoute route,
        NativeTrackCoordinate centre,NativeVehicleTrackOffsets offsets)
    {
        foreach(var part in Walk(centre,offsets.FrontCoupler))yield return part;
        foreach(var part in Walk(centre,-offsets.RearCoupler))yield return part;

        IEnumerable<RailInterval98> Walk(NativeTrackCoordinate point,float offset)
        {
            bool forward=offset>0;
            float remaining=MathF.Abs(offset);
            for(int crossing=0;remaining>0&&crossing<65536;crossing++)
            {
                if(!route.TryLength(point.Edge,out float length)||!(length>0))yield break;
                float at=Math.Clamp(point.Distance,0f,length);
                float travel=MathF.Min(remaining,forward?length-at:at);
                if(travel>0)
                {
                    float end=forward?at+travel:at-travel;
                    float a=point.Flipped?at:length-at,b=point.Flipped?end:length-end;
                    yield return new(point.Edge,MathF.Min(a,b),MathF.Max(a,b));
                }
                remaining-=travel;
                if(remaining<=0||!route.TryContinue(point,forward,out int next,out bool flipped)||
                    !route.TryLength(next,out float nextLength)||!(nextLength>0))yield break;
                point=new(next,forward?0f:nextLength,flipped);
            }
        }
    }
}
#endif
