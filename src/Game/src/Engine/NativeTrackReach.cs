namespace TrainzLab.Engine;

/// <summary>0x5ef01c sums whole selected reciprocal edges until the requested
/// horizon, an end or return to the initial edge. The result is not clamped to
/// the horizon. Dynamic registry/resource traversal remains a route owner.</summary>
public static class NativeTrackReach
{
    public readonly record struct Result(float Distance, bool ReturnedToStart);
    public static Result Available(INativeTrackRoute route, NativeTrackCoordinate start,
        bool forward, float horizon)
    {
        if (!route.TryLength(start.Edge, out float length))
            throw new InvalidOperationException("Reach requires a valid source registry edge.");
        float distance = forward ? length - start.Distance : start.Distance;
        if (!(distance < horizon)) return new(distance, false);
        int edge = start.Edge; bool direction = forward == start.Flipped;
        while (true)
        {
            if (!route.TryContinue(new(edge,0f,true),direction,out int next,out bool flipped)) return new(distance,false);
            bool nextDirection = direction == flipped;
            if (!route.TryContinue(new(next,0f,true),!nextDirection,out int back,out _) || back != edge) return new(distance,false);
            if (next == start.Edge)
                return new(distance + (forward ? start.Distance : length - start.Distance),true);
            if (!route.TryLength(next,out float nextLength)) throw new InvalidOperationException("Selected reach edge is absent.");
            if (nextLength < 0f) return new(distance,false);
            distance += nextLength;
            // Native BLE stops for equality and unordered, rather than a <
            // loop that would accidentally continue across a NaN length.
            if (!(horizon > distance)) return new(distance,false);
            edge=next; direction=nextDirection;
        }
    }
}
