"""Recognize exact wagon-config dependencies in the CDP envelope before reporting absent providers."""

edit("ClassicSourceImports98.cs", """            available.UnionWith(rows.SelectMany(row => row.Dependencies).Select(AssetLoader.ImportedContentKey98));
            if (!references.IsSubsetOf(available))""", """            available.UnionWith(rows.SelectMany(row => row.Dependencies).Select(AssetLoader.ImportedContentKey98));
            foreach (var source in vehicleSources.Values)
            {
                if (source.Owner.Engine is not { } engine) continue;
                available.Add(engine);
                available.UnionWith(source.Owner.Bogeys);
            }
            if (!references.IsSubsetOf(available))""")
