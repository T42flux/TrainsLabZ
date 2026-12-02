"""Supplier edits added with wq.py."""

edit('ClassicSourcePassiveVehicles98.cs', r'''            "mass", "instance-type", "product-category", "mesh-table", "icon-texture", "allows-mixing", "product-texture",''',
    r'''            "mass", "instance-type", "product-category", "mesh-table", "icon-texture", "allows-mixing", "product-texture",
            "asset-filename",''')

edit('ClassicSourcePassiveVehicles98.cs', r'''            // Legacy stock Product categories carry this name in config without supplying a file member.
            if (kind == "product-category" && config.TryGetValue("asset-filename", out var filename) &&
                (filename is not string text || string.IsNullOrWhiteSpace(text) || text.Any(char.IsControl)))
                throw new InvalidDataException($"Raw Classic product-category {key} has invalid asset-filename text.");''',
    r'''            // The legacy asset name is metadata here. Product artwork has separate authored file references.
            if (config.TryGetValue("asset-filename", out var filename) &&
                (filename is not string text || string.IsNullOrWhiteSpace(text) || text.Any(char.IsControl)))
                throw new InvalidDataException($"Raw Classic {kind} {key} has invalid asset-filename text.");''')
