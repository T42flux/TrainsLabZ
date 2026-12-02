"""Reuse lossless mesh backing and unchanged saved curve bounds during Highland drags."""

edit("SurveyorSourceGeometry20.cs",
    """            bool packedSource = _actual.MapId == NativeRouteContent111.Rosworth;
            bool coldRosworth = packedSource && _lastBuildPacket98 is null;""",
    """            bool rosworth = _actual.MapId == NativeRouteContent111.Rosworth;
            bool packedSource = rosworth || source.HighlandCurves98 is not null;
            bool coldRosworth = rosworth && _lastBuildPacket98 is null;""")

edit("NativePortCurveCatalog.cs",
    """            FinishSplineControls98(state, saved.Curve);
            state.TraversalLength = saved.Curve.Length;""",
    """            if (_previousSurveyorSamples98 is { } highlandSamples && highlandSamples.TryGetValue(handle, out var highlandPrior) &&
                highlandPrior.Sector == saved.Sector && highlandPrior.Cache.ControlsValid && !highlandPrior.Building &&
                ReferenceEquals(highlandPrior.Curve, saved.Curve))
            {
                state.Cache.ReplaceControls(saved.Curve);
                state.Bounds = highlandPrior.Bounds;
                state.Building = false;
            }
            else FinishSplineControls98(state, saved.Curve);
            state.TraversalLength = saved.Curve.Length;""")
