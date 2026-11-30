namespace TrainzLab.Engine;

/// <summary>0x56d004 placement membership/span/clearance policy. Raw vehicle
/// specifications, ordered members and train identities are owning inputs.
/// This is separate from movement-limit scanning and manager admission.</summary>
public sealed class NativePlacementClearance(INativeTrackRoute route,
    NativeTrackObjectIterator iterator,
    IReadOnlyDictionary<string,NativePlacementClearance.Vehicle> vehicles,
    IReadOnlyDictionary<string,ulong> classifications,
    IReadOnlyDictionary<int,NativeTrackObjectIterator.Node> nodes,
    IReadOnlyDictionary<uint,NativePlacementClearance.Boundary> boundaries)
{
    public readonly record struct Vehicle(NativeTrackCoordinate Coordinate,bool HasRegistry,
        uint TrainIdentity,float FrontSpan,float RearSpan,float Slack);
    public readonly record struct Boundary(IReadOnlyList<int> Handles,IReadOnlyList<string> Members);
    public sealed class Trace
    {
        public float Span,ForwardAvailable,RearAvailable;
        public float InitialForward,InitialRear;
        public List<string> ForwardObjects { get; }=[];
        public List<string> RearObjects { get; }=[];
    }
    public bool MatchesFacing(NativeTrackObjectIterator.State state,string objectId)
    {
        var vehicle=vehicles[objectId];
        if (!state.HasRegistry || !vehicle.HasRegistry || !nodes.TryGetValue(state.Coordinate.Edge,out var own) || !nodes.ContainsKey(vehicle.Coordinate.Edge)) return false;
        if(state.Coordinate.Edge==vehicle.Coordinate.Edge)return state.Direction==vehicle.Coordinate.Flipped;
        // 0x5ff854 tests the owning start before its end. The following
        // membership test is on the original boundary's raw object list.
        uint? shared=null;
        foreach(uint id in new[]{own.Start,own.End})
            if(boundaries.TryGetValue(id,out var boundary)&&boundary.Handles.Contains(vehicle.Coordinate.Edge)){shared=id;break;}
        return shared is { } key && boundaries[key].Members.Contains(objectId);
    }
    private string? NextVehicle(NativeTrackObjectIterator.State state)
    {
        while(iterator.Next(state) is { } id)
            if((classifications[id]&0x40000)!=0)return id;
        return null;
    }
    public bool Allows(uint trainIdentity,IReadOnlyList<string> members,
        NativeTrackCoordinate coordinate,Trace? trace=null)
    {
        if(members.Count==0)return true;
        float span=0f;
        for(int i=0;i<members.Count;i++)
        {
            var v=vehicles[members[i]];
            float member=v.FrontSpan+v.RearSpan;
            member+=i==0?0f:v.Slack*.5f;
            span+=member;
        }
        float forward=NativeTrackReach.Available(route,coordinate,true,50f).Distance;
        float rear=NativeTrackReach.Available(route,coordinate,false,span+50f).Distance;
        if(trace is not null){trace.Span=span;trace.InitialForward=trace.ForwardAvailable=forward;trace.InitialRear=trace.RearAvailable=rear;}
        if(forward<5f || rear<span+5f)return false;
        var state=new NativeTrackObjectIterator.State{Coordinate=coordinate,Direction=coordinate.Flipped,Maximum=forward};
        while(NextVehicle(state) is { } id)
        {
            trace?.ForwardObjects.Add(id);
            var v=vehicles[id];if(v.TrainIdentity==trainIdentity)continue;
            forward-=MatchesFacing(state,id)?v.RearSpan:v.FrontSpan;
            if(trace is not null)trace.ForwardAvailable=forward;
            if(forward<5f)return false;
            break;
        }
        state=new(){Coordinate=coordinate,Direction=!coordinate.Flipped,Maximum=rear};
        while(NextVehicle(state) is { } id)
        {
            trace?.RearObjects.Add(id);
            var v=vehicles[id];if(v.TrainIdentity==trainIdentity)continue;
            rear-=MatchesFacing(state,id)?v.RearSpan:v.FrontSpan;
            if(trace is not null)trace.RearAvailable=rear;
            // 0x56d170 retains span+5 in s16 for the subsequent rear loop.
            if(span+5f>rear)return false;
        }
        return true;
    }
}
