"""Transport pinned Classic vehicle tangents through the ordinary portable importer."""

edit("PortablePreparedTraincar98.cs", '''        return member is "vehicle.json" or "meshes.bin" or "donor.trc" or "cab-sidecar/cab.json" or "cab-sidecar/meshes.bin" ||''',
    '''        return member is "vehicle.json" or "meshes.bin" or "bump_tangents.bin" or "donor.trc" or
            "cab-sidecar/cab.json" or "cab-sidecar/meshes.bin" ||''')

edit("PreparedVehicleMaterials98.cs", '''        if (!row.TryGetProperty("bumpTangentsSha256", out var fingerprint))
        {
            if (expected || parts.Any(part => part.TryGetProperty("bumpTangents", out _)))
                throw new InvalidDataException("A prepared bump-mapped vehicle has no pinned tangents.");
            return [];
        }
        byte[] tangents = PreparedLocalVehicleStore98.Read(Path.Combine(directory, "bump_tangents.bin"),''',
    '''        string bank = Path.Combine(directory, "bump_tangents.bin");
        if (!row.TryGetProperty("bumpTangentsSha256", out var fingerprint))
        {
            if (expected || parts.Any(part => part.TryGetProperty("bumpTangents", out _)) || File.Exists(bank))
                throw new InvalidDataException("A prepared vehicle has unpinned bump tangents or normal maps.");
            return [];
        }
        byte[] tangents = PreparedLocalVehicleStore98.Read(bank,''')

edit("StockBumpMaterials98.cs", '''            if (!result._meshes.TryAdd(source.MeshId, part) || !result._materials.TryAdd(mesh.MaterialId, part))
                throw new InvalidDataException("Duplicate prepared bump mesh or scoped material.");''',
    '''            if (!result._meshes.TryAdd(source.MeshId, part))
                throw new InvalidDataException("Duplicate prepared bump mesh.");
            if (!result._materials.TryAdd(mesh.MaterialId, part))
            {
                var shared = result._materials[mesh.MaterialId] with { PreparedTangents = source.Tangents };
                if (shared != part)
                    throw new InvalidDataException("Conflicting parameters for a shared prepared bump material.");
            }''')
