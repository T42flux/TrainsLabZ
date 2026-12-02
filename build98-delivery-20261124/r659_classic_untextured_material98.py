"""Keep authored untextured Classic steam material rows in the prepared model."""

edit("PreparedLocalVehicles98.cs", '''                var textureOwners = localMaterials.Concat(PreparedGarrattVehicle98.ReflectionMaps(row))
                    .Concat(PreparedVehicleMaterials98.NormalMaps(materialRows)).ToList();''', '''                var textureOwners = localMaterials.Where(material => !classicSteamComponent || material.Texture is not null ||
                        !material.Name.EndsWith("m.notex", StringComparison.OrdinalIgnoreCase))
                    .Concat(PreparedGarrattVehicle98.ReflectionMaps(row))
                    .Concat(PreparedVehicleMaterials98.NormalMaps(materialRows)).ToList();''')
