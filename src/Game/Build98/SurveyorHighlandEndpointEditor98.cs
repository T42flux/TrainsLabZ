#if TRAINZLAB_SURVEYOR_90S1
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

public sealed partial class SurveyorAuthoring93
{
    internal SurveyorHighlandEndpointMove98[]? HighlandEndpoints98 => _document.HighlandEndpoints98;

    internal void CommitHighlandEndpoints98(SurveyorHighlandEndpointMove98[]? edits)
    {
        Permit(SurveyorScope93.Route);
        Commit(_document with { HighlandEndpoints98 = edits }, "Move spline point");
    }
}

public sealed partial class SurveyorEditorSession
{
    private uint _highlandEndpointAnchor98;
    private SurveyorHighlandEndpointMove98[]? _pendingHighlandEndpoints98;
    internal bool HasHighlandEndpointTrack98 => _baseline.Track.IsPartitioned;
    private bool InHighlandEndpointStroke98 => _strokeDomain == Domain.HighlandEndpoint98;
    private SurveyorHighlandEndpointMove98[]? ActiveHighlandEndpoints98 => InHighlandEndpointStroke98
        ? _pendingHighlandEndpoints98 : Authoring93?.HighlandEndpoints98;

    internal bool TryBeginHighlandEndpointStroke98(uint point, byte layer)
    {
        if (!HasHighlandEndpointTrack98) return false;
        Ready();
        Destination(false, layer);
        if (!_routeTrack18.CanMoveHighlandEndpoint98(point))
            throw new NotSupportedException("This spline point has no verified source refit.");
        _highlandEndpointAnchor98 = point;
        _pendingHighlandEndpoints98 = Authoring93.HighlandEndpoints98;
        _strokeBefore = _expected;
        _strokeSelection = Selection;
        _strokeDomain = Domain.HighlandEndpoint98;
        return true;
    }

    private void StageHighlandEndpoint98(uint point, SurveyorNativeCoordinate position)
    {
        RequireReadyOwner98(idle: false);
        if (point != _highlandEndpointAnchor98) throw new InvalidOperationException("A different spline point owns the drag.");
        var next = ProposedHighlandEndpoints98(point, position, _pendingHighlandEndpoints98);
        if (ReferenceEquals(next, _pendingHighlandEndpoints98)) return;
        _pendingHighlandEndpoints98 = next;
        _splineMovePublicationPending98 = true;
    }

    private bool MoveHighlandEndpoint98(uint point, SurveyorNativeCoordinate position)
    {
        if (!HasHighlandEndpointTrack98) return false;
        var previous = Authoring93.HighlandEndpoints98;
        var next = ProposedHighlandEndpoints98(point, position, previous);
        if (!ReferenceEquals(previous, next))
        {
            Authoring93.CommitHighlandEndpoints98(next);
            Publish();
        }
        return true;
    }

    private SurveyorHighlandEndpointMove98[]? ProposedHighlandEndpoints98(uint point, SurveyorNativeCoordinate position,
        SurveyorHighlandEndpointMove98[]? previous)
    {
        var original = _routeTrack18.OriginalHighlandEndpoint98(point);
        if (!_routeTrack18.HighlandEndpointAcceptsHeight98(point)) position = position with { ZBits = original.ZBits };
        if (position == _routeTrack18.PointPosition20(point) && !_splineMovePublicationPending98) return previous;
        LoadedPosition(position);
        var rest = (previous ?? []).Where(edit => edit.Knot != point);
        if (position == original)
        {
            var prior = previous?.SingleOrDefault(edit => edit.Knot == point);
            if (prior is null) return previous;
            RequireHighlandEndpointClear98(prior.AffectedHandles);
            var remaining = rest.ToArray();
            return remaining.Length == 0 ? null : remaining;
        }
        uint sector = (uint)(ushort)position.SectorX | ((uint)(ushort)position.SectorY << 16);
        var move = _routeTrack18.CreateHighlandEndpointMove98(point, new(sector, new(position.X, position.Y, position.Z)));
        RequireHighlandEndpointClear98(move.AffectedHandles);
        return rest.Append(move).OrderBy(edit => edit.Knot).ToArray();
    }

    private void RequireHighlandEndpointClear98(IReadOnlyList<uint> handles)
    {
        var affected = handles.ToHashSet();
        _installedTrackOwners04 ??= NativeRouteResourceAcquisition.ReadSceneOwners(_actualScene18.Assets)
            .SelectMany(owner => owner.Handles).ToHashSet();
        foreach (uint handle in affected)
        {
            Destination(false, _routeTrack18.TrackLayer98(handle));
            if (_installedTrackOwners04.Contains(handle))
                throw new InvalidOperationException("An installed object owns a spline in this refit.");
        }
        if (_highlandObs98 is null || _highlandObs98.TracksideActors.Values.Any(actor => affected.Contains((uint)actor.Coordinate.Edge)) ||
            SplineAttachments98(handles.ToArray(), bridgeJunctions: true, stockJunctions: true).Length != 0)
            throw new InvalidOperationException("A trackside object owns a spline in this refit.");

        var rail = _trainRoute93?.Route;
        foreach (var car in NativeTrains93.SelectMany(train => train.Vehicles))
        {
            bool occupied = affected.Contains((uint)car.Coordinate.Edge);
            if (!occupied && rail is not null && _trainModels93 is not null &&
                _trainModels93.TryGetValue($"{car.Resource.User}:{car.Resource.Content}", out var model))
                occupied = Footprint98(rail, car.Coordinate, model.Offsets).Any(part => affected.Contains((uint)part.Edge));
            if (occupied) throw new InvalidOperationException("A train occupies a spline in this refit.");
        }
    }

    private void CommitHighlandEndpointStroke98()
    {
        var edits = _pendingHighlandEndpoints98;
        ClearHighlandEndpointStroke98();
        _strokeDomain = null;
        _strokeBefore = null;
        if (!ReferenceEquals(edits, Authoring93.HighlandEndpoints98)) Authoring93.CommitHighlandEndpoints98(edits);
        Publish();
    }

    private void ClearHighlandEndpointStroke98()
    {
        _highlandEndpointAnchor98 = 0;
        _pendingHighlandEndpoints98 = null;
        _splineMovePublicationPending98 = false;
    }
}
#endif
