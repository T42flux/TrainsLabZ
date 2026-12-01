"""Share the same ground profile for PRR submeshes with an authored name."""

edit("AssetLoader.HighlandFreight98.cs", '''        var truckGround = truckParts.ToDictionary(part => newMeshes[part.id - meshes.Count].Name,
            _ => Array.Empty<Vector3>(), StringComparer.Ordinal);''', '''        var truckGround = truckParts.Select(part => newMeshes[part.id - meshes.Count].Name)
            .Distinct(StringComparer.Ordinal)
            .ToDictionary(name => name, _ => Array.Empty<Vector3>(), StringComparer.Ordinal);''')
