"""Select and fit explicit roles on ordinary locally imported Classic splines."""

add("SplineBuilder.ClassicImportedRoles98.cs")

edit("SceneData.cs", '''public sealed class SplineAssetInfo

{
''', '''public sealed class SplineAssetInfo

{

    internal bool UsesImportedSplineRoles98 { get; init; }
''')

edit("LocalKuidAddons98.cs", '''            Kuid = wire, Class = clazz, Username = name, Spline = bridge is null, SegmentLengthM = length, Meshes = meshes,''',
     '''            UsesImportedSplineRoles98 = bridge is null,
            Kuid = wire, Class = clazz, Username = name, Spline = bridge is null, SegmentLengthM = length, Meshes = meshes,''')

owner = "SplineBuilder.cs"
edit(owner, '''        var carriedRoadPairs = carriedRoadEdges.Select(e => ((int)spline.Edges[e*2],(int)spline.Edges[e*2+1])).ToHashSet();''',
     '''        var carriedRoadPairs = carriedRoadEdges.Select(e => ((int)spline.Edges[e*2],(int)spline.Edges[e*2+1])).ToHashSet();
        var importedDirections = fix24 ? ImportedSplineDirections98(assets, clazz) : null;''')

edit(owner, '''                SplineModulePlan98? plan;
                if (modulePlans is null)''', '''                if (importedDirections is not null && UsesClassicImportedRoles98(asset) &&
                    !carriedRoadPairs.Contains((chain[k], chain[k + 1])) && !carriedRoadPairs.Contains((chain[k + 1], chain[k])))
                {
                    int end = k + 1;
                    bool authored = importedDirections.TryGetValue((chain[k], chain[k + 1]), out var directed);
                    while (end + 1 < cn && drawRun[chain[end]] == runIndex &&
                        !IsRailConnector(clazz, chainPts[end], chainPts[end + 1], connectors) &&
                        !carriedRoadPairs.Contains((chain[end], chain[end + 1])) && !carriedRoadPairs.Contains((chain[end + 1], chain[end])) &&
                        (authored ? importedDirections.TryGetValue((chain[end], chain[end + 1]), out var following) && following == directed
                                  : !importedDirections.ContainsKey((chain[end], chain[end + 1]))))
                        end++;
                    var section = chainPts[k..(end + 1)].ToList();
                    bool[]? preserve = preserveRoadHeight?[k..end];
                    if (authored && !directed.Forward)
                    {
                        section.Reverse();
                        if (preserve is not null) Array.Reverse(preserve);
                    }
                    bool conform = fix23 && clazz == "road" && RunClassEquals(assets, styles, runAt[chain[k]], clazz);
                    EmitImportedClassSpline98(assets, stats, asset, section, preserve, lift, conform, corridor, network);
                    if (conform && assets.Terrain is { Sections.Count: > 0 })
                    {
                        if (preserve is not null && preserve.All(value => value)) stats.RoadAuthoredPieces++;
                        else stats.RoadConformedPieces++;
                    }
                    dist = nextAt = chainArc[end];
                    k = end - 1;
                    continue;
                }
                SplineModulePlan98? plan;
                if (modulePlans is null)''')

edit(owner, '''        int[] runAt = RunLookup(track.VertexCount, assets.TrackStyles);''',
     '''        var importedDetailEdges = fix23 ? EmitImportedDriverRailDetails98(assets, stats, nativeChunkyEdges) : null;
        int[] runAt = RunLookup(track.VertexCount, assets.TrackStyles);''')

edit(owner, '''                float period = Period(asset!);
                List<SplineAssetMeshInfo> meshes = AllMeshes(assets, asset!);''',
     '''                bool explicitRoles = importedDetailEdges?.Contains(edge) == true && UsesClassicImportedRoles98(asset!);
                float period = explicitRoles ? ImportedSplinePeriod98(asset!) : Period(asset!);
                List<SplineAssetMeshInfo> meshes = explicitRoles ? ImportedSplineModule(assets, asset!, "body").Meshes : AllMeshes(assets, asset!);''')

edit(owner, '''        bool[]? preserveHeight = null, float lift = RoadLift)
    {
        if(_roadBatch926 is{}batch)''', '''        bool[]? preserveHeight = null, float lift = RoadLift, float? sourceOrigin = null, float? sourceSpan = null)
    {
        if(_roadBatch926 is{}batch)''')

edit(owner, '''corridor,kuid,network,preserveHeight,lift),assets.Meshes''', '''corridor,kuid,network,preserveHeight,lift,sourceOrigin,sourceSpan),assets.Meshes''')
edit(owner, '''corridor,kuid,network,preserveHeight,lift);''', '''corridor,kuid,network,preserveHeight,lift,sourceOrigin,sourceSpan);''')

edit(owner, '''        bool[]? preserveHeight = null, float lift = RoadLift)
    {
        MeshData src = assets.Meshes[info.MeshId];''', '''        bool[]? preserveHeight = null, float lift = RoadLift, float? sourceOrigin = null, float? sourceSpan = null)
    {
        MeshData src = assets.Meshes[info.MeshId];''')

edit(owner, '''        float z0 = src.AabbMin.Z;
        float zLen = MathF.Max(1e-3f, src.AabbMax.Z - z0);''',
     '''        float z0 = sourceOrigin ?? src.AabbMin.Z;
        float zLen = sourceSpan ?? MathF.Max(1e-3f, src.AabbMax.Z - z0);''')

edit("SplineBuilder.Surveyor20.cs", '''            var meshes=AllMeshes(view,asset);float period=Period(asset);
            if(meshes.Count==0||!float.IsFinite(period)||period<=0)throw new InvalidDataException("Original rail mesh/period is unresolved.");
            for(float seat=0;seat<length;seat+=period)
            foreach(var mesh in meshes)BendSurveyorRail20(view,stats,actualCurrentPath,length,mesh,seat);''',
     '''            bool explicitRoles = UsesClassicImportedRoles98(asset);
            var meshes = explicitRoles ? ImportedSplineModule(view, asset, "body").Meshes : AllMeshes(view, asset);
            float period = explicitRoles ? ImportedSplinePeriod98(asset) : Period(asset);
            if(meshes.Count==0||!float.IsFinite(period)||period<=0)throw new InvalidDataException("Original rail mesh/period is unresolved.");
            for(float seat=0;seat<length;seat+=period)
            foreach(var mesh in meshes)BendSurveyorRail20(view,stats,actualCurrentPath,length,mesh,seat);
            if (explicitRoles) EmitImportedRailDetails98(view, stats, asset, actualCurrentPath);''')
