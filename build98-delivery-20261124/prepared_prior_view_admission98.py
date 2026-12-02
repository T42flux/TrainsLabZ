"""Recover existing routes from published views on the first capacity-limited upgrade."""

edit("PreparedRuntimeScenes98.cs",
     "PrioritizeInputs98(SelectedFolders(inbox), folders, previous)",
     "PrioritizeInputs98(SelectedFolders(inbox), folders, previous, store)")
edit("PreparedRouteAdmissionOrder98.cs",
     "        Dictionary<string, string> previous)\n",
     "        Dictionary<string, string> previous, string store)\n")
edit("PreparedRouteAdmissionOrder98.cs", '''        if (inputs.Length <= RouteLimit98 || previous.Count == 0)
            return inputs.Select(input => input.Path).ToArray();''', '''        if (inputs.Length <= RouteLimit98)
            return inputs.Select(input => input.Path).ToArray();

        var published = previous.Count == 0 && !File.Exists(Path.Combine(store, LastAdmissionsFile98))
            ? LegacyPublishedAdmissions98(store) : [];
        if (previous.Count == 0 && published.Count == 0)
            return inputs.Select(input => input.Path).ToArray();''')
edit("PreparedRouteAdmissionOrder98.cs", '''            if (map is null || !previous.TryGetValue(map, out var old))
                return input.Selected ? 3 : 4;
            if (input.Selected) return 0;
            return digest == old ? 1 : 2;''', '''            if (map is not null && previous.TryGetValue(map, out var old))
                return input.Selected ? 0 : digest == old ? 1 : 2;
            if (map is not null && published.TryGetValue(map, out var versions))
                return input.Selected ? 0 : digest is not null && versions.Contains(digest) ? 1 : 2;
            return input.Selected ? 3 : 4;''')
edit("PreparedRouteAdmissionOrder98.cs", "    private static void RememberAdmissions98", '''    // Older releases kept completed views but no admission-order journal. Only use the
    // original view markers to rank packages that are still present in today's inbox.
    private static Dictionary<string, HashSet<string>> LegacyPublishedAdmissions98(string store)
    {
        var published = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        string views = Path.Combine(store, "views");
        try
        {
            if (!Directory.Exists(views)) return published;
            UserSessionRegistry93.NoLinks(views);
            foreach (string view in Directory.EnumerateDirectories(views))
            {
                if (!IsInstalledView98(view, store)) continue;
                try
                {
                    UserSessionRegistry93.NoLinks(view);
                    using var manifest = JsonDocument.Parse(ReadReceipt(Member(view, Registry)));
                    foreach (var route in manifest.RootElement.GetProperty("maps").EnumerateArray())
                    {
                        if (route.GetProperty("id").GetString() is not { } map || !IsMapId(map)) continue;
                        if (SceneDigest(view, map) is not { } digest) continue;
                        if (!published.TryGetValue(map, out var versions))
                            published.Add(map, versions = new(StringComparer.Ordinal));
                        versions.Add(digest);
                    }
                }
                catch (Exception error) when (IsDataError(error))
                {
                    DebugLog.Add(DebugSeverity.Warning, "prepared-runtime-scene", error.Message);
                }
            }
        }
        catch (Exception error) when (IsDataError(error))
        {
            DebugLog.Add(DebugSeverity.Warning, "prepared-runtime-scene", error.Message);
        }
        return published;
    }

    private static void RememberAdmissions98''')
