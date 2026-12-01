"""Back the existing Surveyor junction tool with scoped Highland Track/VTX edits."""

add("SurveyorHighlandJunctionBank98.cs")
add("SurveyorEditorSession.HighlandJunctions98.cs")

edit("SurveyorAuthoring93.cs", """    SurveyorStockJunctionMove98[]? StockJunctionMoves98=null);""",
    """    SurveyorStockJunctionMove98[]? StockJunctionMoves98=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    SurveyorHighlandJunctionEdits98? HighlandJunctions98=null);""")

edit("SurveyorAuthoring93.cs", """        if (value.ProfileJunctions98 is { } points &&""",
    """        if (value.HighlandJunctions98 is { } highlandJunctions)
            SurveyorHighlandJunctionBank98.ValidateDocument(value, highlandJunctions);
        if (value.ProfileJunctions98 is { } points &&""")

edit("HighlandTrackTargets98.cs", """    private static NativeTrackCoordinate Coordinate(JsonElement row)""",
    """    internal static JsonDocument ReadEditorJunctionSource98(string directory)
    {
        _ = Names(directory);
        return Read(directory);
    }

    private static NativeTrackCoordinate Coordinate(JsonElement row)""")

edit("HighlandProfile4Points98.cs", """    internal static IReadOnlyDictionary<uint, sbyte> Read(string directory, AuthoredRouteData route, byte[] entry)""",
    """    internal static IReadOnlyDictionary<uint, sbyte> Read(string directory, AuthoredRouteData route, byte[] entry,
        Dictionary<uint, string>? sourceRecordHashes = null)""")

edit("HighlandProfile4Points98.cs", """                    throw new InvalidDataException("Foreign or repeated Steaming Chips source junction.");
            }""",
    """                    throw new InvalidDataException("Foreign or repeated Steaming Chips source junction.");
                sourceRecordHashes?.Add(key, PreparedLocalVehicleStore98.Hash(data.AsSpan(at, 10).ToArray()));
            }""")

edit("SurveyorEditorSession.Junction27.cs", """            if (occupied.Add(actor.Knot)) yield return (key, actor.Knot, actor.Layer);
        var packet = _routeTrack18.CurrentSource20;""",
    """            if (occupied.Add(actor.Knot)) yield return (key, actor.Knot, actor.Layer);
        if (_highlandJunctions98 is { } highland)
            foreach (var lever in highland.Targets.Values)
                if (occupied.Add(lever.Knot)) yield return (new(false, lever.Actor), lever.Knot, lever.Layer);
        var packet = _routeTrack18.CurrentSource20;""")

edit("SurveyorEditorSession.Junction27.cs", """        Ready();
        if (!key.Session && !AllowsRouteEditing && AllowsSessionEditing)""",
    """        Ready();
        if (HighlandJunctionTarget98(key) is { } highland)
        {
            if (!MayToggleJunction98(key, highland.Layer))
                throw new InvalidOperationException("That Highland lever is hidden, locked or outside the selected editor bank.");
            return _highlandJunctions98!.Cycle(key.Id, HighlandJunctionScope98());
        }
        if (!key.Session && !AllowsRouteEditing && AllowsSessionEditing)""")

edit("SurveyorProfileJunctions98.cs", """            if ((LayerFlagsCached97f10(layer)&6)!=0) return false;
            if (key.Session ? AllowsSessionEditing : AllowsRouteEditing) return true;""",
    """            if ((LayerFlagsCached97f10(layer)&6)!=0) return false;
            if (HighlandJunctionTarget98(key) is { } target)
                return layer == target.Layer && (AllowsRouteEditing || AllowsSessionEditing) &&
                    _highlandJunctions98!.CanEdit(key.Id, HighlandJunctionScope98());
            if (key.Session ? AllowsSessionEditing : AllowsRouteEditing) return true;""")

edit("SurveyorProfileJunctions98.cs", """        private sbyte ReadStockJunctionBranch98(SurveyorActorKey key,uint knot)
        {
            if (key.Session""",
    """        private sbyte ReadStockJunctionBranch98(SurveyorActorKey key,uint knot)
        {
            if (HighlandJunctionTarget98(key) is { } highland && highland.Knot == knot)
                return _highlandJunctions98!.Read(key.Id, HighlandJunctionScope98());
            if (key.Session""")

edit("SurveyorToggleJunctionBody98.cs", """                ? generated.Model.Row3.Xyz : Source(key.Session).StockJunctionToggleBody98(key.Id);""",
    """                ? generated.Model.Row3.Xyz : HighlandJunctionTarget98(key)?.Position ?? Source(key.Session).StockJunctionToggleBody98(key.Id);""")

edit("SurveyorEditedJunctionArrows98.cs", """            var named = names.Where(row => row.SourceRecordId89.HasValue)""",
    """            if (_highlandJunctions98 is { } highland)
                foreach (var lever in highland.Targets.Values)
                {
                    if ((LayerFlagsCached97f10(lever.Layer) & 4) != 0) continue;
                    string name = lever.Name.Length != 0 ? lever.Name : NativeMapSymbol.FallbackName(NativeMapNameFamily.Junction, 0, lever.Actor);
                    var state = highland.Read(lever.Actor, HighlandJunctionScope98());
                    foreach (var arrow in BuildJunctionBranches98(packet, route, lever.Knot, lever.Handle, lever.Forward,
                        lever.Position, lever.Axis, null, state)) yield return arrow with { Name = name };
                }

            var named = names.Where(row => row.SourceRecordId89.HasValue)""")

edit("SurveyorEditedJunctionArrows98.cs", """                if ((LayerFlagsCached97f10(actor.Layer) & 4) != 0 || IsPassiveStockJunctionMove98(actor) ||""",
    """                if (HighlandJunctionTarget98(new(actor.Session, actor.Id)) is not null ||
                    (LayerFlagsCached97f10(actor.Layer) & 4) != 0 || IsPassiveStockJunctionMove98(actor) ||""")
