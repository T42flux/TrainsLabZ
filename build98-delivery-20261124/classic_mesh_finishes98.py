"""Read the authored diffuse/environment pair in portable and local asset packages."""

add("AssetLoader.ClassicMeshFinishes98.cs")

edit("InstalledRosworthScenery98.cs",
    '        var local = ParseMaterials(materialTable);',
    '''        var local = ParseMaterials(materialTable);
        var authoredFinishes = ReadClassicMeshFinishes98(materialTable, local);''')

edit("InstalledRosworthScenery98.cs",
    '''                if (!float.IsFinite(terms.X) || !float.IsFinite(terms.Y) || !float.IsFinite(terms.Z) ||
                    !float.IsFinite(terms.W) || !float.IsFinite(amount) || !finishes.TryAdd(id, (map, amount, terms)))''',
    '''                if (!float.IsFinite(terms.X) || !float.IsFinite(terms.Y) || !float.IsFinite(terms.Z) ||
                    !float.IsFinite(terms.W) || !float.IsFinite(amount) || authoredFinishes.ContainsKey(id) ||
                    !finishes.TryAdd(id, (map, amount, terms)))''')

edit("InstalledRosworthScenery98.cs",
    '            .Concat(finishes.Values.Select(finish => finish.Map)).Distinct(StringComparer.Ordinal))',
    '''            .Concat(finishes.Values.Select(finish => finish.Map))
            .Concat(authoredFinishes.Values.Select(finish => finish.Map)).Distinct(StringComparer.Ordinal))''')

edit("InstalledRosworthScenery98.cs",
    '''                InstalledSceneryFinish98 = finishes.TryGetValue(material.Id, out var finish)
                    ? new(WorldFinishMode.Gloss, textures[finish.Map], finish.Amount, finish.Terms) : null''',
    '''                InstalledSceneryFinish98 = authoredFinishes.TryGetValue(material.Id, out var authored)
                    ? authored.Bind(textures[authored.Map])
                    : finishes.TryGetValue(material.Id, out var finish)
                        ? new(WorldFinishMode.Gloss, textures[finish.Map], finish.Amount, finish.Terms) : null''')

edit("LocalKuidAddons98.cs",
    '        var localMaterials = ParseMaterials(row.GetProperty("materials"));',
    '''        var materialRows = row.GetProperty("materials");
        var localMaterials = ParseMaterials(materialRows);
        var authoredFinishes = ReadClassicMeshFinishes98(materialRows, localMaterials);
        if (authoredFinishes.Count != 0 && kind is not ("scenery" or "track"))
            throw new InvalidDataException("Classic mesh finishes require ordinary scenery or spline geometry.");''')

edit("LocalKuidAddons98.cs",
    '        var missing = localMaterials.Where(m => !textures.ContainsKey(m.Texture!)).ToList();',
    '''        var missing = localMaterials.Where(m => !textures.ContainsKey(m.Texture!)).ToList();
        missing.AddRange(authoredFinishes.Values.Where(finish => !textures.ContainsKey(finish.Map))
            .Select(finish => new MaterialData { Name = "Classic environment texture", Texture = finish.Map }));''')

edit("LocalKuidAddons98.cs",
    '                UnlitAlphaSurface98 = material.UnlitAlphaSurface98',
    '''                UnlitAlphaSurface98 = material.UnlitAlphaSurface98,
                InstalledSceneryFinish98 = authoredFinishes.TryGetValue(material.Id, out var finish)
                    ? finish.Bind(localImages.TryGetValue(finish.Map, out var environmentImage) ? environmentImage : textures[finish.Map])
                    : null''')

edit("LocalKuidPackages98.cs",
    '            var textureReferences = previewMaterials.Select(material => material.Texture);',
    '''            var textureReferences = previewMaterials.Select(material => material.Texture)
                .Concat(previewMaterials.Select(material => material.InstalledSceneryFinish98?.Map?.Path));''')
