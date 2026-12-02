"""Convert saved Classic script coordinates through native track traversal and its exact fitted rail path."""

add("ClassicScriptRegistration98.cs")

edit("NativeTrackTraversal.cs", '''public static class NativeTrackTraversal
{''', '''public static class NativeTrackTraversal
{
    internal static NativeTrackCoordinate ClampAttachmentSectionEnd98(INativeTrackRoute route, NativeTrackCoordinate coordinate)
    {
        if (!route.TryLength(coordinate.Edge, out float length)) return coordinate;
        if (coordinate.Distance > length && coordinate.Distance - length < .05f)
            return coordinate with { Distance = length };
        if (coordinate.Distance < 0 && coordinate.Distance > -.05f)
            return coordinate with { Distance = 0 };
        return coordinate;
    }
''')
edit("NativeObsSceneProjection93.cs", '''                if(route.TryLength(coordinate.Edge,out float clamp97)){if(coordinate.Distance>clamp97&&coordinate.Distance-clamp97<0.05f)coordinate=coordinate with{Distance=clamp97};else if(coordinate.Distance<0&&coordinate.Distance>-0.05f)coordinate=coordinate with{Distance=0};} // build97''', '''                coordinate = NativeTrackTraversal.ClampAttachmentSectionEnd98(route, coordinate);''')

edit("PreparedGeometry97f11.cs", '''        if (!IsImmutableDriver(assets)) return null;
        var previous = MapNameScope.Value;''', '''        if (!IsImmutableDriver(assets) && assets.ClassicFreeDrive98 is null) return null;
        var previous = MapNameScope.Value;''')
edit("PreparedGeometry97f11.cs", '''    internal static InProcessRouteRegistry83 ReadRegistration(string directory, Func<string, InProcessRouteRegistry83> read)
''', '''    internal static SceneAssets? RegistrationAssets98(string directory)
    {
        if (MapNameScope.Value is not { UserTrackInput93: null, NativeRemainingPlan93: null } assets) return null;
        string expected = Path.GetFullPath(Path.Combine(assets.AssetsDir, "maps", assets.MapId));
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory)).Equals(expected, comparison) ? assets : null;
    }

    internal static InProcessRouteRegistry83 ReadRegistration(string directory, Func<string, InProcessRouteRegistry83> read)
''')

edit("InProcessRouteRegistry83.cs", '''        var signals = new List<Signal>();
        foreach (var group in groups)
''', '''        ClassicScriptRegistration98? classicRegistration = null;
        (int Edge, double T, int Facing)? ClassicPose(JsonElement row, JsonElement host)
        {
            if (current53 is not null || RouteCatalogues98.DeclaredFormat(mapId, "trackDirection") != RouteCatalogues98.ClassicTrackside ||
                host.ValueKind != JsonValueKind.Object || Integer(host, "edge") is not null || !host.TryGetProperty("source_handle", out _)) return null;
            classicRegistration ??= new(mapDirectory, assetRoot, mapId);
            return classicRegistration.Resolve(host, Text(row, "id"));
        }

        var signals = new List<Signal>();
        foreach (var group in groups)
''')
edit("InProcessRouteRegistry83.cs", '''            int edge = currentCoordinate93?.Edge ?? highlandCoordinate?.Edge ?? Integer(host, "edge") ??
                throw new InvalidDataException("Signal lacks a source edge.");
            double t = currentCoordinate93?.T ?? highlandCoordinate?.T ?? Number(host, "t", .5);
            graph.ValidateCoordinate(edge, t);
            int facing = currentCoordinate93?.Facing??Integer(host, "facing") ?? graph.Facing(edge, t, Child(host, "junction_ahead"));
''', '''            var classicCoordinate = ClassicPose(row, host);
            int edge = currentCoordinate93?.Edge ?? highlandCoordinate?.Edge ?? classicCoordinate?.Edge ?? Integer(host, "edge") ??
                throw new InvalidDataException("Signal lacks a source edge: " + Text(row, "id"));
            double t = currentCoordinate93?.T ?? highlandCoordinate?.T ?? classicCoordinate?.T ?? Number(host, "t", .5);
            graph.ValidateCoordinate(edge, t);
            int facing = currentCoordinate93?.Facing ?? classicCoordinate?.Facing ?? Integer(host, "facing") ?? graph.Facing(edge, t, Child(host, "junction_ahead"));
''')
edit("InProcessRouteRegistry83.cs", '''            int edge = currentCoordinate93?.Edge??Integer(host, "edge") ?? throw new InvalidDataException("Route object lacks a source edge: " + Text(row, "id"));
            double t = currentCoordinate93?.T??Number(host, "t", .5); graph.ValidateCoordinate(edge, t);
''', '''            var classicCoordinate = ClassicPose(row, host);
            int edge = currentCoordinate93?.Edge ?? classicCoordinate?.Edge ?? Integer(host, "edge") ?? throw new InvalidDataException("Route object lacks a source edge: " + Text(row, "id"));
            double t = currentCoordinate93?.T ?? classicCoordinate?.T ?? Number(host, "t", .5); graph.ValidateCoordinate(edge, t);
''')
