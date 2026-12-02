#if TRAINZLAB_SURVEYOR_90S1
using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.TrainAuthoring;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

/// <summary>build96 Trains tools: Rotate train (turn the whole consist round on the span it occupies) and Decouple
/// carriage (the cars behind the touched one become their own train, left where they stand), plus the Tracks
/// "Show curve radius" measurement on the current native route geometry.</summary>
public sealed partial class SurveyorEditorSession
{
    private float VehicleLength96(NativeEditorVehicle93 vehicle)
    {
        var model = _trainModels93![$"{vehicle.Resource.User}:{vehicle.Resource.Content}"];
        return VehicleLength96(model.Offsets.FrontCoupler, model.Offsets.RearCoupler);
    }

    private static float VehicleLength96(float front, float rear)
    {
        float length = rear < 0 ? front - rear : front + rear;
        return float.IsFinite(length) && length > .5f ? length : 15f;
    }
    private NativeTrackCoordinate Reverse96(NativeTrackCoordinate c)
    {
        if (!_trainRoute93!.Route.TryLength(c.Edge, out float length)) throw new System.IO.InvalidDataException("Train position is not on the current route.");
        return c with { Distance = length - c.Distance, Flipped = !c.Flipped };
    }

    public void RotateNativeTrain96(NativeEditorTrainKey93 train)
    {
        RequireTrainRoute93(); NativeTrainEditableUi93(train);
        var current = _nativeTrains93!.Trains.Single(t => t.Key == train);
        var front = NativeTrainFront93(current);
        float length = current.Vehicles.Sum(VehicleLength96);
        var rear = NativeTrackTraversal.Advance(_trainRoute93!.Route, front, -length);
        if (!rear.Completed) throw new InvalidOperationException("The track behind this train is too short to turn it round.");
        MoveNativeConsist98(train, Reverse96(rear.Coordinate), false);
    }

    /// <summary>Uncouple behind vehicle <paramref name="ordinal"/>: the cars behind stay where they are as a new train.</summary>
    public NativeEditorTrainKey93? DecoupleNativeTrain96(NativeEditorTrainKey93 train, int ordinal, byte layer)
    {
        RequireTrainRoute93(); NativeTrainEditableUi93(train);
        var current = _nativeTrains93!.Trains.Single(t => t.Key == train);
        if (ordinal < 0 || ordinal >= current.Vehicles.Count - 1) throw new InvalidOperationException("There is no carriage coupled behind this one.");
        if (!CanComposeNativeTrain93(train)) throw new InvalidOperationException("This train's vehicles are not available as separate stock, so it cannot be split here.");
        return SplitSurveyorTrain98(current, ordinal + 1);
    }

    public Vector3? NativeVehicleWorld96(NativeEditorTrainKey93 key, int ordinal)
    {
        try { RequireTrainPreviewRoute98(); } catch (InvalidOperationException) { return null; }
        var train = NativeTrains93.FirstOrDefault(t => t.Key == key);
        if (train is null || ordinal < 0 || ordinal >= train.Vehicles.Count) return null;
        return _trainRoute93!.Route.Position(train.Vehicles[ordinal].Coordinate);
    }
    internal IEnumerable<(string Name, Vector3 World)> FindVehicleRows98()
    {
        try { RequireTrainPreviewRoute98(); } catch (InvalidOperationException) { yield break; }
        var route = _trainRoute93!.Route;
        foreach (var train in NativeTrains93)
        {
            for (int ordinal = 0; ordinal < train.Vehicles.Count; ordinal++)
            {
                var vehicle = train.Vehicles[ordinal];
                if (vehicle.Name.Length == 0 && ordinal != 0) continue;
                string name = vehicle.Name.Length > 0 ? vehicle.Name : "Train " + train.Key.Id;
                yield return (name, route.Position(vehicle.Coordinate));
            }
        }
    }

    /// <summary>The frontmost placed vehicle intersected by a pointer ray, for the Trains tools.</summary>
    public (NativeEditorTrainKey93 Train, int Ordinal)? PickNativeVehicle96(SceneIntegration.SurveyorWorldRay ray)
    {
        try { RequireTrainPreviewRoute98(); } catch (InvalidOperationException) { return null; }
        ray = ray.Normalized(); (NativeEditorTrainKey93, int)? best = null;
        float bestEntry = float.PositiveInfinity;
        foreach (var train in NativeTrains93)
            for (int i = 0; i < train.Vehicles.Count; i++)
            {
                var vehicle = train.Vehicles[i];
                if ((_layers.EffectiveFlags(vehicle.Layer) & 4) != 0) continue;
                var p = _trainRoute93!.Route.Position(vehicle.Coordinate) + Vector3.UnitY * 2f; var v = p - ray.Origin;
                float along = Vector3.Dot(v, ray.Direction); if (along < 0) continue;
                float cost = (v - ray.Direction * along).LengthSquared;
                if (cost >= 36f) continue;
                float entry = MathF.Max(0, along - MathF.Sqrt(36f - cost));
                if (entry < bestEntry) { bestEntry = entry; best = (train.Key, i); }
            }
        return best;
    }

    /// <summary>Horizontal curve radius of a rail stretch near a world point (100000 = straight); null when the
    /// stretch is not part of the current native route (roads, fences...).</summary>
    public float? CurveRadius96(uint handle, Vector3 near)
    {
        try { RequireTrainRoute93(); } catch (InvalidOperationException) { return null; }
        var route = _trainRoute93!.Route;
        if (!route.TryLength((int)handle, out float length) || length <= 0) return null;
        float best = 0, bestD = float.MaxValue; int n = Math.Max(16, (int)(length / 2));
        for (int i = 0; i <= n; i++)
        {
            float arc = length * i / n; var p = route.Position(new((int)handle, arc, true)); float d = (p - near).LengthSquared;
            if (d < bestD) { bestD = d; best = arc; }
        }
        float half = MathF.Min(10f, length * .25f);
        float a0 = Math.Clamp(best - half, 0, length), a2 = Math.Clamp(best + half, 0, length);
        if (a2 - a0 < 1) return null;
        var p0 = route.Position(new((int)handle, a0, true)); var p1 = route.Position(new((int)handle, (a0 + a2) * .5f, true)); var p2 = route.Position(new((int)handle, a2, true));
        var a = new Vector2(p0.X, p0.Z); var b = new Vector2(p1.X, p1.Z); var c = new Vector2(p2.X, p2.Z);
        float ab = (a - b).Length, bc = (b - c).Length, ca = (c - a).Length;
        float cross = MathF.Abs((b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X));
        if (cross < 1e-4f) return 100000f;
        return MathF.Min(100000f, ab * bc * ca / (2 * cross));
    }
}
#endif
