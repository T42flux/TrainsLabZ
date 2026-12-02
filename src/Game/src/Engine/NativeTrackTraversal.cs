namespace TrainzLab.Engine;

/// <summary>Original +0/+4/+8/+12 pose: distance is measured along the
/// vehicle-oriented edge axis, not always from the stored A endpoint.</summary>
public readonly record struct NativeTrackCoordinate(int Edge, float Distance, bool Flipped);

public interface INativeTrackRoute
{
    bool TryLength(int edge, out float length);
    bool TryContinue(NativeTrackCoordinate coordinate, bool forward,
        out int nextEdge, out bool nextFlipped);
}

/// <summary>ANG1 0x5ee0cc's non-reciprocal traversal branch. The caller owns
/// route selection and length production. A failed walk returns a clamped pose,
/// not a momentum correction or a native +0x5d8 remainder.</summary>
public static class NativeTrackTraversal
{
    internal static NativeTrackCoordinate ClampAttachmentSectionEnd98(INativeTrackRoute route, NativeTrackCoordinate coordinate)
    {
        if (!route.TryLength(coordinate.Edge, out float length)) return coordinate;
        if (coordinate.Distance > length && coordinate.Distance - length < .05f)
            return coordinate with { Distance = length };
        if (coordinate.Distance < 0 && coordinate.Distance > -.05f)
            return coordinate with { Distance = 0 };
        return coordinate;
    }

    public readonly record struct Result(NativeTrackCoordinate Coordinate, bool Completed, int Crossings);

    public static Result Advance(INativeTrackRoute route, NativeTrackCoordinate start, float delta)
    {
        if (delta < -20000f || delta > 20000f || !route.TryLength(start.Edge, out float length))
            return new(start, false, 0);
        var pose = start with { Distance = start.Distance + delta };
        int crossings = 0;
        // Finite application inputs and a progress guard bound corrupt graphs.
        // Original length production/range admission is checked by the owner.
        if (!float.IsFinite(delta) || !float.IsFinite(pose.Distance))
            return new(start, false, 0);
        while (pose.Distance < 0)
        {
            if (crossings >= 65536 || !route.TryContinue(pose, false, out int next, out bool flipped) ||
                !route.TryLength(next, out float nextLength) || nextLength <= 0)
                return new(pose with { Distance = 0 }, false, crossings);
            pose = new(next, nextLength + pose.Distance, flipped);
            length = nextLength;
            crossings++;
        }
        if (length <= 0)
            return new(pose with { Distance = pose.Distance - delta }, false, crossings);
        while (pose.Distance > length)
        {
            if (crossings >= 65536 || !route.TryContinue(pose, true, out int next, out bool flipped) ||
                !route.TryLength(next, out float nextLength) || nextLength <= 0)
                return new(pose with { Distance = length }, false, crossings);
            pose = new(next, pose.Distance - length, flipped);
            length = nextLength;
            crossings++;
        }
        return new(pose, true, crossings);
    }
}

/// <summary>Uses actual application switch/turntable routing and smooth edge
/// lengths. Native scalar traversal does not establish native curve sampling.</summary>
public sealed class NativeTrackNetworkRoute(TrackNetwork network) : INativeTrackRoute
{
    public bool TryLength(int edge, out float length)
    {
        length = edge >= 0 && edge < network.EdgeCount ? network.Edge(edge).Length : 0;
        return edge >= 0 && edge < network.EdgeCount;
    }

    public bool TryContinue(NativeTrackCoordinate coordinate, bool forward,
        out int nextEdge, out bool nextFlipped)
    {
        var edge = network.Edge(coordinate.Edge);
        int vertex = forward != coordinate.Flipped ? edge.B : edge.A;
        if (!network.TryChooseNext(vertex, coordinate.Edge, out nextEdge, out _))
        { nextFlipped = false; return false; }
        if (network.Turntables is { } tables && tables.TryEnterEdge(nextEdge, vertex, forward, out TrackPose deckPose))
        { nextEdge = deckPose.Edge; nextFlipped = deckPose.Dir < 0; return true; }
        var next = network.Edge(nextEdge);
        nextFlipped = forward ? next.B == vertex : next.A == vertex;
        return true;
    }

    public NativeTrackCoordinate FromPose(TrackPose pose) => new(pose.Edge,
        pose.Dir > 0 ? pose.S : network.Edge(pose.Edge).Length - pose.S, pose.Dir < 0);

    public TrackPose ToPose(NativeTrackCoordinate coordinate) => new()
    {
        Edge = coordinate.Edge, Dir = coordinate.Flipped ? (sbyte)-1 : (sbyte)1,
        S = coordinate.Flipped ? network.Edge(coordinate.Edge).Length - coordinate.Distance : coordinate.Distance,
    };
}
