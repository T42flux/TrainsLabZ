"""Publish ordinary portable textures owned by incoming KUIDs."""

edit("LocalKuidPackages98.cs",
     '''            var paths = incoming.SelectMany(row => new[] { row.Original, row.Converted })
                .Concat(members.Keys.Where(name => name.StartsWith("textures/", StringComparison.Ordinal))).ToArray();''',
     '''            var textureMembers = previewMaterials.Select(material => material.Texture)
                .Where(LocalTexturePath98).Select(texture => texture!["addons/".Length..])
                .Where(members.ContainsKey).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal);
            var paths = incoming.SelectMany(row => new[] { row.Original, row.Converted })
                .Concat(textureMembers).ToArray();''')
