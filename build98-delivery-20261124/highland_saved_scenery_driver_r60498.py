"""Carry verified Highland scenery translations into the normal saved Driver load."""

add("HighlandSavedScenery98.cs")
add("SceneAssets.HighlandSavedScenery98.cs")

edit("SurveyorHighlandObsEditor98.SceneInputs.cs",
    '''        const string supportTowerSceneSha = "9f1f74cfdd30789d54d71d8bbe051a53581ef19653c5d34241782ccc50d79e15";
        string expected = assets.Placements.Count == 1161 ? supportTowerSceneSha : SceneInputSha98;''',
    '''        string expected = assets.Placements.Count == 1161 ? HighlandSavedScenery98.ExpandedSceneSha : SceneInputSha98;''')
edit("SurveyorHighlandObsEditor98.SceneInputs.cs",
    '''            uint sector = (uint)(ushort)position.SectorX | ((uint)(ushort)position.SectorY << 16);
            var (board, local) = NativeTerrainProjection.Normalize(sector, new(position.X, position.Y, position.Z));
            var world = new Vector3(local.X + (short)board * 720f, local.Z, -(local.Y + (short)(board >> 16) * 720f));''',
    '''            var world = HighlandSavedScenery98.WorldPosition(position);''')
edit("SurveyorHighlandObsEditor98.SceneInputs.cs",
    "using OpenTK.Mathematics;\n", "")

edit("SurveyorHighlandObsEditor98.cs",
    '''                view.ReadActor(move.Actor).Position != move.Before || move.Before == move.After ||
                (move.Before.SectorX, move.Before.SectorY) != (move.After.SectorX, move.After.SectorY) ||
                !float.IsFinite(move.After.X) || !float.IsFinite(move.After.Y) || !float.IsFinite(move.After.Z) ||
                move.After.X is < 0 or >= 720 || move.After.Y is < 0 or >= 720)''',
    '''                view.ReadActor(move.Actor).Position != move.Before || !ValidMovePosition98(move.Before, move.After))''')
edit("SurveyorHighlandObsEditor98.cs",
    '''        var original = new SurveyorNativeRecords(_routeView, 0, 9);
        var current = new SurveyorNativeRecords(routeView, 0, 9);
        var moves = new List<Move>();
        foreach (var actor in EditableScenery.Values.OrderBy(row => row.Id))
        {
            var before = original.ReadActor(actor.Id).Position;
            var after = current.ReadActor(actor.Id).Position;
            if (before != after) moves.Add(new(actor.Id, actor.Source, before, after));
        }
        if (!routeView.AsSpan().SequenceEqual(ReplayMoves(moves)))
            throw new InvalidDataException("Highland OBS view changed outside the proven scenery position fields.");
        return moves.AsReadOnly();
    }''',
    '''        return ReviewMovePositions98(_routeView, routeView, MovableActorIds98 ?? EditableScenery.Keys.ToHashSet())
            .Select(move => new Move(move.Actor, EditableScenery[move.Actor].Source, move.Before, move.After)).ToArray();
    }

    internal static IReadOnlyList<(uint Actor, SurveyorNativeCoordinate Before, SurveyorNativeCoordinate After)>
        ReviewMovePositions98(byte[] originalView, byte[] routeView, IReadOnlySet<uint> movable)
    {
        var replay = new SurveyorNativeRecords(originalView, 0, 9);
        var current = new SurveyorNativeRecords(routeView, 0, 9);
        var moves = new List<(uint, SurveyorNativeCoordinate, SurveyorNativeCoordinate)>();
        foreach (uint actor in movable.OrderBy(id => id))
        {
            var before = replay.ReadActor(actor).Position;
            var after = current.ReadActor(actor).Position;
            if (before == after) continue;
            if (!ValidMovePosition98(before, after))
                throw new InvalidDataException("Highland scenery move escaped its original actor or board.");
            replay.SetActorPose(actor, after);
            moves.Add((actor, before, after));
        }
        if (!routeView.AsSpan().SequenceEqual(replay.Encode()))
            throw new InvalidDataException("Highland OBS view changed outside the proven scenery position fields.");
        return moves.AsReadOnly();
    }

    private static bool ValidMovePosition98(SurveyorNativeCoordinate before, SurveyorNativeCoordinate after) =>
        before != after && (before.SectorX, before.SectorY) == (after.SectorX, after.SectorY) &&
        float.IsFinite(after.X) && float.IsFinite(after.Y) && float.IsFinite(after.Z) &&
        after.X is >= 0 and < 720 && after.Y is >= 0 and < 720;''')

edit("UserNativeEnvelopeAdmission93.cs",
    "||SceneryConversion is not null||WaterConversion",
    "||SceneryConversion is not null||HighlandScenery98 is not null||WaterConversion")
edit("UserNativeEnvelopeAdmission93.cs",
    "    internal IReadOnlyDictionary<uint,sbyte>? HighlandJunctionBranches98 { get; init; }",
    '''    internal IReadOnlyDictionary<uint,sbyte>? HighlandJunctionBranches98 { get; init; }
    internal HighlandSavedScenery98? HighlandScenery98 { get; init; }''')
edit("UserNativeEnvelopeAdmission93.cs",
    "        IReadOnlyDictionary<uint,sbyte>? highlandBranches = null;",
    '''        IReadOnlyDictionary<uint,sbyte>? highlandBranches = null;
        HighlandSavedScenery98? highlandScenery = null;
        bool admittedHighlandScenery = false;''')
edit("UserNativeEnvelopeAdmission93.cs",
    '''                if(remaining is null&&changed.Contains("route/mapfile.obs")&&changed.All(k=>k is "route/mapfile.gnd" or "route/mapfile.obs"))
                    conversion=UserSceneryPoseConversion93.Prepare(assets,scene,basis.RuntimeRouteId,root,pins,physicalOriginal,raw,water,height);''',
    '''                if (remaining is null && changed.SequenceEqual(new[] { HighlandSavedScenery98.RouteMember }) &&
                    HighlandProfile4Session98.Matches(basis.RuntimeRouteId, basis.RuntimeSessionId) &&
                    basis.NativeRouteKuid == HighlandProfile4Placement98.RouteKuid &&
                    basis.NativeProfileKuid == HighlandProfile4Placement98.ProfileKuid &&
                    basis.SourceSha256 == HighlandProfile4Placement98.ProfileSha)
                    highlandScenery = HighlandSavedScenery98.Prepare(scene, pins, physicalOriginal, raw);
                else if(remaining is null&&changed.Contains("route/mapfile.obs")&&changed.All(k=>k is "route/mapfile.gnd" or "route/mapfile.obs"))
                    conversion=UserSceneryPoseConversion93.Prepare(assets,scene,basis.RuntimeRouteId,root,pins,physicalOriginal,raw,water,height);''')
edit("UserNativeEnvelopeAdmission93.cs",
    "&&water is null&&conversion is null&&height is null",
    "&&water is null&&conversion is null&&highlandScenery is null&&height is null")
edit("UserNativeEnvelopeAdmission93.cs",
    '''            if ((authored.HighlandEndpoints98 is not null || authored.HighlandRoster98 is not null) &&''',
    '''            admittedHighlandScenery = highlandScenery is not null &&
                differences.All(row => row.Member == HighlandSavedScenery98.RouteMember ||
                    layerMetadata?.CurrentSha256.ContainsKey(row.Member) == true);
            if ((authored.HighlandEndpoints98 is not null || authored.HighlandRoster98 is not null) &&''')
edit("UserNativeEnvelopeAdmission93.cs",
    "(differences.Count != 0 && layerMetadata is not { OnlyMetadataChanges: true })))",
    "(differences.Count != 0 && !admittedHighlandScenery && layerMetadata is not { OnlyMetadataChanges: true })))")
edit("UserNativeEnvelopeAdmission93.cs",
    "{conversion=null;water=null;height=null;track=null;topology=null;remaining=null;layerMetadata=null;differences.Add",
    "{conversion=null;water=null;height=null;track=null;topology=null;remaining=null;layerMetadata=null;admittedHighlandScenery=false;differences.Add")
edit("UserNativeEnvelopeAdmission93.cs",
    "            HighlandJunctionBranches98=differences.Count==0 ||",
    '''            HighlandScenery98=admittedHighlandScenery ? highlandScenery : null,
            HighlandJunctionBranches98=differences.Count==0 || admittedHighlandScenery ||''')

edit("UserSessionSourceCoordinator93.cs",
    "        var source = PrepareNativeTopology93(original, closedGeometry);",
    '''        var source = PrepareNativeTopology93(original, closedGeometry);
        if (Native.HighlandScenery98 is { } scenery)
            source = source.WithHighlandSavedScenery98(scenery, Native.OriginalBundle);''')
edit("UserSessionSourceCoordinator93.cs",
    '''    public void RequireSceneConversionBound(Scene scene)
    {''',
    '''    public void RequireSceneConversionBound(Scene scene)
    {
        if (Native.HighlandScenery98 is { } scenery && !ReferenceEquals(scenery, scene.Assets.AppliedHighlandScenery98))
            throw new InvalidDataException("The actual scene did not adopt the reviewed Highland scenery placements.");''')
