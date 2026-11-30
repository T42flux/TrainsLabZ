"""Bind the original Garratt tender's legacy rigid INFL ownership."""

add("PreparedGarrattRearInfluences98.cs")

source = "PreparedLocalVehicles98.cs"
edit(source,
    '''            skeletons.Add(modelKey, new(meshName, sha, bones, Array.Empty<VehicleAnimationCatalogue.Attachment>()));''',
    '''            var sourceParts = bogey.GetProperty("parts").EnumerateArray().ToArray();
            PreparedGarrattRearInfluences98? rearInfluences = null;
            if (garratt && i == 1)
            {
                if (bones.Count != 0 || sourceParts.Any(part => part.GetProperty("parent").ValueKind != JsonValueKind.Null))
                    throw new InvalidDataException("The Garratt tender unexpectedly supplies modern rigid bindings.");
                rearInfluences = PreparedGarrattRearInfluences98.Read(directory, sourceDirectory, meshName, sha, modelKey,
                    sourceParts.Select(MeshId).ToArray(), meshes, clip);
                bones.AddRange(rearInfluences.Bones);
            }
            skeletons.Add(modelKey, new(meshName, sha, bones, Array.Empty<VehicleAnimationCatalogue.Attachment>()));''')
edit(source,
    '''            foreach (var part in bogey.GetProperty("parts").EnumerateArray())
            {
                int id = MeshId(part);
                string? parent = part.GetProperty("parent").GetString();
                VehicleBoneBinding? binding = null;''',
    '''            foreach (var part in sourceParts)
            {
                int id = MeshId(part);
                string? parent = part.GetProperty("parent").GetString();
                VehicleBoneBinding? binding = rearInfluences?.Parts[indices.Count];''')
