"""Run the pinned Highland scene review before the generic version-3 save reader."""

owner = "UserNativeEnvelopeAdmission93.cs"
edit(owner,
    '''                if((fullLayers93||changed.Any(k=>remainingMembers93.Contains(k)))&&changed.All(remainingMembers93.Contains))''',
    '''                if (!fullLayers93 && changed.SequenceEqual(new[] { HighlandSavedScenery98.RouteMember }) &&
                    HighlandProfile4Session98.Matches(basis.RuntimeRouteId, basis.RuntimeSessionId) &&
                    basis.NativeRouteKuid == HighlandProfile4Placement98.RouteKuid &&
                    basis.NativeProfileKuid == HighlandProfile4Placement98.ProfileKuid &&
                    basis.SourceSha256 == HighlandProfile4Placement98.ProfileSha)
                    highlandScenery = HighlandSavedScenery98.Prepare(scene, pins, physicalOriginal, raw);
                else if((fullLayers93||changed.Any(k=>remainingMembers93.Contains(k)))&&changed.All(remainingMembers93.Contains))''')
edit(owner,
    '''                if (remaining is null && changed.SequenceEqual(new[] { HighlandSavedScenery98.RouteMember }) &&
                    HighlandProfile4Session98.Matches(basis.RuntimeRouteId, basis.RuntimeSessionId) &&
                    basis.NativeRouteKuid == HighlandProfile4Placement98.RouteKuid &&
                    basis.NativeProfileKuid == HighlandProfile4Placement98.ProfileKuid &&
                    basis.SourceSha256 == HighlandProfile4Placement98.ProfileSha)
                    highlandScenery = HighlandSavedScenery98.Prepare(scene, pins, physicalOriginal, raw);
                else if(remaining is null&&changed.Contains("route/mapfile.obs")&&changed.All(k=>k is "route/mapfile.gnd" or "route/mapfile.obs"))''',
    '''                if(highlandScenery is null&&remaining is null&&changed.Contains("route/mapfile.obs")&&changed.All(k=>k is "route/mapfile.gnd" or "route/mapfile.obs"))''')
