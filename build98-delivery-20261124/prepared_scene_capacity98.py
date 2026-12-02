"""Limit admitted route packages after validation, preserving inbox data for the next startup."""

edit("PreparedRuntimeScenes98.cs", """        string[] sources = folders.Concat(SelectedFolders(inbox)).Order(StringComparer.Ordinal).Take(65).ToArray();
        if (sources.Length == 0) return stock;
        if (sources.Length > 64) throw new InvalidDataException("Too many prepared scenes in the inbox.");""", """        var sources = folders.Concat(SelectedFolders(inbox)).Order(StringComparer.Ordinal).ToArray();
        if (sources.Length == 0) return stock;""")
edit("PreparedRuntimeScenes98.cs", """        foreach (string source in sources)
        {
            try""", """        foreach (string source in sources)
        {
            if (packages.Count == 64)
            {
                DebugLog.Add(DebugSeverity.Warning, "prepared-runtime-scene",
                    "64 prepared routes are active. Further inbox entries are deferred until a slot is available.");
                break;
            }
            try""")
