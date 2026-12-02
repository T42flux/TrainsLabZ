"""Persist a verified map-only editor save and reopen it from the normal Routes browser."""

edit("SurveyorSourceGeometry20.cs",
    """                    if (_lastBuildPacket98 is { } prior && prior.TerrainSha256 == terrainHash &&
                        prior.ExternalLodModules98 is { } oldModules && oldModules.TryGetValue(link.Id, out var retainedLod) &&
                        retainedLod.Length != 0 && ReferenceEquals(retainedLod[0].Asset, lodStyle) &&
                        prior.CurveWords[link.Id].AsSpan().SequenceEqual(words[link.Id]) &&
                        prior.Projection!.Owners[link.Id] == projection.Owners[link.Id])""",
    """                    if (_lastBuildPacket98 is { } priorLod && priorLod.TerrainSha256 == terrainHash &&
                        priorLod.ExternalLodModules98 is { } oldModules && oldModules.TryGetValue(link.Id, out var retainedLod) &&
                        retainedLod.Length != 0 && ReferenceEquals(retainedLod[0].Asset, lodStyle) &&
                        priorLod.CurveWords[link.Id].AsSpan().SequenceEqual(words[link.Id]) &&
                        priorLod.Projection!.Owners[link.Id] == projection.Owners[link.Id])""")

add("NorthbayRouteEditorResume98.cs")
edit("TrainzLabWindow.SurveyorEditor90.cs",
    """            var session=explicitSource??SurveyorBrowserSession90(routes)??throw new InvalidOperationException("No selected source profile.");
            var content = ReadSurveyorContent90(session, true, out var verifiedBundle);""",
    """            var session=explicitSource??SurveyorBrowserSession90(routes)??throw new InvalidOperationException("No selected source profile.");
            if (routes && SurveyorNorthbayRouteOnly98.Matches(session) &&
                NorthbayRouteEditorResume98.Read(_options.StateDir) is { } saved)
            {
                ReopenSurveyorBundleScoped98(saved.Path, false, saved.ManifestSha256);
                return;
            }
            var content = ReadSurveyorContent90(session, true, out var verifiedBundle);""")
edit("TrainzLabWindow.SurveyorEditor90.cs",
    """    private void ReopenSurveyorBundleScoped98(string directory, bool? sessionScope)
    {
        var resolved=ResolveSurveyorSavedContext22(directory, sessionScope);""",
    """    private void ReopenSurveyorBundleScoped98(string directory, bool? sessionScope, string? expectedManifest = null)
    {
        var resolved=ResolveSurveyorSavedContext22(directory, sessionScope, expectedManifest);""")
edit("TrainzLabWindow.SurveyorEditor90.cs",
    """            OnManualSurveyorEnvelopeSaved93(receipt.Destination,receipt.EnvelopeManifestSha25698!);""",
    """            if (_surveyorCurrentContent90 is { RouteOnly98: true })
            {
                NorthbayRouteEditorResume98.Write(parent, receipt.Destination, receipt.EnvelopeManifestSha25698!);
                _svLatestManualSave98 = null;
                _shellMessage = "Northbay County route saved.";
                return receipt.Destination;
            }
            OnManualSurveyorEnvelopeSaved93(receipt.Destination,receipt.EnvelopeManifestSha25698!);""")

edit("TrainzLabWindow.SurveyorSavedContext22.cs",
    """    private SurveyorSavedContext22 ResolveSurveyorSavedContext22(string directory, bool? sessionScope = null)""",
    """    private SurveyorSavedContext22 ResolveSurveyorSavedContext22(string directory, bool? sessionScope = null,
        string? expectedManifest = null)""")
edit("TrainzLabWindow.SurveyorSavedContext22.cs",
    """        if(SurveyorAuthoringStore93.IsEnvelope(directory))
        {
            (authoring93,nativeDirectory93)=SurveyorAuthoringStore93.OpenEnvelope98(directory);""",
    """        if(expectedManifest is not null || SurveyorAuthoringStore93.IsEnvelope(directory))
        {
            (authoring93,nativeDirectory93)=SurveyorAuthoringStore93.OpenEnvelope98(directory, expectedManifest);""")
edit("TrainzLabWindow.SurveyorSavedContext22.cs",
    """        bool routeOnly98=SurveyorNorthbayRouteOnly98.Matches(authoring93);""",
    """        bool routeOnly98=SurveyorNorthbayRouteOnly98.Matches(authoring93);
        if (expectedManifest is not null && !routeOnly98)
            throw new InvalidDataException("The saved Northbay route locator points to a different editor document.");""")
edit("SurveyorAuthoringStore93.cs",
    """    internal static (SurveyorAuthoringDocument93 Document, string NativeDirectory) OpenEnvelope98(string directory)
        => ReadEnvelope98(directory,hashNative:true);""",
    """    internal static (SurveyorAuthoringDocument93 Document, string NativeDirectory) OpenEnvelope98(string directory,
        string? expectedManifest = null) => ReadEnvelope98(directory,hashNative:true,expectedManifest:expectedManifest);""")

edit("TrainzLabWindow.SurveyorExit98.cs",
    """            if (envelope is null) return;
            _svExitEnvelope98=envelope;""",
    """            if (envelope is null) return;
            if (_surveyorCurrentContent90 is { RouteOnly98: true }) { Exit(); return; }
            _svExitEnvelope98=envelope;""")
edit("TrainzLabWindow.Surveyor96.cs",
    """        if (editor.HasFault) { _shellMessage = "Repair or discard the failed edit before driving."; return; }
        if (_svDriverPending96""",
    """        if (editor.HasFault) { _shellMessage = "Repair or discard the failed edit before driving."; return; }
        if (_surveyorCurrentContent90 is { RouteOnly98: true })
        {
            _shellMessage = "Select an initialized Northbay session to start Driver.";
            return;
        }
        if (_svDriverPending96""")
