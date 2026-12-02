"""Read Classic spline folder icons and the original zero/one repeat default."""

edit('ClassicSourceSplines98.cs',
    r'''            "category-keyword", "thumbnails", "thumbnail", "region", "name", "dsid", "mini", "rgb",''',
    r'''            "category-keyword", "thumbnails", "thumbnail", "region", "name", "dsid", "folder-icon", "mini", "rgb",''')

edit('ClassicSourceSplines98.cs',
    r'''            ValidateLegacyOptions(config, invisible);''',
    r'''            // The legacy content folder icon is asset metadata, independent of placement and drawing.
            if (Integer(config, "folder-icon") < 0)
                throw new InvalidDataException("Classic spline folder-icon must be a nonnegative integer.");
            ValidateLegacyOptions(config);''')

edit('ClassicSourceSplines98.cs',
    r'''        private static void ValidateLegacyOptions(Dictionary<string, object> config, bool invisible)''',
    r'''        private static void ValidateLegacyOptions(Dictionary<string, object> config)''')

edit('ClassicSourceSplines98.cs',
    r'''            if (!invisible || Integer(config, "repeats", 1) != 0)
                Default("repeats", 1);''',
    r'''            // The original TrackSpec reader (ANG1 native 0x5bb2f0) maps zero to one.
            if (config.TryGetValue("repeats", out var repeats) && Number(repeats, "repeats") is not (0f or 1f))
                throw new InvalidDataException("Classic spline field requires its own runtime support: repeats");''')
