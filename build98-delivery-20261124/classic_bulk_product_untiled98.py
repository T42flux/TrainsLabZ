"""Supplier edits added with wq.py."""

edit('ClassicSourceGroundTextures98.cs', r'''        bool reportMissingImages = false)''',
    r'''        bool reportMissingImages = false, bool allowNoTiling = false)''')

edit('ClassicSourceGroundTextures98.cs', r'''        if (tile is not null && !tile.Equals("st", StringComparison.OrdinalIgnoreCase) ||
            !settings.Remove("Primary", out string? color))''',
    r'''        if (tile is not null && !tile.Equals("st", StringComparison.OrdinalIgnoreCase) &&
            !(allowNoTiling && tile.Equals("none", StringComparison.OrdinalIgnoreCase)) ||
            !settings.Remove("Primary", out string? color))''')

edit('ClassicSourcePassiveVehicles98.cs', r'''                _ = ReadTexture(source.Members, path, cancellation);''',
    r'''                _ = ReadTexture(source.Members, path, cancellation, allowNoTiling: true);''')
