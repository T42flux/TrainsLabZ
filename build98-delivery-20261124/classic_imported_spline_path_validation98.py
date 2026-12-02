"""Validate imported directional paths before indexing and guard fallback assets."""

edit("SplineBuilder.cs", """                SplineAssetInfo? asset = directed.Asset;
                if (!authored && !assets.SplineAssets.TryGetValue(run.Kuid, out asset))
""", """                SplineAssetInfo? asset = directed.Asset;
                if (asset is null) assets.SplineAssets.TryGetValue(run.Kuid, out asset);
                if (asset is null)
""")

edit("SplineBuilder.cs", """                if (importedDirections is not null && asset is not null && UsesClassicImportedRoles98(asset) &&
""", """                if (importedDirections is not null && UsesClassicImportedRoles98(asset) &&
""")

edit("SplineBuilder.ClassicImportedRoles98.cs",
     """private readonly record struct ImportedSplineDirection98(uint Owner, bool Forward, SplineAssetInfo Asset);""",
     """private readonly record struct ImportedSplineDirection98(uint Owner, bool Forward, SplineAssetInfo? Asset);""")

edit("SplineBuilder.ClassicImportedRoles98.cs", """                path.Length < 2) continue;
            string sourceStyle = TrackNetwork.ImportedSplineBaseStyle98(link.Kuid);
""", """                path.Length < 2) continue;
            if (path.Any(vertex => (uint)vertex >= (uint)source.VertexCount))
                throw new InvalidDataException($"handle {link.Handle}: invalid authored source path");
            string sourceStyle = TrackNetwork.ImportedSplineBaseStyle98(link.Kuid);
""")
