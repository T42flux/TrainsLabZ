"""Apply the native CarObject pose and preserve authored roster weights on top of the road suppliers."""

edit("ClassicRoadTrafficGraph98.cs", '''namespace TrainzLab.Engine;
''', '''using OpenTK.Mathematics;

namespace TrainzLab.Engine;
''')

edit("ClassicRoadTrafficGraph98.cs", '''internal sealed class ClassicRoadTrafficGraph98
''', '''internal sealed class ClassicRoadTrafficGraph98 : INativeTrackRoute
''')

edit("ClassicRoadTrafficGraph98.cs", '''    private ClassicRoadTrafficLane98? Neighbour(ClassicRoadTrafficLane98 lane, bool reciprocal)
''', '''    // The visual pose's +1 m sample uses ordinary TrackPosition traversal. The motion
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
''')

edit("ClassicRoadTrafficWorld98.cs", '''internal readonly record struct ClassicRoadTrafficDraw98(long Id, SurveyorNativeKuid Model, uint Span,
    float Arc, float Speed, Vector3 Position, Vector3 Forward);
''', '''internal readonly record struct ClassicRoadTrafficDraw98(long Id, SurveyorNativeKuid Model, uint Span,
    float Arc, float Speed, Vector3 Position, Vector3 Forward)
{
    internal Vector3 LogicalPosition { get; init; }
}
''')

edit("ClassicRoadTrafficWorld98.cs", '''        internal float Speed = speed;
        internal float Desired = speed;
''', '''        internal float Speed = speed;
        internal float Desired = speed;
        internal Vector3 LogicalPosition;
        internal Vector3 DrawPosition;
        // The original Jet Particle constructor sets its rotation to identity.
        internal Vector3 PoseAxis = -Vector3.UnitZ;
''')

edit("ClassicRoadTrafficWorld98.cs", '''            car.Arc += car.Speed * seconds;
            while (car.Arc > car.Lane.Span.Length)
''', '''            car.Arc += car.Speed * seconds;
            bool retired = false;
            while (car.Arc > car.Lane.Span.Length)
''')

edit("ClassicRoadTrafficWorld98.cs", '''                    _cars.RemoveAt(i);
                    break;
''', '''                    _cars.RemoveAt(i);
                    retired = true;
                    break;
''')

edit("ClassicRoadTrafficWorld98.cs", '''                if (car.Desired < range.Minimum || car.Desired > range.Maximum)
                    car.Desired = Draw(range);
            }
        }
        foreach (var source in _sources)
''', '''                if (car.Desired < range.Minimum || car.Desired > range.Maximum)
                    car.Desired = Draw(range);
            }
            if (!retired) UpdatePose(car);
        }
        foreach (var source in _sources)
''')

edit("ClassicRoadTrafficWorld98.cs", '''        foreach (var car in _cars)
        {
            float arc = car.Lane.SourceArc(car.Arc);
            var forward = car.Lane.Span.Direction(arc);
            if (car.Lane.Reverse) forward = -forward;
            var lateral = Vector3.Cross(Vector3.UnitY, forward);
            if (lateral.LengthSquared > 0f) lateral.Normalize();
            yield return new(car.Id, car.Model, car.Lane.Span.Handle, arc, car.Speed,
                car.Lane.Span.Position(arc) + lateral * _lateral, forward);
        }
''', '''        foreach (var car in _cars)
            yield return new(car.Id, car.Model, car.Lane.Span.Handle, car.Lane.SourceArc(car.Arc), car.Speed,
                car.DrawPosition, car.PoseAxis) { LogicalPosition = car.LogicalPosition };
''')

edit("ClassicRoadTrafficWorld98.cs", '''    private float Draw((float Minimum, float Maximum) bounds) =>
''', '''    // 0x4058a0 offsets both samples by the same lateral vector and height. The painter
    // takes the +1 m sample, and 0x4080a0 supplies its difference from the logical anchor.
    // Car motion advances the native coordinate negatively at 0x4041a2.
    internal static (Vector3 LogicalPosition, Vector3 Position, Vector3 Axis) SamplePose(ClassicRoadTrafficGraph98 graph,
        ClassicRoadTrafficLane98 lane, float travelArc, float laneOffset, float verticalOffset, Vector3 previousAxis)
    {
        var coordinate = new NativeTrackCoordinate(checked((int)lane.Span.Handle), lane.Span.Length - travelArc, lane.Reverse);
        var next = NativeTrackTraversal.Advance(graph, coordinate, 1f).Coordinate;
        var tangent = lane.Span.Direction(lane.SourceArc(travelArc));
        if (lane.Reverse) tangent = -tangent;
        var lateral = Vector3.Cross(Vector3.UnitY, tangent);
        if (lateral.LengthSquared > 0f) lateral.Normalize();
        var offset = lateral * laneOffset + Vector3.UnitY * verticalOffset;
        var logical = graph.SamplePosition(coordinate) + offset;
        var rendered = graph.SamplePosition(next) + offset;
        var difference = rendered - logical;

        // 0x405ac4..0x405ae8 retains the previous quaternion for tiny or axis-aligned chords.
        var axis = difference.Length > 0.0001 && rendered.X != logical.X && rendered.Z != logical.Z
            ? difference : previousAxis;
        return (logical, rendered, axis);
    }

    private void UpdatePose(Car car)
    {
        // The original fresh placement's base constructor clears its vertical offset at 0x90190d.
        (car.LogicalPosition, car.DrawPosition, car.PoseAxis) = SamplePose(_graph, car.Lane, car.Arc, _lateral, 0f, car.PoseAxis);
    }

    private float Draw((float Minimum, float Maximum) bounds) =>
''')

edit("ClassicRoadTrafficWorld98.cs", '''        _cars.Add(new(++_nextId, _models[model], lane, arc, Draw(ClassicRoadTrafficMotion98.SpeedRange(lane.Span.Speed))));
''', '''        var spawned = new Car(++_nextId, _models[model], lane, arc, Draw(ClassicRoadTrafficMotion98.SpeedRange(lane.Span.Speed)));
        UpdatePose(spawned);
        _cars.Add(spawned);
''')

edit("ClassicRoadTrafficWorld98.cs", '''        foreach (var car in _cars)
            if ((car.Lane.Span.Position(car.Lane.SourceArc(car.Arc)) - position).LengthSquared < threshold * threshold)
                return;
''', '''        foreach (var car in _cars)
        {
            // 0x403c50 tests existing logical position against the candidate centre. The native
            // length test rejects 25 m exactly and accepts the first representable sample above it.
            var gap = car.LogicalPosition - position;
            float horizontalSquared = gap.X * gap.X + gap.Z * gap.Z;
            if (horizontalSquared + gap.Y * gap.Y <= threshold * threshold) return;
        }
''')

edit("ClassicRoadTrafficDriver98.cs", '''    internal sealed record Roster(bool DriveOnRight, IReadOnlyList<CarzBinding> Models);
    internal readonly record struct Draw(ClassicRoadTrafficDraw98 Pose, CarzBinding Model);

    private readonly Dictionary<SurveyorNativeKuid, CarzBinding>? _models = roster?.Models.ToDictionary(model => model.Owner.Key);
''', '''    internal sealed record Roster(bool DriveOnRight, IReadOnlyList<SurveyorNativeKuid> Slots,
        IReadOnlyDictionary<SurveyorNativeKuid, CarzBinding> Models);
    internal readonly record struct Draw(ClassicRoadTrafficDraw98 Pose, CarzBinding Model);

''')

edit("ClassicRoadTrafficDriver98.cs", '''        if (_models is { Count: > 0 } models && roster is { } traffic)
        {
            _world ??= new(binding.Spans, binding.Graph, models.Keys.ToArray(), traffic.DriveOnRight);
            _world.Advance(elapsed);
        }
''', '''        if (roster is { Slots.Count: > 0 } traffic)
        {
            if (_world is null)
            {
                if (traffic.Slots.Any(key => !traffic.Models.TryGetValue(key, out var model) || model.Owner.Key != key))
                    throw new InvalidDataException("Classic road roster contains a slot without its exact admitted model.");
                _world = new(binding.Spans, binding.Graph, traffic.Slots.ToArray(), traffic.DriveOnRight);
            }
            _world.Advance(elapsed);
        }
''')

edit("ClassicRoadTrafficDriver98.cs", '''        if (_world is null || _models is null) yield break;
        foreach (var pose in _world.Draws()) yield return new(pose, _models[pose.Model]);
''', '''        if (_world is null || roster is null) yield break;
        foreach (var pose in _world.Draws()) yield return new(pose, roster.Models[pose.Model]);
''')
