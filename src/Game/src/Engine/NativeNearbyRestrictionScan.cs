namespace TrainzLab.Engine;

/// <summary>Complete 0x56f2d8 nearby restriction policy. The retained +0x180
/// value's main-manager consumers remain separate owners. This is not a
/// universal route speed cap: scan zero decreases it and scan one increases it.</summary>
public sealed class NativeNearbyRestrictionScan(INativeTrackRoute route,
    NativeTrackObjectIterator iterator,
    IReadOnlyDictionary<string, NativeNearbyRestrictionScan.Vehicle> vehicles,
    IReadOnlyDictionary<string, ulong> classifications,
    IReadOnlyDictionary<string, float> restrictions,
    Func<NativeTrackObjectIterator.State,string,bool> matchesFacing)
{
    public sealed class Vehicle
    {
        public NativeTrackCoordinate Coordinate;
        public byte Reversed;
        public string? FrontPeer;
        public NativeVehicleTrackOffsets Offsets;
        public NativeMotionGeometryState Geometry { get; } = new();
        public NativeVehiclePointCache Points { get; } = new();
    }
    public readonly record struct Query(NativeTrackCoordinate Coordinate,bool Direction,float Maximum);
    public readonly record struct Observation(int Scan,string Id,float Distance);
    public Action<Query>? ObserveQuery { get; set; }
    public Action<Observation>? ObserveObject { get; set; }
    public Action<int,string,bool>? ObserveFacing { get; set; }

    private NativeTrackCoordinate Endpoint(string id,byte direction)
    {
        var v=vehicles[id];
        var kind=v.FrontPeer is null?NativeVehiclePoint.FrontCoupler:NativeVehiclePoint.RearCoupler;
        var c=v.Points.GetCoordinate(kind,v.Coordinate,v.Offsets,v.Geometry,route);
        if(v.Reversed!=direction)return c;
        // 0x4110d8: preserve edge, toggle facing and mirror distance; at or
        // beyond the edge length the original writes zero rather than negative.
        if(!route.TryLength(c.Edge,out float length))return c;
        float distance=c.Distance>=length?0f:length-c.Distance;
        return new(c.Edge,distance,!c.Flipped);
    }

    public float Update(float retained,IReadOnlyList<string> members,
        bool hasFirstPhysics,double firstMomentum,double firstMass)
    {
        if(members.Count==0)return retained;
        byte negative=hasFirstPhysics&&(float)(firstMomentum/firstMass)<0f?(byte)1:(byte)0;
        byte direction=vehicles[members[0]].Reversed==negative?(byte)1:(byte)0;
        string first=direction!=0?members[0]:members[^1];
        string second=direction!=0?members[^1]:members[0];
        // Both endpoints are resolved before either scan; their lazy cache
        // stores and first-member orientation must retain this order.
        var a=Endpoint(first,direction);var b=Endpoint(second,direction);
        foreach(var pair in new[]{(Coordinate:a,Scan:0),(Coordinate:b,Scan:1)})
        {
            var s=new NativeTrackObjectIterator.State{Coordinate=pair.Coordinate,
                Direction=!pair.Coordinate.Flipped,Maximum=20f};
            ObserveQuery?.Invoke(new(s.Coordinate,s.Direction,s.Maximum));
            while(iterator.Next(s) is { } id)
            {
                ObserveObject?.Invoke(new(pair.Scan,id,s.Distance));
                if(!(s.Distance<20f)||(classifications[id]&0x2000)==0)continue;
                bool facing=matchesFacing(s,id);ObserveFacing?.Invoke(pair.Scan,id,facing);
                if(facing)continue;
                float value=restrictions[id];
                if(pair.Scan==0?retained>value:retained<value)retained=value;
            }
        }
        return retained;
    }
}
