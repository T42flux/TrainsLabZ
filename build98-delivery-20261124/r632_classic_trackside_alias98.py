"""Allow unambiguous authored coordinates to bind existing Classic registry IDs."""

edit("TracksideObjectSource.cs", '''                if(!names!.TryActor("route:"+id,out var original)||!originals!.TryGetValue(original.Identity,out coordinate))
                    throw new InvalidDataException("Trackside has no exact original serialized coordinate: "+id);''', '''                bool joined=names!.TryActor("route:"+id,out var original);
                if(!joined && names.SourceHashes.ContainsKey("external-map-names.json") &&
                    row.TryGetProperty("asset",out var legacyAsset) && legacyAsset.ValueKind==JsonValueKind.Object &&
                    !row.TryGetProperty("native_source_id",out _))
                {
                    // Original stock registries derive this alias from the exact asset, saved rail handle
                    // and binary32 distance. The external catalogue removes ambiguous coordinates.
                    joined=names.TryTrack(Str(legacyAsset,"kuid"),handle,distance,out original) &&
                        original.Family==NativeMapNameFamily.Trackside;
                }
                if(!joined||!originals!.TryGetValue(original.Identity,out coordinate))
                    throw new InvalidDataException("Trackside has no exact original serialized coordinate: "+id);''')
