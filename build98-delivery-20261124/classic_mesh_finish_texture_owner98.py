"""Keep the prepared material owner on each environment texture admission."""

edit("LocalKuidAddons98.cs",
    '''        missing.AddRange(authoredFinishes.Values.Where(finish => !textures.ContainsKey(finish.Map))
            .Select(finish => new MaterialData { Name = "Classic environment texture", Texture = finish.Map }));''',
    '''        missing.AddRange(authoredFinishes.Where(finish => !textures.ContainsKey(finish.Value.Map))
            .Select(finish => new MaterialData
            {
                Id = finish.Key, Name = localMaterials[finish.Key].Name, Texture = finish.Value.Map
            }));''')
