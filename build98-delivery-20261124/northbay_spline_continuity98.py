"""Use exact deck and rail cell lengths instead of decorative overhang bounds."""

edit("SplineBuilder.NorthbayFittedRail98.cs",
    """            asset.Kuid == NorthbayFittedRailWire98;""",
    """            asset.Kuid is NorthbayFittedRailWire98 or "33632005:38180" or "67186437:38232";""")
edit("SplineBuilder.NorthbayFittedRail98.cs",
    """        // This stitched asset declares 4 m cells with a nominal 2.44 m body.
        // Fit the original, shared mesh group inside every authored cell.
        var body = asset.Roles["body"];
        var (firstZ, lastZ) = GroupZSpan(assets, body);
        float bodyLength = lastZ - firstZ;
        var curve = state.Curve ?? throw new InvalidDataException("Northbay rail has no native curve.");
        if (asset.SegmentLengthM != 4f || body.Count != 3 || MathF.Abs(bodyLength - 2.44f) > .001f ||
            !(state.TraversalLength > 0f) || !(curve.Length > 0f))""",
    """        // The short stitched body must fill its entire cell. The two trestles
        // have exact rail heads at the authored period and longer timber parts.
        var body = asset.Roles["body"];
        var (firstZ, lastZ) = GroupZSpan(assets, body);
        bool shortBody = asset.Kuid == NorthbayFittedRailWire98;
        float authoredPeriod = asset.Kuid switch
        {
            NorthbayFittedRailWire98 => 4f,
            "33632005:38180" => 5.4864f,
            "67186437:38232" => 4.88f,
            _ => throw new InvalidDataException("Unknown fitted Northbay rail style."),
        };
        var curve = state.Curve ?? throw new InvalidDataException("Northbay rail has no native curve.");
        if (MathF.Abs(asset.SegmentLengthM - authoredPeriod) > .00001f || body.Count != 3 ||
            shortBody && MathF.Abs(lastZ - firstZ - 2.44f) > .001f ||
            !(state.TraversalLength > 0f) || !(curve.Length > 0f))""")
edit("SplineBuilder.NorthbayFittedRail98.cs",
    """        int sections = Math.Max(1, checked((int)(state.TraversalLength / asset.SegmentLengthM + .5f)));""",
    """        float localOrigin = shortBody ? firstZ : 0f;
        float localLength = shortBody ? lastZ - firstZ : asset.SegmentLengthM;
        int sections = Math.Max(1, checked((int)(state.TraversalLength / asset.SegmentLengthM + .5f)));""")
edit("SplineBuilder.NorthbayFittedRail98.cs",
    """                        float arc = localZ <= firstZ ? start : localZ >= lastZ ? end :
                            start + ((localZ - firstZ) / bodyLength) * (end - start);
                        Vector3 direction = NativeVehicleRenderPlacement.ToRender(curve.PlanarTangentAt(arc));
                        frame = (Point(arc) + new Vector3(0f, TrackLift, 0f), Orient(direction));""",
    """                        float fraction = (localZ - localOrigin) / localLength;
                        float arc = fraction == 0f ? start : fraction == 1f ? end : start + fraction * (end - start);
                        float sample = Math.Clamp(arc, 0f, curve.Length);
                        Vector3 direction = NativeVehicleRenderPlacement.ToRender(curve.PlanarTangentAt(sample));
                        Vector3 centerlinePoint = Point(sample) + direction.Normalized() * (arc - sample);
                        frame = (centerlinePoint + new Vector3(0f, TrackLift, 0f), Orient(direction));""")

edit("SplineBuilder.cs",
    """        // End pieces seat the abutments (piers / truss portals) once per run,""",
    """        bool originalPonyDeck = assets.MapId == NorthbayFreeDrive98.MapId && assets.SourceRailTopology98 &&
            asset.Kuid == "63290:38004" && asset.SegmentLengthM == 2.286f;
        if (originalPonyDeck)
        {
            // Exact source length and endlength. Timber and dirt extend beyond these cells.
            mainLen = asset.SegmentLengthM;
            startLen = endLen = 2.794f;
            mainZ0 = startZ0 = endZ0 = 0f;
        }
        // End pieces seat the abutments (piers / truss portals) once per run,""")
edit("SplineBuilder.cs",
    """                    longitudinalScale: scale);
                modules++;""",
    """                    longitudinalScale: scale, extendEndPlanes: originalPonyDeck);
                modules++;""")
edit("SplineBuilder.cs",
    """        float longitudinalScale = 1f, bool reverseRun = false, float reverseAnchor = 0f)""",
    """        float longitudinalScale = 1f, bool reverseRun = false, float reverseAnchor = 0f,
        bool extendEndPlanes = false)""")
edit("SplineBuilder.cs",
    """            float s = Math.Clamp(seat + run * longitudinalScale, 0f, pathLength);
            Sample(path, s, out Vector3 pos, out Vector3 dir);
            Matrix4 rot = Orient(dir);""",
    """            float arc = seat + run * longitudinalScale;
            float s = Math.Clamp(arc, 0f, pathLength);
            Sample(path, s, out Vector3 pos, out Vector3 dir);
            if (extendEndPlanes) pos += dir * (arc - s);
            Matrix4 rot = Orient(dir);""")
edit("SplineBuilder.cs",
    """            float mainLen = m1 - m0, startLen = s1 - s0, endLen = e1 - e0;
            void Emit(List<SplineAssetMeshInfo> group, float seat, float z0, float scale = 1f)""",
    """            float mainLen = m1 - m0, startLen = s1 - s0, endLen = e1 - e0;
            bool originalHoweDeck = assets.MapId == NorthbayFreeDrive98.MapId && assets.SourceRailTopology98 &&
                handle.Kuid == "63290:37002" && asset.SegmentLengthM == 2.286f;
            if (originalHoweDeck)
            {
                mainLen = asset.SegmentLengthM;
                startLen = endLen = 2.794f;
                m0 = s0 = 0f;
                // The end deck mesh has this original longitudinal offset.
                e0 = 0.0018100738525390625f;
            }
            void Emit(List<SplineAssetMeshInfo> group, float seat, float z0, float scale = 1f)""")
edit("SplineBuilder.cs",
    """                        RoadBridgeLift, scale);
                    stats.RoadBridgeModules++;""",
    """                        RoadBridgeLift, scale, extendEndPlanes: originalHoweDeck);
                    stats.RoadBridgeModules++;""")
