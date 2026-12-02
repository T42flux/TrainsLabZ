#if TRAINZLAB_SURVEYOR_90S1
using TrainzLab.Engine.Surveyor.SceneIntegration;
using TrainzLab.Engine.Surveyor.TrainAuthoring;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

public sealed partial class SurveyorEditorDesktop
{
    private (NativeEditorTrainKey93 Train, int Ordinal, bool WholeConsist)? _trainMoveSource98;
    private IReadOnlyList<NativeTrainVehicleEdit93>? _trainMoveDraft98;
    private SurveyorEditorSession.TrainDragCoupling98? _trainMoveCoupling98;
    private int? _trainMovePreviewConsist98;
    private OpenTK.Mathematics.Vector2 _trainMoveStart98;
    internal bool SurveyorCouplerTool98 => OriginalMode93 && ActiveGroup93?.Com == "M_TN" && _tool96 == "XDCP";
    internal Func<float, float, SurveyorEditorSession.SurveyorCoupler98?>? PickSurveyorCoupler98 { get; set; }

    private void SetTrainMode98(bool consist)
    {
        if (_trainConsistMode93 == consist) return;
        _trainConsistMode93 = consist;
        if (!consist) _trainReverse93 = false;
        // 0x40b0a4 activates the new filter's Add tool (0x62/0x69).
        SelectTrainAdd98();
    }

    private void SelectTrainAdd98()
    {
        Cancel();
        ClearTool96();
        ArmTrainAdd97f5();
    }

    private bool _revealPickedTrainRow98;

    private void GetSurveyorTrain98(SurveyorWorldRay ray)
    {
        if (PickTrainVehicle96(ray) is not { } picked ||
            _editor.NativeTrains93.FirstOrDefault(candidate => candidate.Key == picked.Train) is not { } train ||
            (uint)picked.Ordinal >= (uint)train.Vehicles.Count)
        {
            Status = "Touch a train.";
            return;
        }
        var vehicle = train.Vehicles[picked.Ordinal];
        if (!_editor.CanGetTrainVehicle98(vehicle))
        {
            Status = "The selected vehicle is on a hidden or locked layer.";
            return;
        }

        _trainSelection93 = picked.Train;
        _trainVehicle93 = picked.Ordinal;
        if (_trainConsistMode93)
        {
            if (_editor.FindInstalledConsist98(train) is not { } kuid)
            {
                Status = "No installed consist matches this train.";
                return;
            }
            SelectInstalledConsist98(kuid);
        }
        else
        {
            var catalogue = _editor.NativeStockTypes97f10();
            var stock = catalogue.FirstOrDefault(item => item.Stock.Vehicle.Resource == vehicle.Resource).Stock ??
                catalogue.FirstOrDefault(item => item.Stock.Vehicle.Resource.User == vehicle.Resource.User &&
                    item.Stock.Vehicle.Resource.Content == vehicle.Resource.Content).Stock;
            if (stock is null)
            {
                Status = "This vehicle is unavailable in the train catalogue.";
                return;
            }
            SelectTrainStock98(stock.Key);
        }

        // ANG1 0x490e00 selects XLST and invokes XADD after a successful Get.
        SelectTrainAdd98();
        _revealPickedTrainRow98 = true;
        Status = "Train selected.";
    }

    private void SelectPlacedTrain98(NativeEditorTrainKey93 train)
    {
        var vehicles = _editor.NativeTrains93.Single(t => t.Key == train).Vehicles;
        _trainVehicle93 = !_trainConsistMode93 && _trainSelection93 == train && vehicles.Count > 0
            ? (_trainVehicle93 + 1) % vehicles.Count : 0;
        _trainSelection93 = train;
    }

    private bool DispatchTrainEdit98(string tool, SurveyorWorldRay ray)
    {
        var picked = PickTrainVehicle96(ray);
        if (picked is not { } vehicle)
        {
            Status = _trainConsistMode93 ? "Choose a consist." : "Choose a vehicle.";
            return true;
        }

        if (tool == "XDEL")
        {
            if (_trainConsistMode93) _editor.DeleteNativeTrain93(vehicle.Train);
            else _editor.DeleteNativeTrainVehicle98(vehicle.Train, vehicle.Ordinal);
            if (_trainSelection93 == vehicle.Train)
            {
                var retained = _editor.NativeTrains93.FirstOrDefault(t => t.Key == vehicle.Train);
                if (retained is null) _trainSelection93 = null;
                else if (_trainVehicle93 > vehicle.Ordinal) _trainVehicle93--;
                else _trainVehicle93 = Math.Min(_trainVehicle93, retained.Vehicles.Count - 1);
            }
            return true;
        }

        if (tool == "XRHD")
        {
            _trainVehicle93 = _editor.ReverseSurveyorTrainHeading98(vehicle.Train, vehicle.Ordinal);
            _trainSelection93 = vehicle.Train;
            return true;
        }

        if (tool == "XROT")
        {
            if (_trainConsistMode93) _editor.RotateNativeTrain96(vehicle.Train);
            else _editor.RotateNativeTrainVehicle98(vehicle.Train, vehicle.Ordinal);
        }
        else
        {
            _editor.RequireTrainDrag98(vehicle.Train, vehicle.Ordinal, _trainConsistMode93);
            _trainMoveSource98 = (vehicle.Train, vehicle.Ordinal, _trainConsistMode93);
            _trainMoveStart98 = _viewPixel90;
            _trainMoveDraft98 = null;
            _pointer96 = true;
        }
        _trainSelection93 = vehicle.Train;
        _trainVehicle93 = vehicle.Ordinal;
        return true;
    }

    private void PreviewTrainMove98(SurveyorWorldRay ray)
    {
        if (_trainMoveSource98 is not { } source) return;
        if (_viewPixel90 == _trainMoveStart98)
        {
            ClearTrainMovePreview98();
            return;
        }
        var lastPose = _trainMoveDraft98?[source.WholeConsist ? source.Ordinal : 0].Coordinate;
        if (_editor.PickTrainMoveRail98(ray, source.Train, source.Ordinal, lastPose) is not { } rail ||
            !_editor.TryPlanTrainDrag98(source.Train, source.Ordinal, source.WholeConsist, rail,
                out var plan, out var coupling)) return;
        _trainMovePreviewConsist98 = _editor.PreviewTrainDrag98(source.Train,
            source.WholeConsist ? 0 : source.Ordinal, plan);
        _trainMoveDraft98 = plan;
        _trainMoveCoupling98 = coupling;
    }

    private void FinishTrainMove98()
    {
        var source = _trainMoveSource98;
        var draft = _trainMoveDraft98;
        var coupling = _trainMoveCoupling98;
        CancelTrainMove98();
        if (source is not { } vehicle || draft is null) return;
        _trainSelection93 = _editor.CommitTrainDrag98(vehicle.Train, vehicle.Ordinal, vehicle.WholeConsist, draft, coupling);
        _trainVehicle93 = coupling?.GrabbedResultOrdinal ?? (vehicle.WholeConsist ? vehicle.Ordinal : 0);
    }

    private void CancelTrainMove98()
    {
        _trainMoveSource98 = null;
        ClearTrainMovePreview98();
    }

    private void ClearTrainMovePreview98()
    {
        _trainMoveDraft98 = null;
        _trainMoveCoupling98 = null;
        if (_trainMovePreviewConsist98 is { } ci) _editor.RestoreTrainDrag98(ci);
        _trainMovePreviewConsist98 = null;
    }

    private bool DispatchSurveyorCoupler98(float x, float y, SurveyorWorldRay ray)
    {
        if (PickSurveyorCoupler98?.Invoke(x, y) is { } marker)
        {
            _trainSelection93 = _editor.UseSurveyorCoupler98(marker);
            _trainVehicle93 = 0;
            return true;
        }
        var picked = PickTrainVehicle96(ray);
        if (picked is not { } vehicle)
        {
            Status = "Choose a coupler.";
            return true;
        }
        _trainSelection93 = _editor.DecoupleNativeTrain96(vehicle.Train, vehicle.Ordinal, ActiveLayer);
        _trainVehicle93 = 0;
        return true;
    }
}

public sealed partial class SurveyorEditorSession
{
    private NativeEditorTrain93 CurrentTrainVehicle98(NativeEditorTrainKey93 train, int ordinal)
    {
        RequireTrainRoute93();
        if (IsRetainedOriginalConsist98(train))
            throw new InvalidOperationException("Install the original traincars before editing this consist.");
        var selected = NativeTrains93.Single(t => t.Key == train);
        if ((uint)ordinal >= selected.Vehicles.Count)
            throw new ArgumentOutOfRangeException(nameof(ordinal));
        Destination(train.Session, selected.Vehicles[ordinal].Layer);
        return selected;
    }

    public void DeleteNativeTrainVehicle98(NativeEditorTrainKey93 train, int ordinal)
    {
        var selected = CurrentTrainVehicle98(train, ordinal);
        if (selected.Vehicles.Count == 1)
        {
            DeleteNativeTrain93(train);
            return;
        }
        var remaining = NativeTrainEdits93(selected).Where(e => e.Ordinal != ordinal)
            .Select((edit, index) => edit with { Ordinal = index }).ToArray();
        ChangeNativeTrain93("Delete native vehicle", () => _nativeTrains93!.RemoveMember98(train, ordinal, remaining));
    }

    public void RotateNativeTrainVehicle98(NativeEditorTrainKey93 train, int ordinal)
    {
        var selected = CurrentTrainVehicle98(train, ordinal);
        var edits = NativeTrainEdits93(selected);
        var edit = edits[ordinal];
        var route = _trainRoute93!.Route;
        var key = selected.Vehicles[ordinal].Resource;
        if (selected.Vehicles.Count > 1 && _trainModels93!.TryGetValue($"{key.User}:{key.Content}", out var model))
        {
            var offsets = model.Offsets;
            // ANG1 Train Car Rotate (0x66) calls Vehicle::Flip for a coupled
            // car. The native centre advances by front minus rear before the
            // axis is complemented, so the original coupler planes stay put.
            var shifted = NativeTrackTraversal.Advance(route, edit.Coordinate,
                offsets.FrontCoupler - offsets.RearCoupler);
            if (!shifted.Completed)
                throw new InvalidOperationException("The track ends before the vehicle can rotate in place.");
            var coordinate = Reverse96(shifted.Coordinate);
            edits[ordinal] = NativeTrainPlacement93.DescribeAt98(route, edit.Name, ordinal,
                edit.Layer, coordinate, !edit.Reversed) with { RunningNumber98 = edit.RunningNumber98 };
        }
        else
        {
            var coordinate = Reverse96(edit.Coordinate);
            var tangent = route.Tangent(coordinate);
            edits[ordinal] = edit with
            {
                Coordinate = coordinate,
                Reversed = !edit.Reversed,
                YawBits = BitConverter.SingleToUInt32Bits(MathF.Atan2(-tangent.X, -tangent.Y))
            };
        }
        ChangeNativeTrain93("Rotate native vehicle", () => _nativeTrains93!.Edit(train, edits));
    }

    internal int ReverseSurveyorTrainHeading98(NativeEditorTrainKey93 train, int ordinal)
    {
        RequireTrainRoute93();
        NativeTrainEditableUi93(train);
        var current = NativeTrains93.Single(t => t.Key == train);
        // 0x495c18 calls 0x57033c: reverse the deque and flip the control
        // orientation bits, preserving each physical vehicle's rail pose.
        var edits = NativeTrainEdits93(current).Reverse()
            .Select((vehicle, index) => vehicle with { Ordinal = index, Reversed = !vehicle.Reversed }).ToArray();
        ChangeNativeTrain93("Reverse native train heading", () => _nativeTrains93!.ReverseHeading98(train, edits));
        return edits.Length - 1 - ordinal;
    }

    internal void RequireTrainDrag98(NativeEditorTrainKey93 train, int ordinal, bool consist)
    {
        var current = CurrentTrainVehicle98(train, ordinal);
        if (consist) NativeTrainEditableUi93(train);
        else if (current.Vehicles.Count > 1 && !_nativeTrains93!.CanComposeStock93(train))
            throw new InvalidOperationException("This consist's individual vehicle state is unavailable for membership edits.");
    }

    internal NativeTrackCoordinate? PickTrainMoveRail98(SurveyorWorldRay ray, NativeEditorTrainKey93 train,
        int ordinal, NativeTrackCoordinate? lastPose)
    {
        if (PickNativeTrainFrontPlane93(ray) is { } direct) return direct;
        if (PickTerrain96(ray) is not { } ground) return null;
        var source = lastPose ?? CurrentTrainVehicle98(train, ordinal).Vehicles[ordinal].Coordinate;
        var route = _trainRoute93!.Route;
        var best = source;
        float bestDistance = float.PositiveInfinity;
        // ANG1 0x495dc0 falls back to the current rail, calling 0x41e9dc with
        // a 50 m travel limit. Its scan uses 0.25 m arc samples and ignores heights.
        foreach (int direction in new[] { 1, -1 })
        {
            var at = source;
            for (int sample = 0; sample <= 200; sample++)
            {
                var point = route.Position(at);
                float x = point.X - ground.Position.X, z = point.Z - ground.Position.Z;
                float distance = x * x + z * z;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = at;
                }
                var step = NativeTrackTraversal.Advance(route, at, direction * .25f);
                if (!step.Completed || !HandleVisible20((uint)step.Coordinate.Edge)) break;
                at = step.Coordinate;
            }
        }
        // The native fallback skips a held update below binary32 0.1 m.
        return TryRailContactDistance98(source, best, .1f, out float travel, out _) && MathF.Abs(travel) < .1f
            ? null : best;
    }

    internal bool TryPlanTrainDrag98(NativeEditorTrainKey93 train, int ordinal, bool consist,
        NativeTrackCoordinate target, out IReadOnlyList<NativeTrainVehicleEdit93> plan,
        out TrainDragCoupling98? coupling)
    {
        var selected = CurrentTrainVehicle98(train, ordinal);
        var grabbed = selected.Vehicles[ordinal];
        if (consist) NativeTrainEditableUi93(train);
        var route = _trainRoute93!.Route;
        var source = grabbed.Reversed ? Reverse96(grabbed.Coordinate) : grabbed.Coordinate;
        target = KeepTrainDragFacing98(route, source, target);
        plan = Array.Empty<NativeTrainVehicleEdit93>();
        coupling = null;
        if (target == source) return false;

        var descriptor = consist ? selected : selected with { Vehicles = new[] { grabbed with { Ordinal = 0 } } };
        try
        {
            plan = NativeTrainPlacement93.Plan(descriptor, _trainRoute93, _trainModels93!, target,
                descriptor.Vehicles[0].Layer, false, physicalEnds98: true, grabbedOrdinal98: consist ? ordinal : 0)
                .Select((edit, i) => edit with { Layer = descriptor.Vehicles[i].Layer }).ToArray();
        }
        catch (InvalidDataException)
        {
            return false; // This rail projection cannot hold the complete vehicle or consist.
        }
        var resources = descriptor.Vehicles.Select(v => v.Resource).ToArray();
        coupling = TryPlanTrainDragCoupling98(train, ordinal, consist, descriptor.Vehicles, plan, resources,
            out var snapped);
        if (coupling is not null) plan = snapped;
        return coupling is not null || UnoccupiedTrainPlacement98(plan, resources, train, consist ? null : ordinal);
    }

    private NativeTrackCoordinate KeepTrainDragFacing98(INativeTrackRoute route, NativeTrackCoordinate source,
        NativeTrackCoordinate target)
    {
        // Train_Move_Tool walks both reciprocal directions, with a limit of 20 links.
        foreach (bool forward in new[] { true, false })
        {
            var current = source;
            for (int link = 0; link <= 20; link++)
            {
                if (current.Edge == target.Edge)
                    return current.Flipped == target.Flipped ? target : Reverse96(target);
                if (!route.TryContinue(current, forward, out int next, out bool flipped) ||
                    next == source.Edge || !route.TryLength(next, out float length)) break;
                var adjacent = new NativeTrackCoordinate(next, forward ? 0f : length, flipped);
                if (!route.TryContinue(adjacent, !forward, out int back, out _) || back != current.Edge) break;
                current = adjacent;
            }
        }
        return target;
    }

    internal int PreviewTrainDrag98(NativeEditorTrainKey93 train, int first, IReadOnlyList<NativeTrainVehicleEdit93> edits)
    {
        var member = _trainVehiclesUi93!.Members.Single(m => (m.Source.Member == "session/profile.dat") == train.Session &&
            m.Source.TrainId == train.Id && m.Vehicle == first);
        var coordinates = edits.Select(edit => edit.Coordinate).ToArray();
        _actualScene18.PreviewSurveyorTrainDrag98(member.Consist, first, coordinates, _trainRoute93!.Route);
        return member.Consist;
    }

    internal void RestoreTrainDrag98(int consist) => _actualScene18.ResetConsistPoses(consist);

    public NativeEditorTrainKey93 MoveNativeTrainVehicle98(NativeEditorTrainKey93 train, int ordinal,
        NativeTrackCoordinate target)
    {
        var selected = CurrentTrainVehicle98(train, ordinal);
        var car = selected.Vehicles[ordinal];
        var descriptor = selected with { Vehicles = new[] { car with { Ordinal = 0 } } };
        var moved = NativeTrainPlacement93.Plan(descriptor, _trainRoute93!, _trainModels93!, target, car.Layer, false);
        RequireUnoccupiedTrainPlacement98(moved, new[] { car.Resource }, train, ordinal);
        return CommitTrainDrag98(train, ordinal, false, moved);
    }

    internal NativeEditorTrainKey93 CommitTrainDrag98(NativeEditorTrainKey93 train, int ordinal, bool consist,
        IReadOnlyList<NativeTrainVehicleEdit93> moved, TrainDragCoupling98? coupling = null)
    {
        var selected = CurrentTrainVehicle98(train, ordinal);
        if (coupling is { } contact)
            return CommitTrainDragCoupling98(selected, ordinal, consist, moved, contact);
        if (consist || selected.Vehicles.Count == 1)
        {
            ChangeNativeTrain93(consist ? "Move native consist" : "Move native vehicle",
                () => _nativeTrains93!.Edit(train, moved));
            return train;
        }
        var remaining = NativeTrainEdits93(selected).Where(e => e.Ordinal != ordinal)
            .Select((edit, index) => edit with { Ordinal = index }).ToArray();
        NativeEditorTrainKey93 result = train;
        ChangeNativeTrain93("Move native vehicle",
            () => result = _nativeTrains93!.MoveMember98(train, ordinal, remaining, moved));
        return result;
    }

    public void MoveNativeConsist98(NativeEditorTrainKey93 train, NativeTrackCoordinate target, bool reverse)
    {
        if (_highlandRoster98 is not null)
        {
            MoveHighlandTrainFromFront98(train, target, reverse);
            return;
        }
        RequireTrainRoute93();
        NativeTrainEditableUi93(train);
        var selected = NativeTrains93.Single(t => t.Key == train);
        var edits = NativeTrainPlacement93.Plan(selected, _trainRoute93!, _trainModels93!,
            target, selected.Vehicles[0].Layer, reverse)
            .Select((edit, index) => edit with { Layer = selected.Vehicles[index].Layer }).ToArray();
        RequireUnoccupiedTrainPlacement98(edits, selected.Vehicles.Select(v => v.Resource).ToArray(), train);
        ChangeNativeTrain93("Move native consist", () => _nativeTrains93!.Edit(train, edits));
    }
}
#endif
