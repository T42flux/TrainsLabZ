using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine;

internal sealed record ClassicRoadTrafficSpan98(uint Handle, uint Start, uint End, float Length, float Rate,
    float Speed, Func<float, Vector3> Position, Func<float, Vector3> Direction);

internal readonly record struct ClassicRoadTrafficDraw98(long Id, SurveyorNativeKuid Model, uint Span,
    float Arc, float Speed, Vector3 Position, Vector3 Forward);

internal sealed class ClassicRoadTrafficWorld98
{
    private sealed class Car(long id, SurveyorNativeKuid model, ClassicRoadTrafficLane98 lane, float arc, float speed)
    {
        internal readonly long Id = id;
        internal readonly SurveyorNativeKuid Model = model;
        internal ClassicRoadTrafficLane98 Lane = lane;
        internal float Arc = arc;
        internal float Speed = speed;
        internal float Desired = speed;
    }

    private sealed class Source(ClassicRoadTrafficLane98 lane, float delay)
    {
        internal readonly ClassicRoadTrafficLane98 Lane = lane;
        internal float Delay = delay;
    }

    private readonly ClassicRoadTrafficGraph98 _graph;
    private readonly List<Source> _sources = new();
    private readonly List<Car> _cars = new();
    private readonly SurveyorNativeKuid[] _models;
    private readonly Func<float> _random;
    private readonly float _lateral;
    private long _nextId;

    internal ClassicRoadTrafficWorld98(IReadOnlyList<ClassicRoadTrafficSpan98> spans,
        ClassicRoadTrafficGraph98 graph, SurveyorNativeKuid[] models, bool driveOnRight, Func<float>? random = null)
    {
        _graph = graph;
        _models = models;
        _random = random ?? Random.Shared.NextSingle;
        _lateral = ClassicRoadTrafficMotion98.LaneOffset(driveOnRight);
        if (_models.Length == 0) return;
        foreach (var span in spans)
        {
            if (span.Rate == 0f) continue;
            AddSource(new(span, false));
            AddSource(new(span, true));
        }
    }

    private void AddSource(ClassicRoadTrafficLane98 lane)
    {
        if (!_graph.HasPrevious(lane))
            _sources.Add(new(lane, Draw(ClassicRoadTrafficMotion98.DelayRange(lane.Span.Rate))));
        TrySpawn(lane, Draw(ClassicRoadTrafficMotion98.SeedArcRange(lane.Span.Length)));
    }

    internal void Advance(float seconds)
    {
        if (seconds <= 0f) return;
        for (int i = _cars.Count - 1; i >= 0; i--)
        {
            var car = _cars[i];
            float ahead = float.PositiveInfinity;
            foreach (var other in _cars)
                if (other.Lane == car.Lane && other.Arc > car.Arc)
                    ahead = MathF.Min(ahead, other.Arc - car.Arc);
            float? crossing = _graph.CrossingClearance(car.Lane, car.Arc, car.Speed);
            if (ahead < float.PositiveInfinity)
                car.Speed = ClassicRoadTrafficMotion98.ApproachStop(car.Speed, car.Desired, ahead - 8f, seconds);
            else if (crossing is { } clearance)
                car.Speed = ClassicRoadTrafficMotion98.ApproachStop(car.Speed, car.Desired, clearance, seconds);
            else
                car.Speed = ClassicRoadTrafficMotion98.AdvanceFree(car.Speed, car.Desired, seconds).Speed;
            car.Arc += car.Speed * seconds;
            while (car.Arc > car.Lane.Span.Length)
            {
                if (_graph.Continue(car.Lane) is not { } next)
                {
                    _cars.RemoveAt(i);
                    break;
                }
                car.Arc -= car.Lane.Span.Length;
                car.Lane = next;
                var range = ClassicRoadTrafficMotion98.SpeedRange(next.Span.Speed);
                if (car.Desired < range.Minimum || car.Desired > range.Maximum)
                    car.Desired = Draw(range);
            }
        }
        foreach (var source in _sources)
        {
            source.Delay -= seconds;
            if (source.Delay > 0f) continue;
            source.Delay = Draw(ClassicRoadTrafficMotion98.DelayRange(source.Lane.Span.Rate));
            TrySpawn(source.Lane, 0f);
        }
    }

    internal IEnumerable<ClassicRoadTrafficDraw98> Draws()
    {
        foreach (var car in _cars)
        {
            float arc = car.Lane.SourceArc(car.Arc);
            var forward = car.Lane.Span.Direction(arc);
            if (car.Lane.Reverse) forward = -forward;
            var lateral = Vector3.Cross(Vector3.UnitY, forward);
            if (lateral.LengthSquared > 0f) lateral.Normalize();
            yield return new(car.Id, car.Model, car.Lane.Span.Handle, arc, car.Speed,
                car.Lane.Span.Position(arc) + lateral * _lateral, forward);
        }
    }

    private float Draw((float Minimum, float Maximum) bounds) =>
        bounds.Minimum + _random() * (bounds.Maximum - bounds.Minimum);

    private void TrySpawn(ClassicRoadTrafficLane98 lane, float arc)
    {
        if (!_graph.Registered(lane.Span.Handle) || _graph.Held(lane.Span.Handle) ||
            _cars.Count > ClassicRoadTrafficMotion98.LastEligiblePopulation) return;
        Vector3 position = lane.Span.Position(lane.SourceArc(arc));
        float threshold = ClassicRoadTrafficMotion98.MinimumSpawnSeparation;
        foreach (var car in _cars)
            if ((car.Lane.Span.Position(car.Lane.SourceArc(car.Arc)) - position).LengthSquared < threshold * threshold)
                return;
        int model = Math.Min((int)(_random() * _models.Length), _models.Length - 1);
        _cars.Add(new(++_nextId, _models[model], lane, arc, Draw(ClassicRoadTrafficMotion98.SpeedRange(lane.Span.Speed))));
    }
}
