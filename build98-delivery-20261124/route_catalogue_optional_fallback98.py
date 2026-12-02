"""Check declaration-only optional route catalogues without a legacy filename."""

edit("RouteCatalogues98.cs",
    """            (string file, string? sha) = Effective(kind.Name, map, mapDirectory);
            string path""",
    """            (string file, string? sha) = Effective(kind.Name, map, mapDirectory, kind.Optional);
            if (kind.Optional && file.Length == 0 && sha is null) continue;
            string path""")

edit("RouteCatalogues98.cs",
    '                if (!kind.Optional) gaps.Add(new(kind.Name, shown, "file is missing"));',
    '                if (!kind.Optional || sha is not null) gaps.Add(new(kind.Name, shown, "file is missing"));')

edit("RouteCatalogues98.cs",
    '    private static (string File, string? Sha) Effective(string kind, string map, string mapDirectory) => kind switch',
    '    private static (string File, string? Sha) Effective(string kind, string map, string mapDirectory, bool optional) => kind switch')

edit("RouteCatalogues98.cs",
    '        "bufferSpeeds" or "installedTracksidePlacements" => (DeclaredFile(map, kind) ?? "", DeclaredSha(map, kind)),',
    '        _ when optional => (DeclaredFile(map, kind) ?? "", DeclaredSha(map, kind)),')
