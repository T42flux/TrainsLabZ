using OpenTK.Mathematics;

namespace TrainzLab.Engine;

internal readonly record struct ClassicRoadTrafficLane98(ClassicRoadTrafficSpan98 Span, bool Reverse)
{
    internal float SourceArc(float arc) => Reverse ? Span.Length - arc : arc;
    internal uint Exit => Reverse ? Span.Start : Span.End;
}

internal sealed class ClassicRoadTrafficGraph98 : INativeTrackRoute
{
    internal enum CrossingPhase { Open, Closing, Closed, Opening }
    internal sealed record Crossing(int Index, IReadOnlyList<uint> Stops, IReadOnlyList<uint> Roads,
        CrossingPhase InitialPhase);

    private const float CellsPerMetre = .05f;
    private const float MembershipFloor = .001f;
    private const int MaxLookaheadSpans = 501;
    private const float ClosingSeconds = 1f;
    private const float OpeningSeconds = 1.5f;

    private sealed class CrossingClock(CrossingPhase phase)
    {
        internal CrossingPhase Phase = phase;
        internal float Elapsed;
    }

    private readonly Dictionary<uint, ClassicRoadTrafficSpan98> _spans;
    private readonly Dictionary<uint, Crossing> _stopOwners = new();
    private readonly Dictionary<uint, Crossing> _roadOwners = new();
    private readonly Dictionary<int, CrossingClock> _clocks = new();
    private readonly IReadOnlyDictionary<uint, NativeCellBounds> _bounds;
    private readonly NativePortCurveCatalog _ports;
    private readonly HashSet<uint> _registered = new();

    internal ClassicRoadTrafficGraph98(IReadOnlyList<ClassicRoadTrafficSpan98> spans,
        IReadOnlyDictionary<uint, NativeCellBounds> bounds, NativePortCurveCatalog ports,
        IReadOnlyList<Crossing> crossings)
    {
        _spans = spans.ToDictionary(span => span.Handle);
        _bounds = bounds;
        _ports = ports;
        foreach (var crossing in crossings)
        {
            _clocks.Add(crossing.Index, new(crossing.InitialPhase));
            foreach (uint knot in crossing.Stops)
                _stopOwners.Add(knot, crossing);
            foreach (uint span in crossing.Roads)
                _roadOwners.Add(span, crossing);
        }
    }

    internal bool Registered(uint span) => _registered.Contains(span);

    internal void SetCrossingPhase(int index, CrossingPhase phase)
    {
        var clock = _clocks[index];
        if (clock.Phase == phase) return;
        clock.Phase = phase;
        clock.Elapsed = 0f;
    }

    internal void AdvanceCrossing(int index, bool automatic, bool near, float seconds)
    {
        var clock = _clocks[index];
        clock.Elapsed += seconds;
        if (!automatic) return;
        // Original 0x35d450 updates one phase per tick and uses strict time comparisons.
        var next = clock.Phase switch
        {
            CrossingPhase.Open when near => CrossingPhase.Closing,
            CrossingPhase.Closing or CrossingPhase.Closed when !near => CrossingPhase.Opening,
            CrossingPhase.Closing when clock.Elapsed > ClosingSeconds => CrossingPhase.Closed,
            CrossingPhase.Opening when clock.Elapsed > OpeningSeconds => CrossingPhase.Open,
            _ => clock.Phase,
        };
        SetCrossingPhase(index, next);
    }

    internal bool Held(uint span) => _roadOwners.TryGetValue(span, out var owner) &&
        _clocks[owner.Index].Phase is CrossingPhase.Closed or CrossingPhase.Opening;

    // 0x602280 updates spatial membership independently of the spawn rate.
    // CarObject sees the union of the pending and active spatial lists at 0x4041de.
    internal void UpdateSpatial(int cellX, int cellY, float cutoffMetres)
    {
        double reach = cutoffMetres * CellsPerMetre;
        foreach (var (handle, bounds) in _bounds)
        {
            if (bounds.Empty != 0) continue;
            double dx = (double)cellX - Math.Clamp(cellX, bounds.MinX, bounds.MaxX);
            double dy = (double)cellY - Math.Clamp(cellY, bounds.MinY, bounds.MaxY);
            double strength = 1d - Math.Sqrt(dx * dx + dy * dy) / reach;
            if (strength > MembershipFloor) _registered.Add(handle);
            else if (strength < 0d) _registered.Remove(handle);
        }
    }

    internal ClassicRoadTrafficLane98? Continue(ClassicRoadTrafficLane98 current)
    {
        var next = Neighbour(current, reciprocal: false);
        return next is { } lane && Registered(lane.Span.Handle) ? lane : null;
    }

    internal bool HasPrevious(ClassicRoadTrafficLane98 lane) =>
        _ports.Neighbour(lane.Reverse ? lane.Span.End : lane.Span.Start, lane.Span.Handle).HasValue;

    internal readonly record struct LookaheadSection(ClassicRoadTrafficLane98 Lane,
        float StartDistance, float EndDistance, bool Crossing, bool RequiresStop);

    internal static float LookaheadReach(float speed) => MathF.Max(250f, 5f * speed);

    internal IEnumerable<LookaheadSection> LookAhead(ClassicRoadTrafficLane98 lane, float travelArc, float reach)
    {
        float start = -travelArc;
        for (int steps = 0; steps < MaxLookaheadSpans && start < reach; steps++)
        {
            float end = start + lane.Span.Length;
            if (end < reach && _stopOwners.TryGetValue(lane.Exit, out var owner))
            {
                yield return new(lane, start, end, true, _clocks[owner.Index].Phase != CrossingPhase.Open);
                yield break;
            }
            // A native actor may still be seen on the last entered span beyond the reach.
            yield return new(lane, start, end, false, false);
            if (end >= reach || Neighbour(lane, reciprocal: true) is not { } next) yield break;
            start = end;
            lane = next;
        }
    }

    internal float? CrossingClearance(ClassicRoadTrafficLane98 lane, float travelArc, float speed)
    {
        if (Held(lane.Span.Handle)) return null;
        foreach (var section in LookAhead(lane, travelArc, LookaheadReach(speed)))
            if (section.RequiresStop) return section.EndDistance - 5f;
        return null;
    }

    // The visual pose's +1 m sample uses ordinary TrackPosition traversal. The motion
    // consumer separately requires spatial membership before accepting a destination.
    bool INativeTrackRoute.TryLength(int edge, out float length)
    {
        bool found = _spans.TryGetValue((uint)edge, out var span);
        length = span?.Length ?? 0f;
        return found;
    }

    bool INativeTrackRoute.TryContinue(NativeTrackCoordinate coordinate, bool forward, out int edge, out bool flipped)
    {
        edge = -1;
        flipped = false;
        if (!_spans.TryGetValue((uint)coordinate.Edge, out var span) ||
            Neighbour(new(span, forward != coordinate.Flipped), reciprocal: false) is not { } next)
            return false;
        edge = checked((int)next.Span.Handle);
        flipped = forward != next.Reverse;
        return true;
    }

    internal Vector3 SamplePosition(NativeTrackCoordinate coordinate)
    {
        var span = _spans[(uint)coordinate.Edge];
        return span.Position(coordinate.Flipped ? coordinate.Distance : span.Length - coordinate.Distance);
    }

    private ClassicRoadTrafficLane98? Neighbour(ClassicRoadTrafficLane98 lane, bool reciprocal)
    {
        uint knot = lane.Exit;
        uint current = lane.Span.Handle;
        if (_ports.Neighbour(knot, current) is not { } next || !_spans.TryGetValue(next, out var span) ||
            (span.Start != knot && span.End != knot))
            return null;
        if (reciprocal && _ports.Neighbour(knot, next) != current) return null;
        return new(span, span.End == knot);
    }
}
