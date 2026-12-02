"""Supplier edits added with wq.py."""

edit('ClassicSourceGroundTextures98.cs', r'''        settings.Remove("Alpha", out var alpha);
        if (settings.Count != 0)''',
    r'''        settings.Remove("Alpha", out var alpha);
        if (settings.Remove("AlphaHint", out string? alphaHint) &&
            !string.Equals(alphaHint, alpha is null ? "opaque" : "semitransparent", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Unsupported Classic texture AlphaHint: " + alphaHint);
        if (settings.Count != 0)''')
