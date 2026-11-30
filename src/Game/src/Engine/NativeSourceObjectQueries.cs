namespace TrainzLab.Engine;

public readonly record struct NativeSourceLimitObservation(string ObjectId,
    NativeClassifiedLimitObservation Limit);

/// <summary>Connects accepted source-coordinate publication, mutable registry,
/// query setup and outer iteration. Manager admission, control membership,
/// raw object property producers and scanner signal/clearance side effects
/// remain explicit owners. 0x56d004 is a separate policy, not this iterator.</summary>
public sealed class NativeSourceObjectQueries(INativeTrackRoute route,
    NativeTrackObjectRegistry registry,
    IReadOnlyDictionary<string, NativeTrackObjectRegistry.Entry> entries,
    IReadOnlyDictionary<string, ulong> flags,
    IReadOnlyDictionary<int, NativeTrackObjectIterator.Node> nodes,
    IReadOnlyDictionary<uint, NativeTrackObjectIterator.Boundary> boundaries,
    Func<string, float> objectSpeed, Action<int, bool> context, Action<string> notify)
{
    public Action<string,string>? Observe { get; set; }

    public void Bind(NativeSourceVehicleGeometry geometry)
    {
        if (geometry.RegisterCoordinate is not null)
            throw new InvalidOperationException("Source geometry already has a registration owner.");
        geometry.RegisterCoordinate = vehicle =>
        {
            var entry = entries[vehicle.Motion.Id];
            entry.Coordinate = vehicle.Coordinate;
            registry.Publish(vehicle.Motion.Id, true, _ => { }, context, notify);
            vehicle.Coordinate = entry.Coordinate;
        };
    }

    public IEnumerable<NativeSourceLimitObservation> Scan(NativeMovementQuerySetup.Request request,
        bool tip, bool controlDirection)
    {
        var state = new NativeTrackObjectIterator.State
        { Coordinate = request.Coordinate, Direction = request.Direction, Maximum = request.MaximumDistance };
        var iterator=new NativeTrackObjectIterator(route,registry.Lookup,flags,nodes,boundaries) {Observe=Observe};
        while (iterator.Next(state) is { } id)
            yield return new(id, new(tip, controlDirection, request.ReportedDistance(state.Distance), flags[id], objectSpeed(id)));
    }
}
