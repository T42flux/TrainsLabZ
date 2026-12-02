"""Bind the active declaration and its source directory together."""

edit("RouteCatalogues98.cs", '''    private static readonly ConcurrentDictionary<string, Declaration> declared = new(StringComparer.Ordinal);
    private static readonly ConcurrentDictionary<string, byte> seenDirectories = new(StringComparer.OrdinalIgnoreCase);''',
'''    private sealed record Selection(string Directory, Declaration? Declaration);
    private static readonly ConcurrentDictionary<string, Selection> active = new(StringComparer.Ordinal);
    private static readonly StringComparison PathComparison = OperatingSystem.IsWindows()
        ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;''')
edit("RouteCatalogues98.cs", '''declared.TryGetValue(map, out var value) ? value : null;''',
'''active.TryGetValue(map, out var value) ? value.Declaration : null;''')
edit("RouteCatalogues98.cs", '''        seenDirectories[mapDirectory] = 0;
        string path = Path.Combine(mapDirectory, FileName);
        if (!System.IO.File.Exists(path))
        {
            declared.TryRemove(map, out _);
            return null;
        }
        var declaration = Read(assets, map, path);
        declared[map] = declaration;
        return declaration;''', '''        string path = Path.Combine(mapDirectory, FileName);
        active.TryGetValue(map, out var previous);
        try
        {
            var declaration = System.IO.File.Exists(path) ? Read(assets, map, path) : null;
            active[map] = new(mapDirectory, declaration);
            return declaration;
        }
        catch
        {
            if (previous != null && string.Equals(mapDirectory, previous.Directory, PathComparison))
                ((ICollection<KeyValuePair<string, Selection>>)active).Remove(new(map, previous));
            throw;
        }''')
edit("RouteCatalogues98.cs", '''        if (seenDirectories.ContainsKey(full)) return;
        string? parent = Path.GetDirectoryName(full);
        if (parent is null || !string.Equals(Path.GetFileName(parent), "maps", StringComparison.OrdinalIgnoreCase))
        {
            seenDirectories[full] = 0;
            return;
        }
        Register(Path.GetDirectoryName(parent)!, Path.GetFileName(full));''',
'''        string? parent = Path.GetDirectoryName(full);
        if (parent is null || !string.Equals(Path.GetFileName(parent), "maps", PathComparison)) return;
        string map = Path.GetFileName(full);
        if (active.TryGetValue(map, out var previous) && string.Equals(full, previous.Directory, PathComparison))
            return;
        Register(Path.GetDirectoryName(parent)!, map);''')
