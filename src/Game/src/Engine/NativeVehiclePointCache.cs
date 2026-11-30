namespace TrainzLab.Engine;

public enum NativeVehiclePoint { FrontCoupler, RearCoupler, Centre, Bogie0, Bogie1 }
public readonly record struct NativeVehicleTrackPoint(NativeSectorPoint Coordinates, byte RawFlag);
public readonly record struct NativeVehicleTrackOffsets(float FrontCoupler, float RearCoupler,
    float Bogie0, float Bogie1);

/// <summary>Original body centre (0x520350), coupler (0x53b4e4/0x53c6c8)
/// and bogie contact (0x53b5f8/0x53b70c) lazy getters. Coordinates retain
/// sector/local values and the raw projected +0x10 byte. That byte is also
/// set by ordinary sector normalization, so it is not an invalid-pose test.
/// Actor orientation,
/// suspension and mesh transforms are separate owners.</summary>
public sealed class NativeVehiclePointCache
{
    private readonly NativeTrackCoordinate[] _coordinates = new NativeTrackCoordinate[5];
    private readonly NativeVehicleTrackPoint[] _points = new NativeVehicleTrackPoint[5];

    public NativeTrackCoordinate[] CaptureCoordinates() => (NativeTrackCoordinate[])_coordinates.Clone();
    public NativeVehicleTrackPoint[] CapturePoints() => (NativeVehicleTrackPoint[])_points.Clone();
    public void Restore(IReadOnlyList<NativeTrackCoordinate> coordinates,IReadOnlyList<NativeVehicleTrackPoint> points)
    {
        if(coordinates.Count!=5||points.Count!=5)throw new InvalidDataException("Point cache requires five coordinates and points.");
        for(int i=0;i<5;i++){_coordinates[i]=coordinates[i];_points[i]=points[i];}
    }

    /// <summary>Coordinate-only getters (front 0x5205c4, rear 0x520640).
    /// Querying a coordinate does not populate its projected-point cache.</summary>
    public NativeTrackCoordinate GetCoordinate(NativeVehiclePoint kind, NativeTrackCoordinate centre,
        NativeVehicleTrackOffsets offsets, NativeMotionGeometryState state, INativeTrackRoute route)
    {
        var (mask, _, distance) = Fields(kind,offsets);
        if(mask == 0)return centre;
        int index=(int)kind;
        if((state.RefreshFlags & mask)==0)
        {
            _coordinates[index]=NativeTrackTraversal.Advance(route,centre,distance).Coordinate;
            state.RefreshFlags |= mask;
        }
        return _coordinates[index];
    }

    private static (uint coordinateMask,uint pointMask,float distance) Fields(NativeVehiclePoint kind,
        NativeVehicleTrackOffsets offsets) => kind switch
    {
        NativeVehiclePoint.FrontCoupler => (0x20u, 1u, offsets.FrontCoupler),
        NativeVehiclePoint.RearCoupler => (0x40u, 2u, -offsets.RearCoupler),
        NativeVehiclePoint.Centre => (0u, 4u, 0f),
        NativeVehiclePoint.Bogie0 => (0x80u, 8u, offsets.Bogie0),
        NativeVehiclePoint.Bogie1 => (0x100u, 0x10u, offsets.Bogie1),
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    public NativeVehicleTrackPoint Get(NativeVehiclePoint kind, NativeTrackCoordinate centre,
        NativeVehicleTrackOffsets offsets, NativeMotionGeometryState state,
        INativeTrackRoute route, Func<NativeTrackCoordinate, NativeVehicleTrackPoint> project)
    {
        int index = (int)kind;
        var (_, pointMask, _) = Fields(kind,offsets);
        if ((state.RefreshFlags & pointMask) == 0)
        {
            NativeTrackCoordinate coordinate = GetCoordinate(kind,centre,offsets,state,route);
            _points[index] = project(coordinate);
            state.RefreshFlags |= pointMask;
        }
        return _points[index];
    }
}
