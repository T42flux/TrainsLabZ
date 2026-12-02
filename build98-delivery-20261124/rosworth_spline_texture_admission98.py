"""Complete stock spline texture admission after parallel catalogue decoding."""

edit("AssetLoader.cs",
     '''        using var textureJobs = overlap
            ? new TrainzLab.Engine.RoutePreparation926.Joined<Dictionary<string, TextureImage>>(() => LoadTextures(catalogDir, materials))
            : null;''',
     '''        int manifestMaterialCount = materials.Count;
        var manifestTextureMaterials = overlap ? new List<MaterialData>(materials) : null;
        using var textureJobs = manifestTextureMaterials is null ? null
            : new TrainzLab.Engine.RoutePreparation926.Joined<Dictionary<string, TextureImage>>(
                () => LoadTextures(catalogDir, manifestTextureMaterials));''')

edit("AssetLoader.cs",
     '''        Dictionary<string, TextureImage> textures = textureJobs?.Result ?? LoadTextures(catalogDir,
            externalSplineImages98 is null ? materials : materials.GetRange(0, textureMaterialCount98));
        if (externalSplineImages98 is not null)''',
     '''        Dictionary<string, TextureImage> textures = textureJobs?.Result ?? LoadTextures(catalogDir,
            externalSplineImages98 is null ? materials : materials.GetRange(0, textureMaterialCount98));
        if (textureJobs is not null)
        {
            // Stock spline profiles add materials after the manifest texture worker starts.
            var pending = materials.GetRange(manifestMaterialCount, textureMaterialCount98 - manifestMaterialCount);
            pending.RemoveAll(material => material.Texture is { } path && textures.ContainsKey(path));
            foreach (var (key, image) in LoadTextures(catalogDir, pending)) textures.Add(key, image);
        }
        if (externalSplineImages98 is not null)''')
