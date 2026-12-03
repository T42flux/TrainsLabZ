using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine;

internal sealed record ClassicRoadTrafficSpan98(uint Handle, uint Start, uint End, float Length, float Rate,
    float Speed, Func<float, Vector3> Position, Func<float, Vector3> Direction, float Grounded = 0f);

internal readonly record struct ClassicRoadTrafficModel98(SurveyorNativeKuid Key, float MinimumHeight, float MaximumHeight);

internal readonly record struct ClassicRoadTrafficDraw98(long Id, SurveyorNativeKuid Model, uint Span,
    float Arc, float Speed, Vector3 Position, Vector3 Forward)
{
    internal Vector3 LogicalPosition { get; init; }
}

internal sealed class ClassicRoadTrafficWorld98
{
    private sealed class Car(long id, ClassicRoadTrafficModel98 model, ClassicRoadTrafficLane98 lane, float arc, float speed)
    {
        internal readonly long Id = id;
        internal readonly ClassicRoadTrafficModel98 Model = model;
        internal float Height = ClassicRoadTrafficMotion98.RoadPoseHeight(lane.Span.Grounded, model.MinimumHeight, model.MaximumHeight);
        internal ClassicRoadTrafficLane98 Lane = lane;
        internal float Arc = arc;
        internal float Speed = speed;
        internal float Desired = speed;
        internal Vector3 LogicalPosition;
        internal Vector3 DrawPosition;
        // The original Jet Particle constructor sets its rotation to identity.
        internal Vector3 PoseAxis = -Vector3.UnitZ;
        internal Car? Passing;
        internal Car? PassedBy;
        internal bool StoppedByActor;
        internal float PassProgress;
        internal float Lateral;
    }

    private sealed class Source(ClassicRoadTrafficLane98 lane, float delay)
    {
        internal readonly ClassicRoadTrafficLane98 Lane = lane;
        internal float Delay = delay;
    }

    private readonly ClassicRoadTrafficGraph98 _graph;
    private readonly List<Source> _sources = new();
    private readonly List<Car> _cars = new();
    private readonly ClassicRoadTrafficModel98[] _models;
    private readonly Func<float, float, float> _randomRange;
    private readonly Func<int, int, int> _randomIndex;
    private readonly float _lateral;
    private long _nextId;

    internal ClassicRoadTrafficWorld98(ClassicRoadTrafficGraph98 graph, ClassicRoadTrafficModel98[] models, bool driveOnRight,
        Func<float, float, float> randomRange, Func<int, int, int> randomIndex)
    {
        _graph = graph;
        _models = models;
        _randomRange = randomRange;
        _randomIndex = randomIndex;
        _lateral = ClassicRoadTrafficMotion98.LaneOffset(driveOnRight);
    }

    internal void Attach(ClassicRoadTrafficSpan98 span)
    {
        // TrackStretch attachment draws once before checking registered per-end records (0x4037e0).
        if (span.Rate == 0f) return;
        var delay = ClassicRoadTrafficMotion98.DelayRange(span.Rate);
        if (Draw(delay) == 0f || _sources.Exists(source => source.Lane.Span.Handle == span.Handle)) return;

        var fromEnd = new ClassicRoadTrafficLane98(span, true);
        var fromStart = new ClassicRoadTrafficLane98(span, false);
        if (!_graph.HasPrevious(fromEnd)) _sources.Add(new(fromEnd, Draw(delay)));
        if (!_graph.HasPrevious(fromStart)) _sources.Add(new(fromStart, Draw(delay)));
        TrySpawn(fromEnd, initial: true);
        TrySpawn(fromStart, initial: true);
    }

    internal void Detach(uint span)
    {
        // TrackStretch unload removes both cars on this handle and its own repeat records (0x403960).
        for (int i = _cars.Count - 1; i >= 0; i--)
            if (_cars[i].Lane.Span.Handle == span) RemoveCarAt(i);
        _sources.RemoveAll(source => source.Lane.Span.Handle == span);
    }

    internal void Advance(float seconds)
    {
        if (seconds <= 0f) return;
        for (int i = 0; i < _cars.Count; i++)
        {
            var car = _cars[i];
            var range = ClassicRoadTrafficMotion98.SpeedRange(car.Lane.Span.Speed);
            if (car.Desired < range.Minimum || car.Desired > range.Maximum)
                car.Desired = Draw(range);
            UpdateCarSpeed(car, seconds);
            car.Arc += car.Speed * seconds;
            bool retired = false;
            while (car.Arc > car.Lane.Span.Length)
            {
                if (_graph.Continue(car.Lane) is not { } next)
                {
                    RemoveCarAt(i--);
                    retired = true;
                    break;
                }
                car.Arc -= car.Lane.Span.Length;
                if (next.Span.Grounded != car.Lane.Span.Grounded)
                    car.Height = ClassicRoadTrafficMotion98.RoadPoseHeight(next.Span.Grounded,
                        car.Model.MinimumHeight, car.Model.MaximumHeight);
                car.Lane = next;
            }
            if (!retired) UpdatePose(car);
        }
        foreach (var source in _sources)
        {
            source.Delay -= seconds;
            if (source.Delay >= 0f) continue;
            source.Delay = Draw(ClassicRoadTrafficMotion98.DelayRange(source.Lane.Span.Rate));
            TrySpawn(source.Lane, initial: false);
        }
    }

    private void UpdateCarSpeed(Car car, float seconds)
    {
        car.StoppedByActor = false;
        if (car.Passing is { } target)
        {
            var gap = target.LogicalPosition - car.LogicalPosition;
            var pass = ClassicRoadTrafficMotion98.AdvancePass(car.Speed, car.Desired, target.Desired,
                car.PassProgress, seconds, gap.X * gap.X + gap.Z * gap.Z + gap.Y * gap.Y, _lateral);
            (car.Speed, car.PassProgress, car.Lateral) = (pass.Speed, pass.Progress, pass.Lateral);
            if (pass.Complete) ChangePassing(car, null);
            UpdatePose(car);
        }

        var ahead = ReadAhead(car);
        if (car.Passing is { } passing)
        {
            if (ahead.Leader is not { } newTarget || newTarget == passing || newTarget.StoppedByActor) return;
            float gap = ahead.Gap;
            if (car.PassProgress > .75f && gap < 25f)
            {
                car.PassProgress += .1f * seconds;
                car.Speed = ClassicRoadTrafficMotion98.FollowSpeed(car.Speed, car.Desired, gap, seconds);
                return;
            }
            float closingSpeed = car.Speed - newTarget.Speed;
            if (closingSpeed > 0f && gap / closingSpeed < 6f && newTarget.Passing is null &&
                !ahead.Oncoming && !ahead.Crossing &&
                (gap > 20f || car.PassProgress > .45f || .55f > car.PassProgress))
            {
                ChangePassing(car, newTarget);
                if (car.PassProgress > .5f)
                    car.PassProgress = .5f - (car.PassProgress - .5f);
            }
            return;
        }

        if (ahead.Leader is { } leader)
        {
            float gap = ahead.Gap;
            float comparisonSpeed = MathF.Max(car.Speed, car.Desired);
            if ((comparisonSpeed <= leader.Speed && gap >= 15f) ||
                (gap >= 25f && gap / (car.Speed - leader.Speed) >= 10f))
            {
                car.Speed = ClassicRoadTrafficMotion98.FollowSpeed(car.Speed, car.Desired, gap, seconds);
            }
            else if (leader.StoppedByActor)
            {
                car.StoppedByActor = true;
                car.Speed = ClassicRoadTrafficMotion98.ApproachStop(car.Speed, car.Desired, gap - 8f, seconds);
            }
            else if (leader.Passing is null && car.PassedBy is null && gap >= 20f && !ahead.Oncoming && !ahead.Crossing &&
                leader.Speed > .75f * leader.Desired && comparisonSpeed - leader.Speed > .05f * comparisonSpeed)
            {
                ChangePassing(car, leader);
            }
            else
                car.Speed = ClassicRoadTrafficMotion98.FollowSpeed(car.Speed, car.Desired, gap, seconds);
        }
        else if (ahead.StopClearance is { } clearance && !_graph.Held(car.Lane.Span.Handle))
        {
            car.StoppedByActor = true;
            car.Speed = ClassicRoadTrafficMotion98.ApproachStop(car.Speed, car.Desired, clearance, seconds);
        }
        else
            car.Speed = ClassicRoadTrafficMotion98.AdvanceFree(car.Speed, car.Desired, seconds).Speed;
    }

    private (Car? Leader, float Gap, bool Oncoming, bool Crossing, float? StopClearance) ReadAhead(Car car)
    {
        Car? leader = null;
        float gap = float.PositiveInfinity;
        bool oncoming = false;
        float reach = ClassicRoadTrafficGraph98.LookaheadReach(car.Speed);
        foreach (var section in _graph.LookAhead(car.Lane, car.Arc, reach))
        {
            Car? nextBeyondReach = null;
            float beyondDistance = float.PositiveInfinity;
            foreach (var other in _cars)
            {
                if (other == car || other.Lane.Span.Handle != section.Lane.Span.Handle) continue;
                bool opposite = other.Lane.Reverse != section.Lane.Reverse;
                float sourceDistance = opposite ? section.Lane.Span.Length - other.Arc : other.Arc;
                float distance = section.StartDistance + sourceDistance;
                if (distance <= 0f) continue;
                if (distance >= reach)
                {
                    if (distance >= beyondDistance) continue;
                    nextBeyondReach = other;
                    beyondDistance = distance;
                    continue;
                }
                if (opposite) oncoming = true;
                else if (distance < gap) (leader, gap) = (other, distance);
            }
            if (nextBeyondReach is { } beyond)
            {
                if (beyond.Lane.Reverse != section.Lane.Reverse) oncoming = true;
                else if (beyondDistance < gap) (leader, gap) = (beyond, beyondDistance);
            }
            if (section.Crossing)
                return (leader, gap, oncoming, true, section.RequiresStop ? section.EndDistance - 5f : null);
        }
        return (leader, gap, oncoming, false, null);
    }

    private static void ChangePassing(Car car, Car? target)
    {
        if (car.Passing is { } previous && previous.PassedBy == car) previous.PassedBy = null;
        car.Passing = target;
        if (target is null) car.PassProgress = 0f;
        else target.PassedBy = car;
    }

    private void RemoveCarAt(int index)
    {
        var car = _cars[index];
        if (car.PassedBy is { } passing) ChangePassing(passing, null);
        ChangePassing(car, null);
        _cars.RemoveAt(index);
    }

    internal IEnumerable<ClassicRoadTrafficDraw98> Draws()
    {
        foreach (var car in _cars)
            yield return new(car.Id, car.Model.Key, car.Lane.Span.Handle, car.Lane.SourceArc(car.Arc), car.Speed,
                car.DrawPosition, car.PoseAxis) { LogicalPosition = car.LogicalPosition };
    }

    // 0x4058a0 offsets both samples by the same lateral vector and height. The painter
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
        (car.LogicalPosition, car.DrawPosition, car.PoseAxis) = SamplePose(_graph, car.Lane, car.Arc, car.Lateral, car.Height, car.PoseAxis);
    }

    private float Draw((float Minimum, float Maximum) bounds) =>
        _randomRange(bounds.Minimum, bounds.Maximum);

    private void TrySpawn(ClassicRoadTrafficLane98 lane, bool initial)
    {
        if (_models.Length == 0 || _graph.Held(lane.Span.Handle) ||
            _cars.Count > ClassicRoadTrafficMotion98.LastEligiblePopulation) return;

        // Both startup directions choose a distance in the same native forward coordinate.
        float arc = initial ? lane.SourceArc(Draw(ClassicRoadTrafficMotion98.SeedArcRange(lane.Span.Length))) : 0f;
        if (!_graph.Registered(lane.Span.Handle)) return;
        Vector3 position = lane.Span.Position(lane.SourceArc(arc));
        float threshold = ClassicRoadTrafficMotion98.MinimumSpawnSeparation;
        foreach (var car in _cars)
        {
            // 0x403c50 tests existing logical position against the candidate centre. The native
            // length test rejects 25 m exactly and accepts the first representable sample above it.
            var gap = car.LogicalPosition - position;
            float horizontalSquared = gap.X * gap.X + gap.Z * gap.Z;
            if (horizontalSquared + gap.Y * gap.Y <= threshold * threshold) return;
        }
        int model = _randomIndex(0, _models.Length);
        // A boundary draw can yield count. It identifies no available slot and must not bias the tail.
        if ((uint)model >= (uint)_models.Length) return;
        var spawned = new Car(++_nextId, _models[model], lane, arc, Draw(ClassicRoadTrafficMotion98.SpeedRange(lane.Span.Speed)))
        {
            Lateral = _lateral,
        };
        UpdatePose(spawned);
        _cars.Add(spawned);
    }
}
