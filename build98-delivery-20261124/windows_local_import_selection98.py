"""Open a Windows file or folder picker from Imported Content and stage its selection."""

add("WindowsLocalImportSelection98.cs")

edit("WindowsClassicSourceDrops98.cs",
    "    private static IEnumerable<(string Name, Func<Stream> Open)> FolderMembers(string root)",
    "    internal static IEnumerable<(string Name, Func<Stream> Open)> FolderMembers(string root)")
edit("PartitionedNativeProfileImports98.Archive.cs",
    "    private static bool IsClassicSourceDrop98(string source)",
    "    internal static bool IsClassicSourceDrop98(string source)")

edit("TrainzLabWindow.Browser93.cs", '''    private void OpenLocalKuidImport98()
    {
        if (_options.PickLocalKuidPackage98 is { } pick) { pick(); return; }
        try''', '''    private bool WindowsLocalKuidPicker98 => OperatingSystem.IsWindows() && _options.PickLocalKuidPackage98 is null;

    private void OpenLocalKuidImport98()
    {
        if (_options.PickLocalKuidPackage98 is { } pick) { pick(); return; }
        StageWindowsLocalImport98(folder: false);
    }

    private void StageWindowsLocalImport98(bool folder)
    {
        if (!OperatingSystem.IsWindows() || _importedWindowsImport98 is not null) return;
        using var process = System.Diagnostics.Process.GetCurrentProcess();
        _importedStatus98 = folder ? "Choose an asset or hash folder." : "Choose an asset file.";
        _importedWindowsImport98 = WindowsLocalImportSelection98.PickAndStage(
            _options.StateDir, process.MainWindowHandle, folder);
    }

    private void OpenLocalKuidInbox98()
    {
        try''')
edit("TrainzLabWindow.Browser93.cs",
    '            _shellMessage = "Could not open the local asset inbox. " + error.Message;',
    '            _importedStatus98 = "Could not open the local asset inbox. " + error.Message;')

edit("TrainzLabWindow.ImportedContent98.cs",
    "    private Task<string>? _importedRemoval98;",
    "    private Task<string>? _importedRemoval98;\n    private Task<string?>? _importedWindowsImport98;")
edit("TrainzLabWindow.ImportedContent98.cs", '''        if (!ImportedPageActive98) return;
        if (_importedRemoval98 is { IsCompleted: true } removal)''', '''        if (_importedWindowsImport98 is { IsCompleted: true } import)
        {
            _importedWindowsImport98 = null;
            try
            {
                _importedStatus98 = import.GetAwaiter().GetResult() is null
                    ? null : "Queued. Restart TrainzLab to install.";
            }
            catch (Exception error)
            {
                DebugLog.Add(DebugSeverity.Error, "local-asset-import", error.ToString());
                _importedStatus98 = error.Message;
            }
        }
        if (!ImportedPageActive98) return;
        if (_importedRemoval98 is { IsCompleted: true } removal)''')
edit("TrainzLabWindow.ImportedContent98.cs",
    "        float actionWidth = (LocalKuidImportAvailable98 ? 3 : 2) * 87 * d;",
    "        float actionWidth = (WindowsLocalKuidPicker98 ? 477 : (LocalKuidImportAvailable98 ? 3 : 2) * 87) * d;")
edit("TrainzLabWindow.ImportedContent98.cs", '''        if (LocalKuidImportAvailable98)
            Button("import", "Import", new(actionLeft + 174 * d, search.Y, 80 * d, search.H), OpenLocalKuidImport98);''',
    '''        if (WindowsLocalKuidPicker98)
        {
            bool ready = _importedWindowsImport98 is null;
            Button("import", "Import file", new(actionLeft + 174 * d, search.Y, 103 * d, search.H),
                OpenLocalKuidImport98, enabled: ready);
            Button("import-folder", "Import folder", new(actionLeft + 284 * d, search.Y, 113 * d, search.H),
                () => StageWindowsLocalImport98(folder: true), enabled: ready);
            Button("inbox", "Inbox", new(actionLeft + 404 * d, search.Y, 66 * d, search.H), OpenLocalKuidInbox98);
        }
        else if (LocalKuidImportAvailable98)
            Button("import", "Import", new(actionLeft + 174 * d, search.Y, 80 * d, search.H), OpenLocalKuidImport98);''')
