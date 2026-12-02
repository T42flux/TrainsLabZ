"""Retain verified Classic Product fields in the existing fixed passive queue."""

edit('ClassicSourcePassiveVehicles98.cs',
    '''            "mass", "instance-type", "product-category", "mesh-table", "icon-texture",''',
    '''            "mass", "instance-type", "product-category", "mesh-table", "icon-texture", "allows-mixing", "product-texture",''')

edit('ClassicSourcePassiveVehicles98.cs', '''        internal static void ValidateProductIcon(Source source, CancellationToken cancellation)
        {
            if (source.Owner.Kind != "product" || !source.Owner.Config.TryGetValue("icon-texture", out var field)) return;
            if (field is not string icon || string.IsNullOrWhiteSpace(icon))
                throw new InvalidDataException("Invalid authored Classic Product icon-texture: " + source.Owner.Key);
            string path = ResolveRelative(icon, "");
            if (!source.Members.ContainsKey(path) && path.EndsWith(".texture", StringComparison.OrdinalIgnoreCase))
                path += ".txt";
            if (!source.Members.ContainsKey(path))
                throw new InvalidDataException("Missing authored Classic Product icon-texture: " + icon);
            _ = ReadTexture(source.Members, path, cancellation);
        }''', '''        internal static void ValidateProductTextures(Source source, CancellationToken cancellation)
        {
            if (source.Owner.Kind != "product") return;
            Validate("icon-texture");
            Validate("product-texture");

            void Validate(string tag)
            {
                if (!source.Owner.Config.TryGetValue(tag, out var field)) return;
                if (field is not string texture || string.IsNullOrWhiteSpace(texture))
                    throw new InvalidDataException($"Invalid authored Classic Product {tag}: {source.Owner.Key}");
                string path = ResolveRelative(texture, "");
                if (!source.Members.ContainsKey(path) && path.EndsWith(".texture", StringComparison.OrdinalIgnoreCase))
                    path += ".txt";
                if (!source.Members.ContainsKey(path))
                    throw new InvalidDataException($"Missing authored Classic Product {tag}: {texture}");
                _ = ReadTexture(source.Members, path, cancellation);
            }
        }''')

edit('ClassicSourcePassiveVehicles98.cs', '''            if (kind == "product")
            {
                if (Text(config, "instance-type")''', '''            if (kind == "product")
            {
                if (config.TryGetValue("allows-mixing", out var mixing) && mixing is not 0)
                    throw new InvalidDataException($"Raw Classic product {key} field requires another receiver: allows-mixing.");
                if (Text(config, "instance-type")''')

edit('ClassicSourceImports98.cs',
    '            RawVehicle.ValidateProductIcon(source, cancellation);',
    '            RawVehicle.ValidateProductTextures(source, cancellation);')
