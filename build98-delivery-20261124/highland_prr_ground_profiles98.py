"""Publish the original PRR replacement bogie's known ground attachment set."""

edit("AssetLoader.HighlandFreight98.cs",
    '''        var truckRig = new VehicleAnimationCatalogue.Model(truckName, truckSha, bones, SleeperMounts98(truckLevel.GetProperty("mounts")));''',
    '''        var truckMounts = SleeperMounts98(truckLevel.GetProperty("mounts"));
        if (truckMounts.Any(frame => frame.Name.StartsWith("a.ground", StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("The pinned Highland PRR replacement gained an authored ground attachment.");
        var truckRig = new VehicleAnimationCatalogue.Model(truckName, truckSha, bones, truckMounts);''')
edit("AssetLoader.HighlandFreight98.cs",
    '''        if (bump.Count != 3 || bump.Sum(part => part.Tangents.Length) != tangents.Length)
            throw new InvalidDataException("Incomplete Highland PRR bump bank.");''',
    '''        if (bump.Count != 3 || bump.Sum(part => part.Tangents.Length) != tangents.Length)
            throw new InvalidDataException("Incomplete Highland PRR bump bank.");
        // Register the known empty source profile once for the shared mesh bank.
        var truckGround = truckParts.ToDictionary(part => newMeshes[part.id - meshes.Count].Name,
            _ => Array.Empty<Vector3>(), StringComparer.Ordinal);''')
edit("AssetLoader.HighlandFreight98.cs",
    '''                new Dictionary<string, Vector3[]>(), "", "", "")
                { BumpParts98 = models.Count == 0 ? bump.ToArray() : [] });''',
    '''                models.Count == 0 ? truckGround : new Dictionary<string, Vector3[]>(), "", "", "")
                { BumpParts98 = models.Count == 0 ? bump.ToArray() : [] });''')
