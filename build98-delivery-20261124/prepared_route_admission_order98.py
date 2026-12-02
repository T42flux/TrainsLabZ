"""Retain admitted routes at capacity and prefer a document explicitly selected by the player."""

add("PreparedRouteAdmissionOrder98.cs")
edit("PreparedRuntimeScenes98.cs", "if (packages.Count == 64)", "if (packages.Count == RouteLimit98)")
edit("PreparedRuntimeScenes98.cs", '''        var sources = folders.Concat(SelectedFolders(inbox)).Order(StringComparer.Ordinal).ToArray();
        if (sources.Length == 0) return stock;''', '''        var previous = LastAdmissions98(store);
        var sources = PrioritizeInputs98(SelectedFolders(inbox), folders, previous);
        if (sources.Length == 0)
        {
            RememberAdmissions98(store, previous, []);
            return stock;
        }''')
edit("PreparedRuntimeScenes98.cs", '''        if (packages.Count == 0) return stock;''', '''        if (packages.Count == 0)
        {
            RememberAdmissions98(store, previous, packages);
            return stock;
        }''')
edit("PreparedRuntimeScenes98.cs", '''            throw new InvalidDataException("The prepared scene view differs from its release inputs.");
        return target;''', '''            throw new InvalidDataException("The prepared scene view differs from its release inputs.");
        RememberAdmissions98(store, previous, packages);
        return target;''')
