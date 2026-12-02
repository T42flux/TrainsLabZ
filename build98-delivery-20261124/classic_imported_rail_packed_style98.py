"""Resolve imported spline owners from the saved packed KUID and projected style."""

edit("TrackNetwork.cs", """            string sourceStyle = record.Kuid;
            if (assets.SplineAssets.TryGetValue(record.Kuid, out var imported) &&
                imported.UsesImportedSplineRoles98 && imported.Class == record.Class &&
                imported.Kuid == record.Kuid)
            {
                int baseSeparator = sourceStyle.IndexOf(':');
                int revisionSeparator = sourceStyle.IndexOf(':', baseSeparator + 1);
                if (revisionSeparator >= 0) sourceStyle = sourceStyle[..revisionSeparator];
            }
""", """            string exactStyle = record.Kuid, sourceStyle = exactStyle;
            if (assets.SplineAssets.TryGetValue(exactStyle, out var imported) &&
                imported.UsesImportedSplineRoles98 && imported.Class == record.Class &&
                imported.Kuid == exactStyle)
                sourceStyle = ImportedSplineBaseStyle98(exactStyle);
            bool MatchesSourceStyle(string? style) => style == exactStyle || style == sourceStyle;
""")

edit("TrackNetwork.cs", """    public static int[] ResolveHandleSourceEdges(SceneAssets assets, uint handle,
        out LinkHandle record, SourceLinkEdgeIndex88? index88)
""", """    internal static string ImportedSplineBaseStyle98(string wire)
    {
        int separator = wire.IndexOf(':');
        if (separator <= 0 || !int.TryParse(wire.AsSpan(0, separator),
            System.Globalization.NumberStyles.AllowLeadingSign,
            System.Globalization.CultureInfo.InvariantCulture, out int packedUser))
            return wire;
        var key = new Surveyor.Native.SurveyorNativeKuid(0, unchecked((uint)packedUser));
        return FormattableString.Invariant($"{key.User}{wire[separator..]}");
    }

    public static int[] ResolveHandleSourceEdges(SceneAssets assets, uint handle,
        out LinkHandle record, SourceLinkEdgeIndex88? index88)
""")

edit("TrackNetwork.cs", """                if(styleAt[x]!=sourceStyle||styleAt[y]!=sourceStyle)
""", """                if(!MatchesSourceStyle(styleAt[x])||!MatchesSourceStyle(styleAt[y]))
""")

edit("TrackNetwork.cs", """                    authored.All(v=>source.Vertex(v)==a && styleAt[v]==sourceStyle))
""", """                    authored.All(v=>source.Vertex(v)==a && MatchesSourceStyle(styleAt[v])))
""")

edit("SplineBuilder.cs", """        int[] drawRun = RailDrawRuns(assets, runAt, stats);
""", """        var localRuns = importedDetailEdges?.Keys.Select(edge => runAt[(int)track.Edges[edge * 2]]).ToHashSet();
        int[] drawRun = RailDrawRuns(assets, runAt, stats, localRuns);
""")

edit("SplineBuilder.cs", """    private static int[] RailDrawRuns(SceneAssets assets, int[] runAt,
        SplineBuildStats stats)
""", """    private static int[] RailDrawRuns(SceneAssets assets, int[] runAt,
        SplineBuildStats stats, IReadOnlySet<int>? localRuns = null)
""")

edit("SplineBuilder.cs", """            if (IsRailRun(assets, runAt[v]))
""", """            if (localRuns?.Contains(runAt[v]) == true || IsRailRun(assets, runAt[v]))
""")

edit("SplineBuilder.cs", """                string note = $"track.bin style {kuid} is class " +
                              $"'{assets.SplineAssets[kuid].Class}', not rail/bridge: " +
""", """                string clazz = assets.SplineAssets.TryGetValue(kuid, out var asset) ? asset.Class : "unknown";
                string note = $"track.bin style {kuid} is class " +
                              $"'{clazz}', not rail/bridge: " +
""")

edit("SplineBuilder.ClassicImportedRoles98.cs", """    private static Dictionary<(int, int), (uint Owner, bool Forward)>? ImportedSplineDirections98(SceneAssets assets, string clazz)
    {
        if (!assets.SplineAssets.Values.Any(asset => asset.Class == clazz && UsesClassicImportedRoles98(asset))) return null;
        var result = new Dictionary<(int, int), (uint, bool)>();
""", """    private readonly record struct ImportedSplineDirection98(uint Owner, bool Forward, SplineAssetInfo Asset);

    private static Dictionary<(int, int), ImportedSplineDirection98>? ImportedSplineDirections98(
        SceneAssets assets, string clazz, TrackData source, List<SplineStyleRun> styles, int[] runAt)
    {
        if (!assets.SplineAssets.Values.Any(asset => asset.Class == clazz && UsesClassicImportedRoles98(asset))) return null;
        var result = new Dictionary<(int, int), ImportedSplineDirection98>();
""")

edit("SplineBuilder.ClassicImportedRoles98.cs", """                !UsesClassicImportedRoles98(asset) || !assets.SourceLinkPaths.TryGetValue(link.Handle, out var path)) continue;
            for (int i = 0; i + 1 < path.Length; i++)
            {
                int first = path[i], second = path[i + 1];
                result.TryAdd((first, second), (link.Handle, true));
                result.TryAdd((second, first), (link.Handle, false));
            }
""", """                !UsesClassicImportedRoles98(asset) || !assets.SourceLinkPaths.TryGetValue(link.Handle, out var path) ||
                path.Length < 2) continue;
            string sourceStyle = TrackNetwork.ImportedSplineBaseStyle98(link.Kuid);
            Vector3 authoredStart = new(link.A[0], link.A[1], link.A[2]);
            bool forward = (source.Vertex(path[0]) - authoredStart).Length < .01f;
            for (int i = 0; i + 1 < path.Length; i++)
            {
                int first = path[i], second = path[i + 1];
                if (!MatchesSourceStyle(first) || !MatchesSourceStyle(second)) continue;
                result.TryAdd((first, second), new(link.Handle, forward, asset));
                result.TryAdd((second, first), new(link.Handle, !forward, asset));
            }

            bool MatchesSourceStyle(int vertex)
            {
                string style = styles[runAt[vertex]].Kuid;
                return style == link.Kuid || style == sourceStyle;
            }
""")

edit("SplineBuilder.cs", """        int[] drawRun = ClassDrawRuns(assets, styles, clazz, runAt, stats);
""", """        var importedDirections = fix24 ? ImportedSplineDirections98(assets, clazz, spline, styles, runAt) : null;
        var localRuns = importedDirections?.Keys.Select(pair => runAt[pair.Item1]).ToHashSet();
        int[] drawRun = ClassDrawRuns(assets, styles, clazz, runAt, stats, localRuns);
""")

edit("SplineBuilder.cs", """        var importedDirections = fix24 ? ImportedSplineDirections98(assets, clazz) : null;
""", "")

edit("SplineBuilder.cs", """                if (!assets.SplineAssets.TryGetValue(run.Kuid, out SplineAssetInfo? asset))
""", """                ImportedSplineDirection98 directed = default;
                bool authored = importedDirections?.TryGetValue((chain[k], chain[k + 1]), out directed) == true;
                SplineAssetInfo? asset = directed.Asset;
                if (!authored && !assets.SplineAssets.TryGetValue(run.Kuid, out asset))
""")

edit("SplineBuilder.cs", """                if (importedDirections is not null && UsesClassicImportedRoles98(asset) &&
""", """                if (importedDirections is not null && asset is not null && UsesClassicImportedRoles98(asset) &&
""")

edit("SplineBuilder.cs", """                    bool authored = importedDirections.TryGetValue((chain[k], chain[k + 1]), out var directed);
""", "")

edit("SplineBuilder.cs", """                    bool conform = fix23 && clazz == "road" && RunClassEquals(assets, styles, runAt[chain[k]], clazz);
""", """                    bool conform = fix23 && clazz == "road" && (authored || RunClassEquals(assets, styles, runAt[chain[k]], clazz));
""")

edit("SplineBuilder.cs", """        string clazz, int[] runAt, SplineBuildStats stats)
    {
        var draw = new int[runAt.Length];
""", """        string clazz, int[] runAt, SplineBuildStats stats, IReadOnlySet<int>? localRuns = null)
    {
        var draw = new int[runAt.Length];
""")

edit("SplineBuilder.cs", """            if (RunClassEquals(assets, styles, runAt[v], clazz))
""", """            if (localRuns?.Contains(runAt[v]) == true || RunClassEquals(assets, styles, runAt[v], clazz))
""")
