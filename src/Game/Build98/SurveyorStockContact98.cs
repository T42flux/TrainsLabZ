#if TRAINZLAB_SURVEYOR_90S1
using TrainzLab.Engine.Surveyor.TrainAuthoring;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

public sealed partial class SurveyorEditorSession
{
    // Train_Move_Tool release calls 0x540074, which tests each end within one metre.
    private const float MoveCouplerReach98 = 1f;

    internal readonly record struct TrainDragCoupling98(NativeEditorTrainKey93 Train, bool Head,
        bool ReverseMoved, int GrabbedResultOrdinal);

    private NativeTrackCoordinate? StockContactPlane98(NativeEditorVehicle93 car, bool head)
    {
        var route = _trainRoute93!.Route;
        if (!_trainModels93!.TryGetValue($"{car.Resource.User}:{car.Resource.Content}", out var model))
            return null;
        bool front = head != car.Reversed;
        var contact = NativeTrackTraversal.Advance(route, car.Coordinate,
            front ? model.Offsets.FrontCoupler : -model.Offsets.RearCoupler);
        if (!contact.Completed) return null;
        return car.Reversed ? Reverse96(contact.Coordinate) : contact.Coordinate;
    }

    private void CoupleSurveyorStock98(NativeEditorTrainKey93 train, NativeTrainStockKey93 stock,
        byte layer, bool reverse, bool head)
    {
        RequireTrainRoute93();
        NativeTrainEditableUi93(train);
        Destination(train.Session, layer);
        var current = NativeTrains93.Single(row => row.Key == train);
        foreach (var car in current.Vehicles) Destination(train.Session, car.Layer);
        var endpoint = head ? current.Vehicles[0] : current.Vehicles[^1];
        if (StockContactPlane98(endpoint, head) is not { } end)
            throw new InvalidOperationException("The consist has no contact plane at that end.");

        var source = _nativeTrains93!.StockVehicle98(stock);
        var model = _trainModels93![$"{source.Resource.User}:{source.Resource.Content}"];
        bool reversed = source.Reversed ^ reverse;
        // 0x541af8 uses the new car's half slack and the coupler on the
        // end that faces the existing rake. Retain the old cars' poses.
        float slack = model.Spec.MaxCouplerGap * (head ? .5f : -.5f);
        float approach = head
            ? (reversed ? model.Offsets.FrontCoupler : model.Offsets.RearCoupler)
            : -(reversed ? model.Offsets.RearCoupler : model.Offsets.FrontCoupler);
        var route = _trainRoute93!.Route;
        var spaced = NativeTrackTraversal.Advance(route, end, slack);
        var centre = spaced.Completed ? NativeTrackTraversal.Advance(route, spaced.Coordinate, approach) : spaced;
        if (!centre.Completed)
            throw new InvalidOperationException("The vehicle does not fit beyond the coupler.");
        int insertion = head ? 0 : current.Vehicles.Count;
        var coordinate = reversed ? Reverse96(centre.Coordinate) : centre.Coordinate;
        string name = DefaultVehicleName98(source, CurrentVehicleNames98());
        var added = NativeTrainPlacement93.DescribeAt98(route, name, insertion, layer, coordinate, reversed);
        RequireUnoccupiedTrainPlacement98(new[] { added }, new[] { source.Resource });

        var members = _nativeTrains93.StockMembers93(train).ToList();
        members.Insert(insertion, stock);
        var poses = NativeTrainEdits93(current).ToList();
        poses.Insert(insertion, added);
        if (head)
            for (int i = 1; i < poses.Count; i++) poses[i] = poses[i] with { Ordinal = i };
        ChangeNativeTrain93("Couple native stock", () =>
            _nativeTrains93.ComposeStock93(train, members, poses, insertedOrdinal98: insertion));
    }

    private TrainDragCoupling98? TryPlanTrainDragCoupling98(NativeEditorTrainKey93 source, int ordinal, bool consist,
        IReadOnlyList<NativeEditorVehicle93> cars, IReadOnlyList<NativeTrainVehicleEdit93> moved,
        IReadOnlyList<Native.SurveyorNativeKuid> resources, out IReadOnlyList<NativeTrainVehicleEdit93> snapped,
        bool? onlyHead = null)
    {
        snapped = moved;
        if (!_nativeTrains93!.CanComposeStock93(source)) return null;
        var route = _trainRoute93!.Route;
        foreach (bool movedHead in new[] { true, false })
        {
            if (onlyHead is bool chosen && movedHead != chosen) continue;
            int i = movedHead ? 0 : moved.Count - 1;
            var movedCar = cars[i] with { Coordinate = moved[i].Coordinate, Reversed = moved[i].Reversed };
            if (StockContactPlane98(movedCar, movedHead) is not { } from) continue;
            var model = _trainModels93![$"{movedCar.Resource.User}:{movedCar.Resource.Content}"];
            float gap = model.Spec.MaxCouplerGap * .5f;
            TrainDragCoupling98? nearest = null;
            float nearestDistance = float.PositiveInfinity;
            foreach (var train in NativeTrains93)
            {
                if (train.Key == source || train.Key.Session != source.Session || train.Vehicles.Count == 0) continue;
                foreach (bool head in new[] { true, false })
                {
                    var endpoint = head ? train.Vehicles[0] : train.Vehicles[^1];
                    if (StockContactPlane98(endpoint, head) is not { } to ||
                        !TryRailContactDistance98(from, to, MoveCouplerReach98, out float distance, out bool aligned) ||
                        aligned == (head == movedHead) || (movedHead ? distance : -distance) < -gap ||
                        MathF.Abs(distance) >= nearestDistance ||
                        train.Vehicles.Any(v => (_layers.EffectiveFlags(v.Layer) & 6) != 0) ||
                        !_nativeTrains93.CanComposeStock93(train.Key)) continue;

                    float shift = distance + (movedHead ? -gap : gap);
                    var placed = new NativeTrainVehicleEdit93[moved.Count];
                    bool fits = true;
                    for (int car = 0; car < moved.Count; car++)
                    {
                        var prior = moved[car];
                        var position = NativeTrackTraversal.Advance(route, prior.Coordinate, prior.Reversed ? -shift : shift);
                        if (!position.Completed) { fits = false; break; }
                        placed[car] = NativeTrainPlacement93.DescribeAt98(route, prior.Name, car, prior.Layer,
                            position.Coordinate, prior.Reversed) with { RunningNumber98 = prior.RunningNumber98 };
                    }
                    if (!fits || !UnoccupiedTrainPlacement98(placed, resources, source, consist ? null : ordinal)) continue;
                    bool reverse = head == movedHead;
                    int grabbed = consist ? ordinal : 0;
                    if (reverse) grabbed = moved.Count - 1 - grabbed;
                    if (!head) grabbed += train.Vehicles.Count;
                    nearest = new(train.Key, head, reverse, grabbed);
                    nearestDistance = MathF.Abs(distance);
                    snapped = placed;
                }
            }
            if (nearest is not null) return nearest;
        }
        return null;
    }

    private bool TryRailContactDistance98(NativeTrackCoordinate origin, NativeTrackCoordinate target, float reach,
        out float distance, out bool aligned)
    {
        var route = _trainRoute93!.Route;
        foreach (bool forward in new[] { true, false })
        {
            var current = origin;
            float travelled = 0;
            for (int hops = 0; hops <= 20 && travelled <= reach; hops++)
            {
                if (!route.TryLength(current.Edge, out float length) || length <= 0) break;
                if (current.Edge == target.Edge)
                {
                    bool sameFacing = current.Flipped == target.Flipped;
                    float delta = (sameFacing ? target.Distance : length - target.Distance) - current.Distance;
                    if ((forward ? delta : -delta) >= 0 && travelled + MathF.Abs(delta) <= reach)
                    {
                        distance = forward ? travelled + delta : delta - travelled;
                        aligned = sameFacing;
                        return true;
                    }
                    break;
                }
                travelled += forward ? length - current.Distance : current.Distance;
                if (travelled > reach || !route.TryContinue(current, forward, out int next, out bool flipped) ||
                    !route.TryLength(next, out float nextLength)) break;
                var adjacent = new NativeTrackCoordinate(next, forward ? 0 : nextLength, flipped);
                if (!route.TryContinue(adjacent, !forward, out int back, out _) || back != current.Edge) break;
                current = adjacent;
            }
        }
        distance = 0;
        aligned = false;
        return false;
    }

    private NativeEditorTrainKey93 CommitTrainDragCoupling98(NativeEditorTrain93 source, int ordinal, bool consist,
        IReadOnlyList<NativeTrainVehicleEdit93> moved, TrainDragCoupling98 contact)
    {
        var target = NativeTrains93.Single(t => t.Key == contact.Train);
        NativeTrainEditableUi93(target.Key);
        var sourceEdits = NativeTrainEdits93(source);
        var targetEdits = NativeTrainEdits93(target);
        var movedEdits = contact.ReverseMoved
            ? moved.Reverse().Select(edit => edit with { Reversed = !edit.Reversed }).ToArray() : moved;
        var joined = (contact.Head ? movedEdits.Concat(targetEdits) : targetEdits.Concat(movedEdits))
            .Select((edit, index) => edit with { Ordinal = index }).ToArray();
        var retained = consist ? Array.Empty<NativeTrainVehicleEdit93>() : sourceEdits.Where(edit => edit.Ordinal != ordinal)
            .Select((edit, index) => edit with { Ordinal = index }).ToArray();
        ChangeNativeTrain93("Move and couple native stock", () => _nativeTrains93!.JoinMovedStock98(
            source.Key, ordinal, consist, retained, target.Key, contact.Head, contact.ReverseMoved, joined));
        return target.Key;
    }

    internal readonly record struct SurveyorCoupler98(NativeEditorTrainKey93 Train, int Ordinal, bool Head,
        bool Connected, int SourceConsist, int SourceVehicle, int PhysicalEnd, string Model);

    private long _surveyorCouplerRevision98 = -1;
    private IReadOnlyList<SurveyorCoupler98> _surveyorCouplers98 = [];

    internal IReadOnlyList<SurveyorCoupler98> CaptureSurveyorCouplers98()
    {
        if (HasFault || _trainVehiclesUi93 is null) return [];
        if (_surveyorCouplerRevision98 == Revision) return _surveyorCouplers98;
        RequireTrainRoute93();
        var fleet = NativeTrains93;
        var liveEnds = new List<(NativeEditorTrain93 Train, NativeEditorVehicle93 Car, bool Head, NativeTrackCoordinate At)>();
        var markers = new List<SurveyorCoupler98>();
        var projection = _trainVehiclesUi93.Members.ToDictionary(m =>
            (new NativeEditorTrainKey93(m.Source.Member == "session/profile.dat", m.Source.TrainId), m.Vehicle));
        foreach (var train in fleet)
        {
            if (train.Vehicles.Count == 0) continue;
            for (int i = 0; i < train.Vehicles.Count - 1; i++)
                if (!Hidden(train.Vehicles[i]) && !Hidden(train.Vehicles[i + 1]))
                    Add(train.Key, train.Vehicles[i], head: false, connected: true);
            End(train, true);
            End(train, false);
        }
        foreach (var a in liveEnds)
            if (liveEnds.Any(b => b.Train.Key.Session == a.Train.Key.Session && b.Train.Key != a.Train.Key &&
                TryRailContactDistance98(a.At, b.At, MoveCouplerReach98, out float distance, out bool aligned) &&
                aligned != (a.Head == b.Head) && (a.Head ? distance : -distance) >= 0))
                Add(a.Train.Key, a.Car, a.Head, connected: false);
        _surveyorCouplers98 = markers;
        _surveyorCouplerRevision98 = Revision;
        return markers;

        bool Hidden(NativeEditorVehicle93 car) => (_layers.EffectiveFlags(car.Layer) & 4) != 0;

        void End(NativeEditorTrain93 train, bool head)
        {
            var car = head ? train.Vehicles[0] : train.Vehicles[^1];
            if (!Hidden(car) && StockContactPlane98(car, head) is { } coordinate)
                liveEnds.Add((train, car, head, coordinate));
        }

        void Add(NativeEditorTrainKey93 train, NativeEditorVehicle93 car, bool head, bool connected)
        {
            if (projection.TryGetValue((train, car.Ordinal), out var item))
                markers.Add(new(train, car.Ordinal, head, connected, item.Consist, item.Vehicle,
                    head != car.Reversed ? 1 : 2, item.Model.Spec.Traincar));
        }
    }

    internal NativeEditorTrainKey93 UseSurveyorCoupler98(SurveyorCoupler98 marker)
    {
        var train = CurrentTrainVehicle98(marker.Train, marker.Ordinal);
        if (marker.Connected) return SplitSurveyorTrain98(train, marker.Ordinal + 1);
        NativeTrainEditableUi93(train.Key);
        var moved = NativeTrainEdits93(train);
        var contact = TryPlanTrainDragCoupling98(train.Key, marker.Ordinal, true, train.Vehicles, moved,
            train.Vehicles.Select(car => car.Resource).ToArray(), out var snapped, marker.Head);
        if (contact is not { } found)
            throw new InvalidOperationException("This coupler has no available contact on the same rail.");
        return CommitTrainDragCoupling98(train, marker.Ordinal, true, snapped, found);
    }

    private NativeEditorTrainKey93 SplitSurveyorTrain98(NativeEditorTrain93 train, int split)
    {
        NativeTrainEditableUi93(train.Key);
        var poses = NativeTrainEdits93(train);
        NativeEditorTrainKey93 detached = default;
        ChangeNativeTrain93("Decouple native stock", () => detached = _nativeTrains93!.SplitStock98(train.Key, split, poses));
        return detached;
    }
}
#endif
