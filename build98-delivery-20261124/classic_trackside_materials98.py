"""Reuse the rigid scenery renderer's authored MATL lighting for Track Objects."""

edit("ClassicStaticScenery98.cs",
     '''                        : materials.AddTrackside(geometry.Material.Span, member, owner.SourceKind == SceneryKind);''',
     '''                        : materials.AddTrackside(geometry.Material.Span, member);''')
edit("ClassicSourceSceneryMaterials98.cs",
     '''    internal (int MaterialIndex, string Name) AddTrackside(ReadOnlySpan<byte> material, string meshRelativePath, bool allowLighting) =>
        AddMaterial(material, meshRelativePath, allowLighting, allowFinishes: false, plainTrackside: true);''',
     '''    internal (int MaterialIndex, string Name) AddTrackside(ReadOnlySpan<byte> material, string meshRelativePath) =>
        AddMaterial(material, meshRelativePath, allowLighting: true, allowFinishes: false, plainTrackside: true);''')
edit("ClassicSourceSceneryMaterials98.cs",
     '''            throw input.Invalid(plainTrackside ? "independent MATL lighting requires its own signal or speedboard renderer contract" :
                "independent MATL lighting requires its own spline renderer contract");''',
     '''            throw input.Invalid("independent MATL lighting requires its own spline renderer contract");''')
edit("ClassicSceneryLighting98.cs",
     '''            if (kind != "scenery" || !IsRigidDiffuseName(material.Name) || material.UnlitAlphaSurface98 ||''',
     '''            if (kind is not ("scenery" or "trackside") || !IsRigidDiffuseName(material.Name) || material.UnlitAlphaSurface98 ||''')
edit("ClassicSceneryLighting98.cs",
     '''                throw new InvalidDataException("Classic lighting requires an ordinary rigid scenery material: " + material.Name);''',
     '''                throw new InvalidDataException("Classic lighting requires a rigid scenery or Track Object material: " + material.Name);''')
