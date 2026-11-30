using System.Text.Json;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Diagnostic source-geometry continuation. Preserves valid and stale
/// cache values, flags and raw floating-point bits. The immutable authored
/// catalog is checked by its fingerprint; dynamic registry generations,
/// resources, manager/query lifecycle and application saves are separate owners.</summary>
public sealed class NativeSourceVehicleCheckpoint
{
    public int Version { get; set; } = 1;
    public string CatalogSha256 { get; set; } = "";
    public List<VehicleState> Vehicles { get; set; } = new();
    public sealed class CoordinateState
    {
        public int Edge { get; set; }
        public uint DistanceBits { get; set; }
        public bool Flipped { get; set; }
        internal static CoordinateState Capture(NativeTrackCoordinate c)=>new(){Edge=c.Edge,DistanceBits=BitConverter.SingleToUInt32Bits(c.Distance),Flipped=c.Flipped};
        internal NativeTrackCoordinate Restore()=>new(Edge,BitConverter.UInt32BitsToSingle(DistanceBits),Flipped);
    }
    public sealed class PointState
    {
        public uint Sector { get; set; }
        public uint[] PositionBits { get; set; } = Array.Empty<uint>();
        public byte RawFlag { get; set; }
        internal static PointState Capture(NativeVehicleTrackPoint p)=>new(){Sector=p.Coordinates.Sector,PositionBits=new[]{p.Coordinates.Position.X,p.Coordinates.Position.Y,p.Coordinates.Position.Z}.Select(BitConverter.SingleToUInt32Bits).ToArray(),RawFlag=p.RawFlag};
        internal NativeVehicleTrackPoint Restore()=>new(new(Sector,new Vector3(BitConverter.UInt32BitsToSingle(PositionBits[0]),BitConverter.UInt32BitsToSingle(PositionBits[1]),BitConverter.UInt32BitsToSingle(PositionBits[2]))),RawFlag);
    }
    public sealed class BodyState
    {
        public PointState Centre { get; set; } = new();
        public uint[] OrientationBits { get; set; } = Array.Empty<uint>();
        public uint GradeBits { get; set; }
    }
    public sealed class VehicleState
    {
        public string Id { get; set; } = "";
        public CoordinateState Coordinate { get; set; } = new();
        public List<CoordinateState> Coordinates { get; set; } = new();
        public List<PointState> Points { get; set; } = new();
        public uint Flags { get; set; }
        public bool Invalid { get; set; }
        public bool TraversalCompleted { get; set; }
        public ulong TotalBits { get; set; }
        public ulong SinceBits { get; set; }
        public ulong CurveBits { get; set; }
        public uint[] OffsetBits { get; set; } = Array.Empty<uint>();
        public uint[] InputBits { get; set; } = Array.Empty<uint>();
        public byte SpanHeightFlag { get; set; }
        public BodyState? Body { get; set; }
    }
    public static NativeSourceVehicleCheckpoint Capture(NativeSourceVehicleGeometry graph,string catalogSha256)
    {
        var result=new NativeSourceVehicleCheckpoint{CatalogSha256=catalogSha256};
        foreach(var v in graph.Vehicles)
        {
            var body=v.Body;
            result.Vehicles.Add(new(){Id=v.Motion.Id,Coordinate=CoordinateState.Capture(v.Coordinate),Coordinates=v.Points.CaptureCoordinates().Select(CoordinateState.Capture).ToList(),Points=v.Points.CapturePoints().Select(PointState.Capture).ToList(),
                Flags=v.State.RefreshFlags,Invalid=v.State.PlacementInvalid,TraversalCompleted=v.TraversalCompleted,TotalBits=BitConverter.DoubleToUInt64Bits(v.State.TotalRequestedDistance),SinceBits=BitConverter.DoubleToUInt64Bits(v.State.DistanceSinceRefresh),CurveBits=BitConverter.DoubleToUInt64Bits(v.CachedCurveDegrees),
                OffsetBits=new[]{v.Offsets.FrontCoupler,v.Offsets.RearCoupler,v.Offsets.Bogie0,v.Offsets.Bogie1}.Select(BitConverter.SingleToUInt32Bits).ToArray(),InputBits=new[]{v.Height,v.PitchRate,v.Speed,v.RollRate,v.Lateral}.Select(BitConverter.SingleToUInt32Bits).ToArray(),SpanHeightFlag=v.SpanHeightFlag,
                Body=body is { } b?new(){Centre=PointState.Capture(b.Centre),OrientationBits=new[]{b.Orientation.X,b.Orientation.Y,b.Orientation.Z,b.Orientation.W}.Select(BitConverter.SingleToUInt32Bits).ToArray(),GradeBits=BitConverter.SingleToUInt32Bits(b.Grade)}:null});
        }
        result.Validate();return result;
    }
    private void Validate()
    {
        if(Version!=1||CatalogSha256.Length!=64||CatalogSha256.Any(c=>!Uri.IsHexDigit(c)))throw new InvalidDataException("Unsupported source checkpoint or catalog fingerprint.");
        var ids=new HashSet<string>(StringComparer.Ordinal);
        foreach(var v in Vehicles)
            if(string.IsNullOrWhiteSpace(v.Id)||!ids.Add(v.Id)||v.Coordinates.Count!=5||v.Points.Count!=5||v.Points.Any(p=>p.PositionBits.Length!=3)||v.OffsetBits.Length!=4||v.InputBits.Length!=5||v.Body is { } b&&(b.Centre.PositionBits.Length!=3||b.OrientationBits.Length!=4))throw new InvalidDataException("Invalid source checkpoint identity or raw field layout.");
    }
    public void Restore(NativeSourceVehicleGeometry graph,string catalogSha256)
    {
        Validate();if(!CatalogSha256.Equals(catalogSha256,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Source catalog fingerprint changed.");
        if(!Vehicles.Select(v=>v.Id).SequenceEqual(graph.Vehicles.Select(v=>v.Motion.Id),StringComparer.Ordinal))throw new InvalidDataException("Source vehicle order or membership changed.");
        // Validate every immutable span before changing the receiver.
        for(int i=0;i<Vehicles.Count;i++)
        {
            var v=graph.Vehicles[i];var offsets=new[]{v.Offsets.FrontCoupler,v.Offsets.RearCoupler,v.Offsets.Bogie0,v.Offsets.Bogie1}.Select(BitConverter.SingleToUInt32Bits);
            if(!Vehicles[i].OffsetBits.SequenceEqual(offsets))throw new InvalidDataException("Source asset spans changed.");
        }
        for(int i=0;i<Vehicles.Count;i++)
        {
            var r=Vehicles[i];var v=graph.Vehicles[i];var f=r.InputBits.Select(BitConverter.UInt32BitsToSingle).ToArray();v.Coordinate=r.Coordinate.Restore();v.Points.Restore(r.Coordinates.Select(c=>c.Restore()).ToArray(),r.Points.Select(p=>p.Restore()).ToArray());
            v.State.RefreshFlags=r.Flags;v.State.PlacementInvalid=r.Invalid;v.State.TotalRequestedDistance=BitConverter.UInt64BitsToDouble(r.TotalBits);v.State.DistanceSinceRefresh=BitConverter.UInt64BitsToDouble(r.SinceBits);v.CachedCurveDegrees=BitConverter.UInt64BitsToDouble(r.CurveBits);v.SetTraversal(r.TraversalCompleted);
            v.Height=f[0];v.PitchRate=f[1];v.Speed=f[2];v.RollRate=f[3];v.Lateral=f[4];v.SpanHeightFlag=r.SpanHeightFlag;
            if(r.Body is { } b){var q=b.OrientationBits.Select(BitConverter.UInt32BitsToSingle).ToArray();v.SetBody(new(b.Centre.Restore(),new Quaternion(q[0],q[1],q[2],q[3]),BitConverter.UInt32BitsToSingle(b.GradeBits)));}else v.SetBody(null);
        }
    }
    public string Serialize(){Validate();return JsonSerializer.Serialize(this,new JsonSerializerOptions{WriteIndented=true});}
    public static NativeSourceVehicleCheckpoint Deserialize(string json)
    {
        var state=JsonSerializer.Deserialize<NativeSourceVehicleCheckpoint>(json)??throw new InvalidDataException("Empty source checkpoint.");state.Validate();return state;
    }
}
