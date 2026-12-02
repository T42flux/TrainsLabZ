"""Bind the compiled profile's data file to the published route root."""

edit("GslHost.CompiledSessionProfiles83.cs", '''        string localRoot = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(catalogPath)!, "..", ".."));
        if(userSessionLaunch93 is{}userData)''', '''        string localRoot = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(catalogPath)!, "..", ".."));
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
        if(userSessionLaunch93 is{}userData)''')
