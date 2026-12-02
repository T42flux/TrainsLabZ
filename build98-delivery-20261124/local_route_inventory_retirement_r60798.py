"""List a local route in Imported Content only while its admitted publication is active."""

edit('PlayerDataLayout98.cs', r'''    internal static string UserSessions(string? stateDir) => Tree(Open(stateDir), "local/sessions");''',
    r'''    internal static string UserSessions(string? stateDir) => Tree(Open(stateDir), "local/sessions");

    internal static string ReadOnlyUserSessions98(string? stateDir)
    {
        var context = ResolveContext98(stateDir);
        string current = Path.Combine(context.UserData, "local", "sessions");
        if (context.Legacy is not { } legacy || File.Exists(Receipt(context, "user-content93"))) return current;
        string older = Path.Combine(legacy, "user-content93");
        return Directory.Exists(older) ? older : current;
    }''')

edit('PlayerDataLayout98.cs', r'''    private static Context Open(string? stateDir)
    {
        string root = Path.TrimEndingDirectorySeparator(''',
    r'''    private static Context ResolveContext98(string? stateDir)
    {
        string root = Path.TrimEndingDirectorySeparator(''')

edit('PlayerDataLayout98.cs', r'''        var context = new Context(root, userData, legacy);
        AdoptOlderUserData(context);''',
    r'''        return new Context(root, userData, legacy);
    }

    private static Context Open(string? stateDir)
    {
        var context = ResolveContext98(stateDir);
        var (root, _, legacy) = context;
        AdoptOlderUserData(context);''')

edit('ImportedContentInventory98.cs', r'''        foreach (string directory in Directories(Path.Combine(userData, "editing", "route-inbox")))
            if (File.Exists(Path.Combine(directory, "receipt.json"))) TryRead(() => AddRoute(directory, local, items));''',
    r'''        string registry = PlayerDataLayout98.ReadOnlyUserSessions98(stateDirectory);
        foreach (string directory in Directories(Path.Combine(userData, "editing", "route-inbox")))
            if (File.Exists(Path.Combine(directory, "receipt.json"))) TryRead(() => AddRoute(directory, local, registry, items));''')

edit('ImportedContentInventory98.cs', r'''    private static void AddRoute(string inbox, string local, Dictionary<SurveyorNativeKuid, Item> items)''',
    r'''    private static void AddRoute(string inbox, string local, string registry, Dictionary<SurveyorNativeKuid, Item> items)''')

edit('ImportedContentInventory98.cs', r'''        if (Text(record, "status") != "installed" || Text(record, "digest") != digest) return;
        var route = AssetLoader.ImportedContentKey98(Text(record, "routeKuid"));''',
    r'''        if (Text(record, "status") != "installed" || Text(record, "digest") != digest ||
            !HasActiveRoutePublication98(registry, Text(record, "session"), digest)) return;
        var route = AssetLoader.ImportedContentKey98(Text(record, "routeKuid"));''')

edit('ImportedContentInventory98.cs', r'''    private static string Creator98(SurveyorNativeConfig? config)''',
    r'''    private static bool HasActiveRoutePublication98(string registry, string session, string digest)
    {
        const string prefix = "user-session:";
        if (!session.StartsWith(prefix, StringComparison.Ordinal)) return false;
        string id = session[prefix.Length..];
        if (!Guid.TryParseExact(id, "N", out var parsed) || parsed.ToString("N") != id) return false;
        string active = Path.Combine(registry, "user-sessions", id);
        if (!Directory.Exists(active)) return false;
        using var manifest = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(Path.Combine(active, "manifest.json"), 64 * 1024));
        var publication = manifest.RootElement;
        if (Text(publication, "UserId") != id) return false;
        string locator = Text(publication.GetProperty("Files"), "editor-context.json");
        using var context = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(Path.Combine(active, "editor-context.json"),
            64 * 1024, locator));
        return Text(context.RootElement, "ManifestSha256") == digest;
    }

    private static string Creator98(SurveyorNativeConfig? config)''')
