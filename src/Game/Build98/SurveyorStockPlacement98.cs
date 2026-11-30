#if TRAINZLAB_SURVEYOR_90S1
using TrainzLab.Engine.Surveyor.TrainAuthoring;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

public sealed partial class SurveyorEditorSession
{
    private const float StockAddRailScanThreshold98 = 100f;
    private const float StockAddEndMargin98 = 5f;

    private readonly record struct StockAddContact98(NativeEditorTrain93 Train,
        NativeEditorVehicle93 Car, bool Front, float Distance);

    // ANG1 0x5ef01c finishes the last span even when it crosses the requested
    // distance. A return to the starting owner before that boundary closes the circuit.
    internal static (float Distance, bool Closed) MeasureStockAddRail98(INativeTrackRoute route,
        NativeTrackCoordinate origin, bool forward)
    {
        if (!route.TryLength(origin.Edge, out float firstLength) || !(firstLength > 0)) return default;
        float distance = forward ? firstLength - origin.Distance : origin.Distance;
        var cursor = origin;
        var visited = new HashSet<(int Edge, bool Facing)> { (origin.Edge, origin.Flipped) };
        while (distance < StockAddRailScanThreshold98 &&
            route.TryContinue(cursor, forward, out int next, out bool flipped) &&
            route.TryLength(next, out float length) && length > 0)
        {
            if (next == origin.Edge)
                return (distance + (forward ? origin.Distance : firstLength - origin.Distance), true);
            if (!visited.Add((next, flipped))) break;
            distance += length;
            cursor = new(next, forward ? 0 : length, flipped);
        }
        return (distance, false);
    }

    // 0x493eac uses the clicked coordinate as the desired centre of the
    // complete coupler span. Advance to the usable front plane before placement.
    internal static float? StockAddFrontOffset98(float forward, float rear, float total)
    {
        if (forward + rear < total) return null;
        float half = total * .5f;
        if (forward < half) return forward;
        return rear < half ? total - rear : half;
    }

    internal static bool StockAddCanSnapEnd98(float clearance, float span, bool exposedEnd, byte flags)
    {
        if (!exposedEnd || !(clearance < span * .5f + StockAddEndMargin98)) return false;
        // The original manager-end branch exits through its layer warning.
        if ((flags & 6) != 0) throw new InvalidOperationException("A hidden train occupies this track.");
        return true;
    }

    private static StockAddContact98? FindStockAddContact98(INativeTrackRoute route, NativeTrackCoordinate origin,
        bool forward, float limit, ILookup<int, (NativeEditorTrain93 Train, NativeEditorVehicle93 Car)> stock)
    {
        if (!route.TryLength(origin.Edge, out float length)) return null;
        var cursor = origin;
        float travelled = 0;
        for (int crossing = 0; crossing < 65536; crossing++)
        {
            StockAddContact98? closest = null;
            foreach (var (train, car) in stock[cursor.Edge])
            {
                bool sameFacing = car.Coordinate.Flipped == cursor.Flipped;
                float pivot = sameFacing ? car.Coordinate.Distance : length - car.Coordinate.Distance;
                float delta = forward ? pivot - cursor.Distance : cursor.Distance - pivot;
                if (!(delta > 0f)) continue;
                float distance = travelled + delta;
                if (closest is null || distance < closest.Value.Distance)
                    closest = new(train, car, sameFacing != forward, distance);
            }
            if (closest is not null) return closest;
            travelled += forward ? length - cursor.Distance : cursor.Distance;
            // The original iterator checks the limit before entering the next
            // span. It returns the nearest pivot on the current span as a whole.
            if (travelled >= limit || !route.TryContinue(cursor, forward, out int next, out bool flipped) ||
                !route.TryLength(next, out length) || !(length > 0)) break;
            cursor = new(next, forward ? 0 : length, flipped);
        }
        return null;
    }

    internal NativeEditorTrainKey93 PlaceNativeStockFromPointer98(NativeTrainStockKey93 stock,
        NativeTrackCoordinate picked, byte layer, bool reverse)
    {
        RequireTrainRoute93();
        Destination(layer >= 128, layer);
        var route = _trainRoute93!.Route;
        var incoming = _nativeTrains93!.StockVehicle98(stock);
        var model = _trainModels93![$"{incoming.Resource.User}:{incoming.Resource.Content}"];
        float gap = model.Spec.MaxCouplerGap * .5f;
        float total = model.Offsets.FrontCoupler + model.Offsets.RearCoupler;
        var stockByRail = NativeTrains93.SelectMany(train => train.Vehicles.Select(car => (Train: train, Car: car)))
            .ToLookup(entry => entry.Car.Coordinate.Edge);

        var forwardRail = MeasureStockAddRail98(route, picked, forward: true);
        var forwardQuery = NativeTrackTraversal.Advance(route, picked, -.05f).Coordinate;
        var frontCar = FindStockAddContact98(route, forwardQuery, true, forwardRail.Distance, stockByRail);
        float forward = Clearance(frontCar, forwardRail.Distance);
        StockAddContact98? rearCar = null;
        float rear;
        if (frontCar is null && forwardRail.Closed)
        {
            forward *= .5f;
            rear = forward;
        }
        else
        {
            var rearRail = MeasureStockAddRail98(route, picked, forward: false);
            rearCar = FindStockAddContact98(route, picked, false, rearRail.Distance, stockByRail);
            rear = Clearance(rearCar, rearRail.Distance);
        }

        // A click between two directly coupled members is not a request
        // to split their consist or insert a new member into it.
        if (frontCar is { } a && rearCar is { } b && a.Train.Key == b.Train.Key &&
            b.Car.Ordinal == a.Car.Ordinal + (a.Front != a.Car.Reversed ? -1 : 1))
        {
            bool hidden = ((_layers.EffectiveFlags(a.Car.Layer) | _layers.EffectiveFlags(b.Car.Layer)) & 4) != 0;
            throw new InvalidOperationException(hidden
                ? "A hidden train occupies this track."
                : "A coupled train occupies this track.");
        }

        if (StockAddFrontOffset98(forward, rear, total) is not float offset)
            throw new InvalidOperationException("The vehicle does not fit on this length of track.");
        bool useFront = frontCar is not null && (rearCar is null || forward < rear);
        var contact = useFront ? frontCar : rearCar;
        float near = useFront ? forward : rear;
        if (contact is { } end)
        {
            bool head = end.Front != end.Car.Reversed;
            int endpoint = head ? 0 : end.Train.Vehicles.Count - 1;
            if (StockAddCanSnapEnd98(near, total, end.Car.Ordinal == endpoint, _layers.EffectiveFlags(end.Car.Layer)) &&
                end.Train.Key.Session == (layer >= 128) &&
                end.Train.Vehicles.All(car => (_layers.EffectiveFlags(car.Layer) & 6) == 0) &&
                _nativeTrains93.CanComposeStock93(end.Train.Key))
            {
                CoupleSurveyorStock98(end.Train.Key, stock, layer, reverse, head);
                return end.Train.Key;
            }
        }
        var plane = NativeTrackTraversal.Advance(route, picked, offset);
        if (!plane.Completed) throw new InvalidOperationException("The vehicle does not fit on this length of track.");
        return PlaceFreeNativeStock98(stock, plane.Coordinate, layer, reverse, incoming.Resource, physicalEnds: true);

        float Clearance(StockAddContact98? candidate, float rail)
        {
            if (candidate is not { } found) return rail - StockAddEndMargin98;
            if (!_trainModels93.TryGetValue($"{found.Car.Resource.User}:{found.Car.Resource.Content}", out var other))
                throw new InvalidOperationException("The vehicle on this track has no source coupler span.");
            float span = found.Front ? other.Offsets.FrontCoupler : other.Offsets.RearCoupler;
            return found.Distance - gap - span;
        }
    }
}
#endif
