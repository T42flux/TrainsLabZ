"""Resolve route-owned compiled profile data and shared rule resources from the same asset root."""

edit("GslHost.CompiledSessions83.cs", '''    private string? BoundCompiledSessionsCatalogue83(string? profile = null)
''', '''    private string CompiledSessionAssetRoot98(string cataloguePath, string? dataPath = null)
    {
        if (!string.IsNullOrWhiteSpace(compiledSignalMapDir83))
        {
            string map = Path.GetFileName(Path.TrimEndingDirectorySeparator(compiledSignalMapDir83));
            string actualRoot = Path.GetFullPath(Path.Combine(compiledSignalMapDir83, "..", ".."));
            if (RouteCatalogues98.AuthoredProfiles98(actualRoot, map) is { } files &&
                string.Equals(cataloguePath, files.Programs, OperatingSystem.IsWindows()
                    ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
            {
                if (dataPath is not null) RouteCatalogues98.RequireAuthoredProfileMember98(map, dataPath);
                return actualRoot;
            }
        }
        return Path.GetFullPath(Path.Combine(Path.GetDirectoryName(cataloguePath)!, "..", ".."));
    }

    private string? BoundCompiledSessionsCatalogue83(string? profile = null)
''')

edit("GslHost.CompiledSessionProfiles83.cs", '''        string localRoot = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(catalogPath)!, "..", ".."));
        if (!string.IsNullOrWhiteSpace(compiledSignalMapDir83))
        {
            string map = Path.GetFileName(Path.TrimEndingDirectorySeparator(compiledSignalMapDir83));
            string actualRoot = Path.GetFullPath(Path.Combine(compiledSignalMapDir83, "..", ".."));
            if (RouteCatalogues98.AuthoredProfiles98(actualRoot, map) is { } files &&
                string.Equals(catalogPath, files.Programs, OperatingSystem.IsWindows()
                    ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
            {
                RouteCatalogues98.RequireAuthoredProfileMember98(map, entry.DataPath);
                localRoot = actualRoot;
            }
        }
        if(userSessionLaunch93 is{}userData)''', '''        string localRoot = CompiledSessionAssetRoot98(catalogPath, entry.DataPath);
        if(userSessionLaunch93 is{}userData)''')

edit("GslHost.CompiledSessionDomain83.cs",
     '            string root=Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!,"..",".."));',
     '            string root=userSessionLaunch93?.OriginalRoot ?? CompiledSessionAssetRoot98(path);')
