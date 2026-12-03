"""Use the native regular-road lookahead, following and passing receivers."""

edit("ClassicRoadTrafficMotion98.cs", '''    // When blocked by a crossing or the car in front, the same manager uses
''', '''    // TS12 0x405040 chooses a reaction from the current time headway.
    internal static float FollowSpeed(float current, float desired, float gap, float seconds)
    {
        float headway = gap / current;
        if (headway < 1f)
            current -= MathF.Max(.25f * current, 4f) * seconds;
        else if (headway < 1.6f)
            current -= MathF.Max(.1f * current, 2f) * seconds;
        else if (headway >= 2f)
            current += MathF.Max(desired - current, 2f) * seconds;
        return Math.Clamp(current, 0f, desired);
    }

    // TS12 0x4044c4..0x40465e is the regular-road pass. Freeway lane
    // numbers use a separate receiver and stay outside this profile.
    internal static (float Speed, float Progress, float Lateral, bool Complete) AdvancePass(
        float current, float desired, float targetDesired, float progress, float seconds, float gapSquared, float lateral)
    {
        progress += .1f * seconds;
        float target = progress > .2f && progress < .6f ? 1.5f * targetDesired : desired;
        current += (target - current) * seconds;
        if (progress > .5f && gapSquared < 64f)
            progress = progress < .6f ? .5f : .5f - (progress - .5f);
        bool complete = progress >= 1f;
        if (complete) progress = 0f;
        return (current, progress, lateral * MathF.Cos(progress * 6.28f), complete);
    }

    // When blocked by a crossing or the car in front, the same manager uses
''')

edit("ClassicRoadTrafficGraph98.cs", '''    internal float? CrossingClearance(ClassicRoadTrafficLane98 lane, float travelArc, float speed)
    {
        if (Held(lane.Span.Handle)) return null;
        float reach = MathF.Max(250f, 5f * speed);
        float distance = -travelArc;
        for (int steps = 0; steps < MaxLookaheadSpans; steps++)
        {
            distance += lane.Span.Length;
            if (distance >= reach) return null;
            if (_stopOwners.TryGetValue(lane.Exit, out var owner))
                return _clocks[owner.Index].Phase == CrossingPhase.Open ? null : distance - 5f;
            var next = Neighbour(lane, reciprocal: true);
            if (next is not { } continuation) return null;
            lane = continuation;
        }
        return null;
    }
''', '''    internal readonly record struct LookaheadSection(ClassicRoadTrafficLane98 Lane,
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
''')

edit("ClassicRoadTrafficWorld98.cs", '''        internal Vector3 PoseAxis = -Vector3.UnitZ;
''', '''        internal Vector3 PoseAxis = -Vector3.UnitZ;
        internal Car? Passing;
        internal Car? PassedBy;
        internal bool StoppedByActor;
        internal float PassProgress;
        internal float Lateral;
''')

edit("ClassicRoadTrafficWorld98.cs", '''        _cars.RemoveAll(car => car.Lane.Span.Handle == span);
''', '''        for (int i = _cars.Count - 1; i >= 0; i--)
            if (_cars[i].Lane.Span.Handle == span) RemoveCarAt(i);
''')

edit("ClassicRoadTrafficWorld98.cs", '''        for (int i = _cars.Count - 1; i >= 0; i--)
        {
            var car = _cars[i];
            var range = ClassicRoadTrafficMotion98.SpeedRange(car.Lane.Span.Speed);
            if (car.Desired < range.Minimum || car.Desired > range.Maximum)
                car.Desired = Draw(range);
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
''', '''        for (int i = 0; i < _cars.Count; i++)
        {
            var car = _cars[i];
            var range = ClassicRoadTrafficMotion98.SpeedRange(car.Lane.Span.Speed);
            if (car.Desired < range.Minimum || car.Desired > range.Maximum)
                car.Desired = Draw(range);
            UpdateCarSpeed(car, seconds);
''')

edit("ClassicRoadTrafficWorld98.cs", '''                    _cars.RemoveAt(i);
''', '''                    RemoveCarAt(i--);
''')

edit("ClassicRoadTrafficWorld98.cs", '''    internal IEnumerable<ClassicRoadTrafficDraw98> Draws()
''', '''    private void UpdateCarSpeed(Car car, float seconds)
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
''')

edit("ClassicRoadTrafficWorld98.cs", '''        (car.LogicalPosition, car.DrawPosition, car.PoseAxis) = SamplePose(_graph, car.Lane, car.Arc, _lateral, 0f, car.PoseAxis);
''', '''        (car.LogicalPosition, car.DrawPosition, car.PoseAxis) = SamplePose(_graph, car.Lane, car.Arc, car.Lateral, 0f, car.PoseAxis);
''')

edit("ClassicRoadTrafficWorld98.cs", '''        var spawned = new Car(++_nextId, _models[model], lane, arc, Draw(ClassicRoadTrafficMotion98.SpeedRange(lane.Span.Speed)));
''', '''        var spawned = new Car(++_nextId, _models[model], lane, arc, Draw(ClassicRoadTrafficMotion98.SpeedRange(lane.Span.Speed)))
        {
            Lateral = _lateral,
        };
''')
