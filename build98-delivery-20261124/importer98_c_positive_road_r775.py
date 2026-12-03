"""Draft ordinary-road rate admission using the shared source and startup readers."""

edit("ClassicSourceSplines98.cs", '''"width", "bendy", "repeats", "carrate", "casts_shadows", "shadows", "endlength",''',
    '''"width", "bendy", "repeats", "carrate", "traffic-speed", "casts_shadows", "shadows", "endlength",''')

edit("ClassicSourceSplines98.cs", '''            bool FitLegacyBentRoadBody = false);''',
    '''            bool FitLegacyBentRoadBody = false)
        {
            internal ClassicRoadTrafficDefinition98? Traffic { get; init; }
        }''')

edit("ClassicSourceSplines98.cs", '''                fitLegacyBentRoadBody);
''', '''                fitLegacyBentRoadBody)
            {
                Traffic = ReadRoadTraffic98(config, bytes, splineClass == "road"),
            };
''')

edit("ClassicSourceSplines98.cs", '''            if (owner.Invisible)
                spline.Add("invisibleInDriver", true);
''', '''            if (owner.Traffic is { } traffic)
                spline.Add("roadTraffic", traffic.PackageRow());
            if (owner.Invisible)
                spline.Add("invisibleInDriver", true);
''')

edit("ClassicSourceSplines98.cs", '''new[] { "carrate", "casts_shadows", "shadows",''',
    '''new[] { "casts_shadows", "shadows",''')

edit("ClassicRoadTrafficSource98.cs", '''        if (!hasPackaged && !road) return null;
''', '''        if (!hasPackaged) return null;
''')

edit("ClassicRoadTrafficSource98.cs", '''        if (source is null && !hasPackaged) return null;
        if (source is null || !hasPackaged || row.GetProperty("sourceSha256").GetString() != source.SourceSha256 ||
''', '''        if (source is null || row.GetProperty("sourceSha256").GetString() != source.SourceSha256 ||
''')

edit("SceneData.cs", '''    internal bool? VisibleOnMinimap98 { get; init; }
''', '''    internal bool? VisibleOnMinimap98 { get; init; }
    internal ClassicRoadTrafficDefinition98? RoadTraffic98 { get; set; }
''')

edit("LocalKuidAddons98.cs", '''                var info = ReadLocalSpline98(spline, wire, name, meshes.Count, localMeshes.Count, bridge, chunky);
''', '''                var info = ReadLocalSpline98(spline, wire, name, meshes.Count, localMeshes.Count, bridge, chunky);
                info.RoadTraffic98 = ReadLocalRoadTraffic98(spline, root, key, bridge);
''')
