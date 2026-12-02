"""Admit a sealed scene in the Windows inbox opened by Imported Content."""

edit("PreparedRuntimeScenes98.cs", '''        string inbox = Inbox(state);
        if (!Directory.Exists(inbox)) return stock;
        try
''', '''        string inbox = Inbox(state);
        if (!Directory.Exists(inbox) &&
            (!OperatingSystem.IsWindows() || !Directory.Exists(Path.GetDirectoryName(inbox)))) return stock;
        try
''')

edit("PreparedRuntimeScenes98.cs", '''    private static string ResolveLocked(string stock, string inbox, string store)
    {
        var withdrawals = ApplyLibraryRemovals98(inbox);
        var folders = Directory.EnumerateDirectories(inbox).Where(path => !Path.GetFileName(path).StartsWith('.'));
        var previous = LastAdmissions98(store);
        var sources = PrioritizeInputs98(SelectedFolders(inbox), folders, previous, store);''', '''    internal static bool IsWindowsSceneDrop98(string folder)
    {
        string receipt = Path.Combine(folder, ReceiptName);
        if (!File.Exists(receipt)) return false;
        try
        {
            using var doc = JsonDocument.Parse(ReadReceipt(receipt));
            return doc.RootElement.TryGetProperty("schema", out var schema) && schema.GetString() == Schema;
        }
        catch (Exception error) when (IsDataError(error))
        {
            // The scene receiver reports malformed input. Keep it away from the ordinary asset receiver.
            return true;
        }
    }

    private static IEnumerable<string> LooseSceneFolders98(string inbox)
    {
        if (Directory.Exists(inbox))
            foreach (string folder in Directory.EnumerateDirectories(inbox))
                if (!Path.GetFileName(folder).StartsWith('.')) yield return folder;

        string? parent = Path.GetDirectoryName(inbox);
        if (!OperatingSystem.IsWindows() || !Directory.Exists(parent)) yield break;
        foreach (string folder in Directory.EnumerateDirectories(parent))
            if (!Path.GetFileName(folder).StartsWith('.') &&
                !folder.Equals(inbox, StringComparison.OrdinalIgnoreCase) && IsWindowsSceneDrop98(folder))
                yield return folder;
    }

    private static string ResolveLocked(string stock, string inbox, string store)
    {
        var withdrawals = ApplyLibraryRemovals98(inbox);
        var previous = LastAdmissions98(store);
        var sources = PrioritizeInputs98(SelectedFolders(inbox), LooseSceneFolders98(inbox), previous, store);''')

edit("PreparedRuntimeSceneLibrary98.cs", '''                foreach (string folder in Directory.GetDirectories(inbox))
                {
                    if (Path.GetFileName(folder).StartsWith('.')) continue;
                    string receipt = Member(folder, ReceiptName);''', '''                foreach (string folder in LooseSceneFolders98(inbox).ToArray())
                {
                    string receipt = Member(folder, ReceiptName);''')

edit("PartitionedNativeProfileImports98.Archive.cs", '''                else if (Directory.Exists(source) && File.Exists(Path.Combine(source, CaptureName)))''',
     '''                else if (Directory.Exists(source) && PreparedRuntimeScenes98.IsWindowsSceneDrop98(source))
                    continue;
                else if (Directory.Exists(source) && File.Exists(Path.Combine(source, CaptureName)))''')
