#if TRAINZLAB_SURVEYOR_90S1
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Backend20;
using TrainzLab.Engine.Surveyor.TrainAuthoring;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

public sealed partial class SurveyorEditorSession
{
    private SurveyorHighlandRoster98? _highlandRoster98;
    private SurveyorSourcePacket20? _highlandRosterTrack98;
    private SurveyorHighlandRosterEdits98? _highlandRosterPublished98;

    private void BindHighlandTrainAuthoring98()
    {
        var profile = _actualScene18.Assets.AuthoredSession ??
            throw new InvalidDataException("Highland Surveyor requires the actual authored profile.");
        byte[] entry = PreparedLocalVehicleStore98.Read(profile.PlacementPath, 64 * 1024, HighlandProfile4Placement98.EntrySha);
        _highlandRoster98 = new(_trainRoute93!.Source, _originalTrainProfile93, entry, _layers.Encode(2), Authoring93);
        PublishHighlandTrainPreview98();
    }

    private void PublishHighlandTrainPreview98()
    {
        Thread();
        var packet = CurrentSource20;
        var edits = Authoring93.HighlandRoster98;
        if (ReferenceEquals(packet, _highlandRosterTrack98) && ReferenceEquals(edits, _highlandRosterPublished98))
            return;

        RefreshNativeTrainRouteUi93();
        var source = _trainSourceUi93!;
        var vehicles = NativeVehicleSceneProjection93.BuildHighland98(_highlandRoster98!, source, _trainRoute93!);
        var view = source.WithSurveyorTrainVehicles93(vehicles);
        var network = TrackNetwork.CreateSurveyorTrainPreview93(view, _trainRailUi93!);
        _actualScene18.PublishSurveyorTrainPreview93(view, network);
        _trainNetworkUi93 = network;
        _trainVehiclesUi93 = vehicles;
        _trainLayersUi93 = vehicles.Members.ToDictionary(member => (member.Consist, member.Vehicle), member => member.Source.Layer);
        _highlandRosterTrack98 = packet;
        _highlandRosterPublished98 = edits;
        NativeTrainPreviewBuilds98++;
    }

    private void RequireTrainPreviewRoute98()
    {
        if (_highlandRoster98 is null)
        {
            RequireTrainRoute93();
            return;
        }
        Ready();
        RefreshNativeTrainRouteUi93();
    }

    internal bool MoveHighlandTrainAlongSource98(NativeEditorTrainKey93 key, float shift)
    {
        RequireTrainPreviewRoute98();
        NativeTrainEditableUi93(key);
        var owner = _highlandRoster98 ?? throw new InvalidOperationException("The Highland roster is unavailable.");
        var members = owner.PlanSourceRailShift98(key.Id, shift);
        var edits = members.Select((row, index) => NativeTrainPlacement93.DescribeAt98(_trainRoute93!.Route,
            row.Source.Name, index, row.Layer, row.Coordinate, row.Source.Reversed)).ToArray();
        RequireUnoccupiedTrainPlacement98(edits, members.Select(row => row.Source.Resource).ToArray(), key);
        if (!owner.SetSourceRailShift(key.Id, shift))
            return false;
        PublishHighlandTrainPreview98();
        return true;
    }

    private void MoveHighlandTrainFromFront98(NativeEditorTrainKey93 key, NativeTrackCoordinate target, bool reverse)
    {
        RequireTrainPreviewRoute98();
        NativeTrainEditableUi93(key);
        var selected = NativeTrains93.Single(train => train.Key == key);
        var destination = NativeTrainPlacement93.Plan(selected, _trainRoute93!, _trainModels93!,
            target, selected.Vehicles[0].Layer, reverse)[0].Coordinate;
        var origin = _highlandRoster98!.Read().Single(row => row.Source.ManagerId == key.Id).Source.Vehicles[0].Coordinate;
        if (reverse || destination.Edge != origin.Edge || destination.Flipped != origin.Flipped)
            throw new InvalidOperationException("Move this consist along its original directed rail span.");
        _ = MoveHighlandTrainAlongSource98(key, destination.Distance - origin.Distance);
    }
}
#endif
