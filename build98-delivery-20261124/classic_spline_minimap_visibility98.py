"""Carry explicit authored spline minimap visibility into both route map displays."""

raw = "ClassicSourceSplines98.cs"
edit(raw, '''            "invisible", "hidden", "secret", "isfreeway", "numlanes", "uncached_alphas",
''', '''            "invisible", "hidden", "secret", "isfreeway", "numlanes", "uncached_alphas", "visible-on-minimap",
''')
edit(raw, '''            ChunkySource98? Chunky);
''', '''            ChunkySource98? Chunky, bool? VisibleOnMinimap);
''')
edit(raw, '''            ValidateLegacyOptions(config);
            var chunky = ReadChunkySource98(config, configName, bytes, splineClass, modern);
''', '''            ValidateLegacyOptions(config);
            bool? visibleOnMinimap = null;
            if (config.ContainsKey("visible-on-minimap"))
            {
                int visibility = Integer(config, "visible-on-minimap");
                if (visibility is not (0 or 1))
                    throw new InvalidDataException("Classic spline visible-on-minimap must be 0 or 1.");
                if (visibility == 1 && splineClass != "rail")
                    throw new InvalidDataException("Visible nonrail splines require their own minimap renderer.");
                visibleOnMinimap = visibility == 1;
            }
            var chunky = ReadChunkySource98(config, configName, bytes, splineClass, modern);
''')
edit(raw, '''                body, initiator, divider, terminator, dsid, chunky);
''', '''                body, initiator, divider, terminator, dsid, chunky, visibleOnMinimap);
''')
edit(raw, '''                ["roles"] = geometry.Roles,
            };
            if (owner.Chunky is { } chunky)
''', '''                ["roles"] = geometry.Roles,
            };
            if (owner.VisibleOnMinimap is bool visibleOnMinimap)
                spline.Add("visibleOnMinimap", visibleOnMinimap);
            if (owner.Chunky is { } chunky)
''')

edit("SceneData.cs", '''    internal bool UsesImportedSplineRoles98 { get; init; }
''', '''    internal bool UsesImportedSplineRoles98 { get; init; }
    internal bool? VisibleOnMinimap98 { get; init; }
''')
edit("LocalKuidAddons98.cs", '''        if (clazz == "road") grounded ??= 0f;
        return new()
        {
            UsesImportedSplineRoles98 = bridge is null,
''', '''        if (clazz == "road") grounded ??= 0f;
        bool? visibleOnMinimap = null;
        if (row.TryGetProperty("visibleOnMinimap", out var visibility))
        {
            if (visibility.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                throw new InvalidDataException("Invalid prepared spline minimap visibility.");
            visibleOnMinimap = visibility.GetBoolean();
            if (visibleOnMinimap == true && clazz != "rail")
                throw new InvalidDataException("Visible nonrail splines require their own minimap renderer.");
        }
        return new()
        {
            UsesImportedSplineRoles98 = bridge is null,
            VisibleOnMinimap98 = visibleOnMinimap,
''')
edit("TrainzLabWindow.SurveyorMiniMapOptions98.cs", '''                if (link.IsDetached98 || !assets.SplineAssets.TryGetValue(link.Kuid, out var asset) ||
                    NativeTopologyGraph93.SourceClass93(assets, link, asset) != "rail" ||
''', '''                if (link.IsDetached98 || !assets.SplineAssets.TryGetValue(link.Kuid, out var asset) ||
                    asset.VisibleOnMinimap98 == false || NativeTopologyGraph93.SourceClass93(assets, link, asset) != "rail" ||
''')
add("TrackNetwork.ClassicMinimap98.cs")
edit("TrackNetwork.NativeCompletion93.cs", '''        network.AuthoredRoute=assets.AuthoredRoute;network.AuthoredTerrain=assets.AuthoredTerrain;network.ApplySmoothPath(assets);NativeSourceSplineGeometry.BindNetwork(assets,network);return network;
''', '''        network.BindDriverMapVisibility98(assets);
        network.AuthoredRoute=assets.AuthoredRoute;network.AuthoredTerrain=assets.AuthoredTerrain;network.ApplySmoothPath(assets);NativeSourceSplineGeometry.BindNetwork(assets,network);return network;
''')
edit("TrackNetwork.cs", '''        network.AuthoredTerrain=assets.AuthoredTerrain;
        NativeSourceSplineGeometry.BindNetwork(assets, network);
''', '''        network.AuthoredTerrain=assets.AuthoredTerrain;
        network.BindDriverMapVisibility98(assets);
        NativeSourceSplineGeometry.BindNetwork(assets, network);
''')
edit("TrainzLabWindow.MapUi.cs", '''            {var info=_network.Edge(e);if(info.Class!=0)continue;var a=_network.Vertex(info.A);var b=_network.Vertex(info.B);
''', '''            {if(!_network.MapShowsRail98(e))continue;var info=_network.Edge(e);var a=_network.Vertex(info.A);var b=_network.Vertex(info.B);
''')
