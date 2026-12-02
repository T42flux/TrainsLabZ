"""Seat legacy Driver's explicit local-rail detail roles on the active rail curve."""

add("ClassicImportedRailPath98.cs")

edit("TrackNetwork.cs", """            var resolved=new List<int>();float length=0;
""", """            // Portable style runs contain only the two base KUID words. The
            // admitted asset still has to match the exact saved revision.
            string sourceStyle = record.Kuid;
            if (assets.SplineAssets.TryGetValue(record.Kuid, out var imported) &&
                imported.UsesImportedSplineRoles98 && imported.Class == record.Class &&
                imported.Kuid == record.Kuid)
            {
                int baseSeparator = sourceStyle.IndexOf(':');
                int revisionSeparator = sourceStyle.IndexOf(':', baseSeparator + 1);
                if (revisionSeparator >= 0) sourceStyle = sourceStyle[..revisionSeparator];
            }
            var resolved=new List<int>();float length=0;
""")

edit("TrackNetwork.cs", """                if(styleAt[x]!=record.Kuid||styleAt[y]!=record.Kuid)
""", """                if(styleAt[x]!=sourceStyle||styleAt[y]!=sourceStyle)
""")

edit("TrackNetwork.cs", """                string sourceKuid=record.Kuid;
                if(resolved.Count==0 && a==b &&
                    authored.All(v=>source.Vertex(v)==a && styleAt[v]==sourceKuid))
""", """                if(resolved.Count==0 && a==b &&
                    authored.All(v=>source.Vertex(v)==a && styleAt[v]==sourceStyle))
""")

edit("SplineBuilder.cs", """
        var importedDetailEdges = fix23 ? EmitImportedDriverRailDetails98(assets, stats, nativeChunkyEdges) : null;
""", """
        var importedDetailEdges = fix23 ? EmitImportedDriverRailDetails98(assets, stats, nativeChunkyEdges, path) : null;
""")

edit("SplineBuilder.cs", """                    if (!assets.SplineAssets.TryGetValue(run.Kuid,
                            out asset))
""", """                    if (importedDetailEdges?.TryGetValue(edge, out asset) != true &&
                        !assets.SplineAssets.TryGetValue(run.Kuid, out asset))
""")

edit("SplineBuilder.cs", """                bool explicitRoles = importedDetailEdges?.Contains(edge) == true && UsesClassicImportedRoles98(asset!);
""", """                bool explicitRoles = importedDetailEdges?.ContainsKey(edge) == true;
""")

edit("SplineBuilder.cs", """    private static void BendModule(SceneAssets assets, SplineBuildStats stats,
        List<Vector3> path, float pathLength, SplineAssetMeshInfo info,
        float seat, float z0, float cx, float lift = TrackLift,
        float longitudinalScale = 1f, bool reverseRun = false, float reverseAnchor = 0f,
        bool extendEndPlanes = false)
    {
        MeshData src = assets.Meshes[info.MeshId];
        Sample(path,Math.Clamp(seat,0,pathLength),out Vector3 sourceOrigin922,out _);
""", """    private delegate void ModulePathSample98(float distance, out Vector3 position, out Vector3 direction);

    private static void BendModule(SceneAssets assets, SplineBuildStats stats,
        List<Vector3> path, float pathLength, SplineAssetMeshInfo info,
        float seat, float z0, float cx, float lift = TrackLift,
        float longitudinalScale = 1f, bool reverseRun = false, float reverseAnchor = 0f,
        bool extendEndPlanes = false, ModulePathSample98? sampleCurve = null)
    {
        MeshData src = assets.Meshes[info.MeshId];
        float originArc = Math.Clamp(seat, 0, pathLength);
        Vector3 sourceOrigin922;
        if (sampleCurve is null) Sample(path, originArc, out sourceOrigin922, out _);
        else sampleCurve(originArc, out sourceOrigin922, out _);
""")

edit("SplineBuilder.cs", """            Sample(path, s, out Vector3 pos, out Vector3 dir);
            if (extendEndPlanes) pos += dir * (arc - s);
""", """            Vector3 pos, dir;
            if (sampleCurve is null) Sample(path, s, out pos, out dir);
            else sampleCurve(s, out pos, out dir);
            if (extendEndPlanes) pos += dir * (arc - s);
""")

edit("SplineBuilder.ClassicImportedRoles98.cs", """        IReadOnlySet<int> alreadyEmitted)
""", """        IReadOnlySet<int> alreadyEmitted, SmoothRailPath? railPath)
""")

edit("SplineBuilder.ClassicImportedRoles98.cs", """    private static HashSet<int>? EmitImportedDriverRailDetails98""",
     """    private static Dictionary<int, SplineAssetInfo>? EmitImportedDriverRailDetails98""")

edit("SplineBuilder.ClassicImportedRoles98.cs", """        var edgesWithDetails = new HashSet<int>();""",
     """        var edgesWithDetails = new Dictionary<int, SplineAssetInfo>();""")

edit("SplineBuilder.ClassicImportedRoles98.cs", """            EmitImportedRailDetails98(assets, stats, asset, path.Select(assets.Track.Vertex).ToList());
""", """            var points = path.Select(assets.Track.Vertex).ToList();
            Vector3 authoredStart = new(link.A[0], link.A[1], link.A[2]);
            bool reverseSource = (points[0] - authoredStart).Length >= .01f;
            if (reverseSource) points.Reverse();
            ClassicImportedRailPath98? curve = railPath is null ? null :
                new(railPath, assets.Track, path, edges, reverseSource);
            EmitImportedRailDetails98(assets, stats, asset, points, curve);
""")

edit("SplineBuilder.ClassicImportedRoles98.cs", """            edgesWithDetails.UnionWith(edges);
""", """            foreach (int edge in edges)
                if (!edgesWithDetails.TryAdd(edge, asset))
                    throw new InvalidDataException($"Rail edge {edge} has multiple imported spline owners.");
""")

edit("SplineBuilder.ClassicImportedRoles98.cs", """        List<Vector3> points)
    {
        float length = PolylineLength(points);
""", """        List<Vector3> points, ClassicImportedRailPath98? curve = null)
    {
        float length = curve?.Length ?? PolylineLength(points);
""")

edit("SplineBuilder.ClassicImportedRoles98.cs", """                BendModule(assets, stats, points, length, piece, seat, origin, 0f);
""", """                BendModule(assets, stats, points, length, piece, seat, origin, 0f,
                    sampleCurve: curve is null ? null : curve.Sample);
""")
