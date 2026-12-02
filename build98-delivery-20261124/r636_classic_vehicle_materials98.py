"""Bind original reflection and bump maps on any prepared vehicle package."""

add("PreparedVehicleMaterials98.cs")
edit("PreparedLocalVehicles98.cs", '''        var bodyFrames = electric || garratt ? PreparedLocalVehicleStore98.ReadAttachmentFrames(directory, sourceBody, bodySha) : couplers;
        if (garratt)
            spec.PreparedBodyAttachments98 = bodyFrames.ToDictionary(frame => frame.Name,
                frame => NativeVehicleRenderPlacement.ToRender(frame.Position), StringComparer.Ordinal);''', '''        var bodyFrames = PreparedLocalVehicleStore98.ReadAttachmentFrames(directory, sourceBody, bodySha);
        spec.PreparedBodyAttachments98 = bodyFrames.ToDictionary(frame => frame.Name,
            frame => NativeVehicleRenderPlacement.ToRender(frame.Position), StringComparer.Ordinal);''')
edit("PreparedLocalVehicles98.cs", '''                var textureOwners = garratt ? localMaterials.Concat(PreparedGarrattVehicle98.ReflectionMaps(row)).ToList() : localMaterials;''', '''                var textureOwners = localMaterials.Concat(PreparedGarrattVehicle98.ReflectionMaps(row))
                    .Concat(PreparedVehicleMaterials98.NormalMaps(materialRows)).ToList();''')
edit("PreparedLocalVehicles98.cs", '''                var finishes = garratt ? materialRows.EnumerateArray().Select(material =>
                    PreparedGarrattVehicle98.Finish(material, textures, localImages)).ToArray() : null;''', '''                var finishes = materialRows.EnumerateArray().Select(material =>
                    PreparedGarrattVehicle98.Finish(material, textures, localImages)).ToArray();
                var bump = PreparedVehicleMaterials98.BumpParts(directory, row, localMeshes, meshes.Count, textures, localImages);
                if (bump.Length != 0) vehicle = vehicle with { BumpParts98 = bump };''')
