namespace TrainzLab.Engine;

/// <summary>0x570e8c contact production. The first/last endpoints are requested
/// for each admitted vehicle, followed by that vehicle's centre. Node lookup,
/// length/cache acquisition and lazy TrackGraphLine construction are services.
/// Production must share those services with source geometry, not fitted edges.</summary>
public static class NativeManagerContactProduction
{
    public readonly record struct Coordinate(NativeTrackCoordinate Value,bool HasRegistry);
    public sealed class Vehicle
    {
        public required uint Identity;
        public byte Reversed;
        public byte Derailed;
        public Coordinate Centre;
        // Production adapters read current owners after intervening lazy line/
        // length callbacks. Scalar fixtures can continue to use the raw fields.
        public Func<byte>? ReversedOwner;
        public Func<byte>? DerailedOwner;
        public Func<Coordinate>? CentreOwner;
    }
    public sealed class Node
    {
        public required int Handle;
        public required NativeManagerTrackContacts.Track Track;
        public byte Flags;
        public float Length;
    }
    public static void Update(NativeManagerTrackContacts owner,IReadOnlyList<Vehicle> members,
        Func<Vehicle,NativeVehiclePoint,Coordinate> endpoint,Func<Coordinate,Node?> lookup,
        Action<Node> ensureLength,Action<Node?>? observeMark=null)
    {
        Node? Get(Coordinate coordinate)=>coordinate.HasRegistry?lookup(coordinate):null;
        void Mark(Coordinate coordinate)
        {
            var node=Get(coordinate);observeMark?.Invoke(node);owner.Mark(node?.Track,0f);
        }
        void MarkEndpoint(Vehicle vehicle,bool first)
        {
            bool reversed=(vehicle.ReversedOwner?.Invoke()??vehicle.Reversed)!=0;
            var point=first
                ?(reversed?NativeVehiclePoint.RearCoupler:NativeVehiclePoint.FrontCoupler)
                :(reversed?NativeVehiclePoint.FrontCoupler:NativeVehiclePoint.RearCoupler);
            var coordinate=endpoint(vehicle,point);
            if(reversed)
            {
                var node=Get(coordinate);
                if(node is not null)
                {
                    if((node.Flags&4)==0)ensureLength(node);
                    var c=coordinate.Value;
                    // ARM HI includes unordered inputs at this VFP comparison.
                    float distance=node.Length>c.Distance||float.IsNaN(node.Length)||float.IsNaN(c.Distance)?node.Length-c.Distance:0f;
                    coordinate=new(new(c.Edge,distance,!c.Flipped),coordinate.HasRegistry);
                }
            }
            Mark(coordinate);
        }
        for(int index93=0;index93<members.Count;index93++)
        {
            var vehicle=members[index93];
            if((vehicle.DerailedOwner?.Invoke()??vehicle.Derailed)!=0)continue;
            MarkEndpoint(members[0],true);
            MarkEndpoint(members[^1],false);
            Mark(vehicle.CentreOwner?.Invoke()??vehicle.Centre);
        }
    }
}
