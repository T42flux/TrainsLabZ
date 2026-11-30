namespace TrainzLab.Engine;

public readonly record struct NativeTrainLengthMember(string Id, float FrontSpan, float RearSpan);

/// <summary>Original manager length cache at +0x1e4 (0x56bba0). Ordered
/// membership, acquired spans and the pair-link getter are owning services.</summary>
public sealed class NativeTrainLengthCache
{
    private readonly NativeManagerState state;
    public NativeTrainLengthCache(NativeManagerState? sharedState=null)=>state=sharedState??new();
    public float Value { get=>state.TrainLength; set=>state.TrainLength=value; }
    /// <summary>The exact rebuild test <see cref="Get"/> applies before it walks the members:
    /// a value that is not &lt;= 0 (NaN included) is the retained cache. Callers test this
    /// first so a cache hit no longer has to build the member arrays.</summary>
    public bool IsValid => !(Value <= 0f);
    /// <summary>0x51d30c selects front before rear, including null peers.
    /// The owning gap state already contains the double at pair +8.</summary>
    public static double? PairDistance(NativeMotionVehicle vehicle, NativeMotionVehicle? peer)
        => vehicle.Front == peer ? vehicle.FrontGapMeters
            : vehicle.Rear == peer ? vehicle.RearGapMeters : null;

    public float Get(IReadOnlyList<NativeTrainLengthMember> members,
        Func<string, string?, double?> pairDistance)
    {
        // ARM BLS rebuilds for <= 0, but preserves unordered (NaN) cache bits.
        if (!(Value <= 0f)) return Value;
        Value = 0f;
        string? previous = null;
        foreach (var member in members)
        {
            float span = member.FrontSpan + member.RearSpan;
            Value += span;
            // The native getter runs twice for a present pair, including the
            // first member with a null predecessor. Do not skip that request.
            float spacing = pairDistance(member.Id, previous).HasValue
                ? (float)pairDistance(member.Id, previous)!.Value : 0f;
            Value += spacing;
            previous = member.Id;
        }
        return Value;
    }
}

/// <summary>The source-coordinate setup preceding object iteration in
/// 0x56d468. It starts from the first member for BOTH tips. The opposite tip
/// subtracts the train length from returned distances, rather than using the
/// last member's coordinate. Object registry iteration/classification and
/// signal services remain separate owners.</summary>
public static class NativeMovementQuerySetup
{
    public readonly record struct Request(NativeTrackCoordinate Coordinate,
        bool Direction, float MaximumDistance, float DistanceOrigin,
        bool TraversalCompleted)
    {
        public float ReportedDistance(float walkedDistance) => walkedDistance - DistanceOrigin;
    }

    public static Request Prepare(INativeTrackRoute route,
        NativeTrackCoordinate firstCoordinate, bool firstControlDirection,
        float firstFrontSpan, float firstRearSpan, bool tip, float trainLength)
    {
        float span = firstControlDirection ? firstRearSpan : firstFrontSpan;
        var coordinate=firstCoordinate;
        // Original57f18c..57f1a0 and56d550..56d56c call4110d8
        // on the copied pose in the control+c!=0 branch, BEFORE advancing
        // the rear span. Selecting the rear length alone leaves a turned
        // manager scanning in the vehicle's former physical direction.
        if(firstControlDirection&&route.TryLength(coordinate.Edge,out float length))
            coordinate=coordinate with{Flipped=!coordinate.Flipped,
                Distance=!(coordinate.Distance>=length)?length-coordinate.Distance:0f};
        var moved = NativeTrackTraversal.Advance(route, coordinate, span);
        float origin = tip ? 0f : trainLength;
        float range = tip ? 1000f : trainLength + 1000f;
        return new(moved.Coordinate, tip == moved.Coordinate.Flipped, range,
            origin, moved.Completed);
    }
}
