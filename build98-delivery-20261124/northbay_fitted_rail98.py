"""Use native fitted repeat intervals for the verified Northbay stitched rail."""

add("SplineBuilder.NorthbayFittedRail98.cs")

edit("SplineBuilder.cs", """        var edgeIndex88=new SourceLinkEdgeIndex88(assets);
        foreach(var link in links)""", """        var edgeIndex88=new SourceLinkEdgeIndex88(assets);
        int fittedOwners = 0, fittedEdges = 0;
        foreach(var link in links)""")
edit("SplineBuilder.cs",
    "            assets.SplineAssets.TryGetValue(l.Kuid,out var asset) && asset.ChunkyTrack is not null).ToArray();",
    """            assets.SplineAssets.TryGetValue(l.Kuid,out var asset) &&
            (asset.ChunkyTrack is not null || UsesNorthbayFittedRail98(assets, asset))).ToArray();""")
edit("SplineBuilder.cs",
    """            var state=binding.Catalog.Build(link.Handle);
            var profile=assets.SplineAssets[link.Kuid].ChunkyTrack!;""",
    """            var state=binding.Catalog.Build(link.Handle);
            var asset = assets.SplineAssets[link.Kuid];
            if (UsesNorthbayFittedRail98(assets, asset))
            {
                BuildNorthbayFittedRail98(assets, stats, asset, state, binding.Route, link.Handle);
                foreach (int edge in edges)
                    if (!emitted.Add(edge)) throw new InvalidDataException($"Source stitched rail edge {edge} has multiple owners.");
                fittedOwners++;
                fittedEdges += edges.Length;
                stats.RailCoverageEdges += edges.Length;
                continue;
            }
            var profile=asset.ChunkyTrack!;""")
edit("SplineBuilder.cs",
    '        stats.Notes.Add($"source ChunkyTrack: {stats.NativeChunkyTrackHandles.Count} source owners / {stats.NativeChunkyTrackSections} adaptive sections / {emitted.Count} edges");',
    '''        stats.Notes.Add($"source ChunkyTrack: {stats.NativeChunkyTrackHandles.Count} source owners / {stats.NativeChunkyTrackSections} adaptive sections / {emitted.Count - fittedEdges} edges");
        if (fittedOwners > 0)
            stats.Notes.Add($"Northbay fitted rail: {fittedOwners} source owners / {fittedEdges} edges");''')
