"""List stock bridge aliases and bind lit rigid spline MATL through the world material owner."""

edit("ImportedContentInventory98.cs", '''                var materials = row.GetProperty("materials");
                string? model = kind == "groundtexture" ? null : Model(converted, materials.GetArrayLength());''',
     '''                var materials = row.GetProperty("materials");
                bool bridgeAlias = kind == "track" && row.TryGetProperty("spline", out var spline) &&
                    Text(spline, "class") == "bridge" && spline.TryGetProperty("bridge", out var bridge) &&
                    bridge.TryGetProperty("alias", out _);
                if (bridgeAlias && (materials.GetArrayLength() != 0 ||
                    !PreparedLocalVehicleStore98.Read(Path.Combine(converted, "meshes.bin"), 16)
                        .AsSpan().SequenceEqual(AssetLoader.EmptyBridgeAliasMeshBank98)))
                    throw new InvalidDataException("Invalid metadata-only Classic bridge alias preview.");
                string? model = kind == "groundtexture" || bridgeAlias ? null : Model(converted, materials.GetArrayLength());''')

edit("ClassicSourceSceneryMaterials98.cs", '''    internal (int MaterialIndex, string Name) AddSpline(ReadOnlySpan<byte> material, string meshRelativePath, bool allowFinishes) =>
        AddMaterial(material, meshRelativePath, allowLighting: false, allowFinishes: allowFinishes);''',
     '''    internal (int MaterialIndex, string Name) AddSpline(ReadOnlySpan<byte> material, string meshRelativePath,
        bool allowAuthoredWorldTerms) =>
        AddMaterial(material, meshRelativePath, allowLighting: allowAuthoredWorldTerms, allowFinishes: allowAuthoredWorldTerms);''')
edit("ClassicSourceSplineGeometry98.cs", '''        CancellationToken cancellation, bool allowFinishes = true)''',
     '''        CancellationToken cancellation, bool allowAuthoredWorldTerms = true)''')
edit("ClassicSourceSplineGeometry98.cs", '''materials.AddSpline(geometry.Material.Span, member, allowFinishes);''',
     '''materials.AddSpline(geometry.Material.Span, member, allowAuthoredWorldTerms);''')
edit("ClassicSourceSplines98.cs", '''cancellation, allowFinishes: !owner.River);''',
     '''cancellation, allowAuthoredWorldTerms: !owner.River);''')
edit("ClassicSceneryLighting98.cs", '''            if (kind is not ("scenery" or "trackside") || !IsRigidDiffuseName(material.Name) || material.UnlitAlphaSurface98 ||''',
     '''            if (kind is not ("scenery" or "trackside" or "track") ||
                !IsRigidDiffuseName(material.Name) || material.UnlitAlphaSurface98 ||''')
edit("ClassicSceneryLighting98.cs", '''"Classic lighting requires a rigid scenery or Track Object material: "''',
     '''"Classic lighting requires a lit rigid world material: "''')
