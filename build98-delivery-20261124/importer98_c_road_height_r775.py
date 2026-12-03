"""Apply original CarObject placement height to the logical and rendered road poses."""

edit("ClassicRoadTrafficBinding98.cs", '''                arc => NativeVehicleRenderPlacement.ToRender(route.Route.Tangent(new(handle, arc, true)))));
''', '''                arc => NativeVehicleRenderPlacement.ToRender(route.Route.Tangent(new(handle, arc, true))),
                style.GroundedOffsetM.GetValueOrDefault()));
''')

edit("ClassicRoadTrafficMotion98.cs", '''    internal static float LaneOffset(bool driveOnRight) => driveOnRight ? -1.7f : 1.7f;
''', '''    internal static float LaneOffset(bool driveOnRight) => driveOnRight ? -1.7f : 1.7f;

    // TS12 0x4057e0 and 0x40428d pass the road datum plus 0.22 m through the 0x6b2810 setter.
    internal static float RoadPoseHeight(float grounded, float minimum, float maximum)
    {
        float height = grounded + .22f;
        double centimetres = Math.Floor((double)height * 100.0 + .5);
        return Math.Clamp((float)(centimetres * .01f), minimum, maximum);
    }
''')

edit("ClassicRoadTrafficWorld98.cs", '''    float Speed, Func<float, Vector3> Position, Func<float, Vector3> Direction);
''', '''    float Speed, Func<float, Vector3> Position, Func<float, Vector3> Direction, float Grounded = 0f);

internal readonly record struct ClassicRoadTrafficModel98(SurveyorNativeKuid Key, float MinimumHeight, float MaximumHeight);
''')

edit("ClassicRoadTrafficWorld98.cs", '''    private sealed class Car(long id, SurveyorNativeKuid model, ClassicRoadTrafficLane98 lane, float arc, float speed)
    {
        internal readonly long Id = id;
        internal readonly SurveyorNativeKuid Model = model;
''', '''    private sealed class Car(long id, ClassicRoadTrafficModel98 model, ClassicRoadTrafficLane98 lane, float arc, float speed)
    {
        internal readonly long Id = id;
        internal readonly ClassicRoadTrafficModel98 Model = model;
        internal float Height = ClassicRoadTrafficMotion98.RoadPoseHeight(lane.Span.Grounded, model.MinimumHeight, model.MaximumHeight);
''')

edit("ClassicRoadTrafficWorld98.cs", '''    private readonly SurveyorNativeKuid[] _models;
''', '''    private readonly ClassicRoadTrafficModel98[] _models;
''')

edit("ClassicRoadTrafficWorld98.cs", '''    internal ClassicRoadTrafficWorld98(ClassicRoadTrafficGraph98 graph, SurveyorNativeKuid[] models, bool driveOnRight,
''', '''    internal ClassicRoadTrafficWorld98(ClassicRoadTrafficGraph98 graph, ClassicRoadTrafficModel98[] models, bool driveOnRight,
''')

edit("ClassicRoadTrafficWorld98.cs", '''                car.Arc -= car.Lane.Span.Length;
                car.Lane = next;
''', '''                car.Arc -= car.Lane.Span.Length;
                if (next.Span.Grounded != car.Lane.Span.Grounded)
                    car.Height = ClassicRoadTrafficMotion98.RoadPoseHeight(next.Span.Grounded,
                        car.Model.MinimumHeight, car.Model.MaximumHeight);
                car.Lane = next;
''')

edit("ClassicRoadTrafficWorld98.cs", '''            yield return new(car.Id, car.Model, car.Lane.Span.Handle, car.Lane.SourceArc(car.Arc), car.Speed,
''', '''            yield return new(car.Id, car.Model.Key, car.Lane.Span.Handle, car.Lane.SourceArc(car.Arc), car.Speed,
''')

edit("ClassicRoadTrafficWorld98.cs", '''        // The original fresh placement's base constructor clears its vertical offset at 0x90190d.
        (car.LogicalPosition, car.DrawPosition, car.PoseAxis) = SamplePose(_graph, car.Lane, car.Arc, car.Lateral, 0f, car.PoseAxis);
''', '''        (car.LogicalPosition, car.DrawPosition, car.PoseAxis) = SamplePose(_graph, car.Lane, car.Arc, car.Lateral, car.Height, car.PoseAxis);
''')

edit("ClassicRoadTrafficDriver98.cs", '''                if (traffic.Slots.Any(key => !traffic.Models.TryGetValue(key, out var model) || model.Owner.Key != key))
                    throw new InvalidDataException("Classic road roster contains a slot without its exact admitted model.");
                _world = new(binding.Graph, traffic.Slots.ToArray(), traffic.DriveOnRight,
''', '''                var slots = new ClassicRoadTrafficModel98[traffic.Slots.Count];
                for (int i = 0; i < slots.Length; i++)
                {
                    var key = traffic.Slots[i];
                    if (!traffic.Models.TryGetValue(key, out var model) || model.Owner.Key != key)
                        throw new InvalidDataException("Classic road roster contains a slot without its exact admitted model.");
                    slots[i] = new(key, model.Owner.MinimumHeight, model.Owner.MaximumHeight);
                }
                _world = new(binding.Graph, slots, traffic.DriveOnRight,
''')
