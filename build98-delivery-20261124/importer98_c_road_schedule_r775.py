"""Add the original ordinary-road attachment and repeat schedule after the CarObject pose supplier."""

edit("ClassicRoadTrafficGraph98.cs", '''    internal bool HasPrevious(ClassicRoadTrafficLane98 lane) =>
        Neighbour(lane with { Reverse = !lane.Reverse }, reciprocal: true) is not null;
''', '''    internal bool HasPrevious(ClassicRoadTrafficLane98 lane) =>
        _ports.Neighbour(lane.Reverse ? lane.Span.End : lane.Span.Start, lane.Span.Handle).HasValue;
''')

edit("ClassicRoadTrafficWorld98.cs", '''    private readonly Func<float> _random;
''', '''    private readonly Func<float, float, float> _randomRange;
    private readonly Func<int, int, int> _randomIndex;
''')

edit("ClassicRoadTrafficWorld98.cs", '''    internal ClassicRoadTrafficWorld98(IReadOnlyList<ClassicRoadTrafficSpan98> spans,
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
''', '''    internal ClassicRoadTrafficWorld98(ClassicRoadTrafficGraph98 graph, SurveyorNativeKuid[] models, bool driveOnRight,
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
        _cars.RemoveAll(car => car.Lane.Span.Handle == span);
        _sources.RemoveAll(source => source.Lane.Span.Handle == span);
    }
''')

edit("ClassicRoadTrafficWorld98.cs", '''            if (source.Delay > 0f) continue;
            source.Delay = Draw(ClassicRoadTrafficMotion98.DelayRange(source.Lane.Span.Rate));
            TrySpawn(source.Lane, 0f);
''', '''            if (source.Delay >= 0f) continue;
            source.Delay = Draw(ClassicRoadTrafficMotion98.DelayRange(source.Lane.Span.Rate));
            TrySpawn(source.Lane, initial: false);
''')

edit("ClassicRoadTrafficWorld98.cs", '''            var car = _cars[i];
            float ahead = float.PositiveInfinity;
''', '''            var car = _cars[i];
            var range = ClassicRoadTrafficMotion98.SpeedRange(car.Lane.Span.Speed);
            if (car.Desired < range.Minimum || car.Desired > range.Maximum)
                car.Desired = Draw(range);
            float ahead = float.PositiveInfinity;
''')

edit("ClassicRoadTrafficWorld98.cs", '''                car.Lane = next;
                var range = ClassicRoadTrafficMotion98.SpeedRange(next.Span.Speed);
                if (car.Desired < range.Minimum || car.Desired > range.Maximum)
                    car.Desired = Draw(range);
''', '''                car.Lane = next;
''')

edit("ClassicRoadTrafficWorld98.cs", '''        bounds.Minimum + _random() * (bounds.Maximum - bounds.Minimum);

    private void TrySpawn(ClassicRoadTrafficLane98 lane, float arc)
    {
        if (!_graph.Registered(lane.Span.Handle) || _graph.Held(lane.Span.Handle) ||
            _cars.Count > ClassicRoadTrafficMotion98.LastEligiblePopulation) return;
        Vector3 position = lane.Span.Position(lane.SourceArc(arc));
''', '''        _randomRange(bounds.Minimum, bounds.Maximum);

    private void TrySpawn(ClassicRoadTrafficLane98 lane, bool initial)
    {
        if (_models.Length == 0 || _graph.Held(lane.Span.Handle) ||
            _cars.Count > ClassicRoadTrafficMotion98.LastEligiblePopulation) return;

        // Both startup directions choose a distance in the same native forward coordinate.
        float arc = initial ? lane.SourceArc(Draw(ClassicRoadTrafficMotion98.SeedArcRange(lane.Span.Length))) : 0f;
        if (!_graph.Registered(lane.Span.Handle)) return;
        Vector3 position = lane.Span.Position(lane.SourceArc(arc));
''')

edit("ClassicRoadTrafficWorld98.cs", '''        int model = Math.Min((int)(_random() * _models.Length), _models.Length - 1);
''', '''        int model = _randomIndex(0, _models.Length);
        // A boundary draw can yield count. It identifies no available slot and must not bias the tail.
        if ((uint)model >= (uint)_models.Length) return;
''')

edit("ClassicRoadTrafficDriver98.cs", '''    ClassicRoadTrafficBinding98 binding, InProcessCrossingRuntime83 crossings, IReadOnlySet<int> crossingIndices,
    ClassicRoadTrafficDriver98.Roster? roster = null)
''', '''    ClassicRoadTrafficBinding98 binding, InProcessCrossingRuntime83 crossings, IReadOnlySet<int> crossingIndices,
    NativeNormalSession session, ClassicRoadTrafficDriver98.Roster? roster = null)
''')

edit("ClassicRoadTrafficDriver98.cs", '''                _world = new(binding.Spans, binding.Graph, traffic.Slots.ToArray(), traffic.DriveOnRight);
''', '''                _world = new(binding.Graph, traffic.Slots.ToArray(), traffic.DriveOnRight,
                    session.SoundScriptRange, session.SoundScriptInteger);
''')

edit("ClassicRoadTrafficDriver98.cs", '''                session.RoadTrafficFrame98 = new(road, crossings, inputs.Select(crossing => crossing.Index).ToHashSet());
''', '''                session.RoadTrafficFrame98 = new(road, crossings, inputs.Select(crossing => crossing.Index).ToHashSet(), session);
''')
