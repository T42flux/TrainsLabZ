"""Apply the verified terminal height behavior and retain connected knot elevations."""

edit("AuthoredRouteData.HighlandEndpointMove98.cs",
    """    internal SurveyorHighlandEndpointMove98 CreateHighlandEndpointMove98(byte[] original, uint knot, NativeSectorPoint target)""",
    """    internal bool HighlandEndpointAcceptsHeight98(uint knot)
    {
        // The older source has a positive terminal replay. Its runtime
        // link flags have no established mapping to the modern saved bank.
        return CanMoveHighlandEndpoint98(knot) && HighlandEndpointPorts98(Knots[knot]).Count() == 1;
    }

    internal SurveyorHighlandEndpointMove98 CreateHighlandEndpointMove98(byte[] original, uint knot, NativeSectorPoint target)""")

edit("AuthoredRouteData.HighlandEndpointMove98.cs",
    """        if (edit.Sector != point.Point.Sector || !HighlandEndpointInsideSector98(target) || target == point.Point.Position ||
            edit.ZBits != BitConverter.SingleToUInt32Bits(point.Point.Position.Z))
            throw new InvalidDataException("Highland endpoint movement needs a changed same-sector horizontal coordinate.");""",
    """        if (edit.Sector != point.Point.Sector || !HighlandEndpointInsideSector98(target) || target == point.Point.Position ||
            (edit.ZBits != BitConverter.SingleToUInt32Bits(point.Point.Position.Z) && !HighlandEndpointAcceptsHeight98(edit.Knot)))
            throw new InvalidDataException("Highland endpoint movement must use a verified coordinate in its original sector.");""")

edit("SurveyorTrackGraph20.cs",
    """internal bool CanMoveHighlandEndpoint98(uint point) => _highlandSource98?.CanMoveHighlandEndpoint98(point) == true;""",
    """internal bool CanMoveHighlandEndpoint98(uint point) => _highlandSource98?.CanMoveHighlandEndpoint98(point) == true;
internal bool HighlandEndpointAcceptsHeight98(uint point) => _highlandSource98?.HighlandEndpointAcceptsHeight98(point) == true;""")

edit("SurveyorHighlandEndpointEditor98.cs",
    """        if (position == _routeTrack18.PointPosition20(point) && !_splineMovePublicationPending98) return previous;
        LoadedPosition(position);
        var original = _routeTrack18.OriginalHighlandEndpoint98(point);""",
    """        var original = _routeTrack18.OriginalHighlandEndpoint98(point);
        if (!_routeTrack18.HighlandEndpointAcceptsHeight98(point)) position = position with { ZBits = original.ZBits };
        if (position == _routeTrack18.PointPosition20(point) && !_splineMovePublicationPending98) return previous;
        LoadedPosition(position);""")
