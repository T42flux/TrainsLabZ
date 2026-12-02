"""Limit ordinary Windows Classic import to KUID and hash folders."""

picker = "WindowsLocalImportSelection98.cs"
edit(picker,
     "internal static Task<string?> PickAndStage(string? state, nint owner, bool folder)",
     "internal static Task<string?> PickAndStage(string? state, nint owner)")
edit(picker, '''                string? startingFolder = folder ? PlayerDataLayout98.ClassicHashWorkspace98(state) : null;
                string? selected = Pick(owner, folder, startingFolder);''', '''                string startingFolder = PlayerDataLayout98.ClassicHashWorkspace98(state);
                string? selected = Pick(owner, startingFolder);''')
edit(picker,
     "private static string? Pick(nint owner, bool folder, string? startingFolder)",
     "private static string? Pick(nint owner, string startingFolder)")
edit(picker, '''            dialog.SetOptions(options | ForceFileSystem | (folder ? PickFolders : 0));
            dialog.SetTitle(folder ? "Import asset folder" : "Import asset file");
            dialog.SetOkButtonLabel("Import");
            if (startingFolder is not null)
            {
                Guid shellItem = typeof(IShellItem).GUID;
                int hr = SHCreateItemFromParsingName(startingFolder, 0, in shellItem, out nint defaultFolder);
                if (hr >= 0)
                {
                    try { dialog.SetDefaultFolder(defaultFolder); }
                    finally { Marshal.Release(defaultFolder); }
                }
            }
            if (!folder)
                dialog.SetFileTypes(1, [new() { Name = "Trainz asset files", Pattern = "*.cdp;*.cdp2;*.tlkuid;*.zip;*.chump" }]);''', '''            dialog.SetOptions(options | ForceFileSystem | PickFolders);
            dialog.SetTitle("Import KUID or hash folder");
            dialog.SetOkButtonLabel("Import");
            Guid shellItem = typeof(IShellItem).GUID;
            int hr = SHCreateItemFromParsingName(startingFolder, 0, in shellItem, out nint defaultFolder);
            if (hr >= 0)
            {
                try { dialog.SetDefaultFolder(defaultFolder); }
                finally { Marshal.Release(defaultFolder); }
            }''')
edit(picker, '''        bool folder = Directory.Exists(source);
        if (name.Length == 0 || !folder && (!File.Exists(source) || !IsArchive(source)))
            throw new InvalidDataException("Choose a Trainz asset file, an asset folder or a hash folder.");
        bool scene = folder && PreparedRuntimeScenes98.IsWindowsSceneDrop98(source);
        bool prepared = scene || folder && (File.Exists(Path.Combine(source, "package.json")) ||
            File.Exists(Path.Combine(source, PartitionedNativeProfileImports98.CaptureName)) ||
            File.Exists(Path.Combine(source, PreparedLegacyMapImports98.ReceiptName)));
        if (folder && !prepared && !PartitionedNativeProfileImports98.IsClassicSourceDrop98(source))
            throw new InvalidDataException("This folder contains no supported asset, hash bucket or prepared package.");''', '''        if (name.Length == 0 || !Directory.Exists(source))
            throw new InvalidDataException("Choose a KUID folder or a Trainz hash folder.");
        bool scene = PreparedRuntimeScenes98.IsWindowsSceneDrop98(source);
        bool prepared = scene || File.Exists(Path.Combine(source, "package.json")) ||
            File.Exists(Path.Combine(source, PartitionedNativeProfileImports98.CaptureName)) ||
            File.Exists(Path.Combine(source, PreparedLegacyMapImports98.ReceiptName));
        if (!prepared && !PartitionedNativeProfileImports98.IsClassicSourceDrop98(source))
            throw new InvalidDataException("This folder contains no supported KUID content or hash bucket.");''')
edit(picker, "        if (folder && IsWithin(source, inbox))", "        if (IsWithin(source, inbox))")
edit(picker, '''            if (folder)
            {
                Directory.CreateDirectory(copy);
                CopyMembers(source, copy, prepared, scene);
                Directory.Move(copy, destination);
            }
            else
            {
                using (var input = File.OpenRead(source))
                    CopyMember(input, copy, LocalKuidPackage98.MaximumArchiveBytes);
                File.Move(copy, destination);
            }''', '''            Directory.CreateDirectory(copy);
            CopyMembers(source, copy, prepared, scene);
            Directory.Move(copy, destination);''')
edit(picker, '''    private static bool IsArchive(string path) => Path.GetExtension(path).ToLowerInvariant()
        is ".cdp" or ".cdp2" or ".tlkuid" or ".zip" or ".chump";

''', "")
edit(picker, '''    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct FilterSpec
    {
        [MarshalAs(UnmanagedType.LPWStr)] public string Name;
        [MarshalAs(UnmanagedType.LPWStr)] public string Pattern;
    }

''', "")
edit(picker,
     "        void SetFileTypes(uint count, [MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 0)] FilterSpec[] types);",
     "        void SetFileTypes(uint count, nint types);")

edit("PartitionedNativeProfileImports98.Archive.cs", '''        if (File.Exists(source))
            return Path.GetExtension(source).Equals(".cdp", StringComparison.OrdinalIgnoreCase) ||
                Path.GetExtension(source).Equals(".cdp2", StringComparison.OrdinalIgnoreCase) ||
                Path.GetExtension(source).Equals(".chump", StringComparison.OrdinalIgnoreCase);
''', "")

browser = "TrainzLabWindow.Browser93.cs"
edit(browser, '''        StageWindowsLocalImport98(folder: false);
    }

    private void StageWindowsLocalImport98(bool folder)
    {
        if (!OperatingSystem.IsWindows() || _importedWindowsImport98 is not null) return;
        using var process = System.Diagnostics.Process.GetCurrentProcess();
        _importedStatus98 = folder ? "Choose an asset or hash folder." : "Choose an asset file.";
        _importedWindowsImport98 = WindowsLocalImportSelection98.PickAndStage(
            _options.StateDir, process.MainWindowHandle, folder);''', '''        if (!OperatingSystem.IsWindows() || _importedWindowsImport98 is not null) return;
        using var process = System.Diagnostics.Process.GetCurrentProcess();
        _importedStatus98 = "Choose a KUID folder or a Trainz hash folder.";
        _importedWindowsImport98 = WindowsLocalImportSelection98.PickAndStage(
            _options.StateDir, process.MainWindowHandle);''')
edit(browser, '''            _importedStatus98 = "Copy Classic asset folders, CDP files or prepared content here, then restart TrainzLab.";
            DebugLog.Add(DebugSeverity.Info, "local-asset-import",
                "Use the inbox for .tlkuid packages and prepared maps or profiles. Put prepared runtime scene folders in prepared-scenes. " +
                global::TrainzLab.Assets.LocalKuidPackage98.PrepareClassicSource98);''', '''            _importedStatus98 = "Copy KUID or Trainz hash folders here, then restart TrainzLab.";''')
edit(browser,
     "error is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception",
     "error is IOException or UnauthorizedAccessException or InvalidDataException or System.ComponentModel.Win32Exception")
edit(browser, '''            string label = _options.PickLocalKuidPackage98 is not null ? "Import local assets" : "Open asset inbox";
            AddControl''', '''            string label = "Import folder";
            AddControl''')
edit(browser, '''        string label = _options.PickLocalKuidPackage98 is not null ? "Import local assets" : "Open asset inbox";
        NativePill''', '''        string label = "Import folder";
        NativePill''')
edit(browser,
     '            string hint = "Place .tlkuid packages in this folder, then open a route or session.";',
     '            string hint = "Choose a KUID folder or a Trainz hash folder.";')

ui = "TrainzLabWindow.ImportedContent98.cs"
edit(ui,
     "float actionWidth = (WindowsLocalKuidPicker98 ? 590 : (LocalKuidImportAvailable98 ? 3 : 2) * 87) * d;",
     "float actionWidth = (WindowsLocalKuidPicker98 ? 480 : LocalKuidImportAvailable98 ? 300 : 174) * d;")
edit(ui, '''            Button("import", "Import file", new(actionLeft + 174 * d, search.Y, 103 * d, search.H),
                OpenLocalKuidImport98, enabled: ready);
            Button("import-folder", "Import folder", new(actionLeft + 284 * d, search.Y, 113 * d, search.H),
                () => StageWindowsLocalImport98(folder: true), enabled: ready);
            Button("hash-folders", "Hash folders", new(actionLeft + 404 * d, search.Y, 106 * d, search.H),
                () => OpenLocalKuidStorage98(hashes: true));
            Button("inbox", "Inbox", new(actionLeft + 517 * d, search.Y, 66 * d, search.H),
                () => OpenLocalKuidStorage98(hashes: false));
        }
        else if (LocalKuidImportAvailable98)
            Button("import", "Import", new(actionLeft + 174 * d, search.Y, 80 * d, search.H), OpenLocalKuidImport98);''', '''            Button("import-folder", "Import folder", new(actionLeft + 174 * d, search.Y, 113 * d, search.H),
                OpenLocalKuidImport98, enabled: ready);
            Button("hash-folders", "Hash folders", new(actionLeft + 294 * d, search.Y, 106 * d, search.H),
                () => OpenLocalKuidStorage98(hashes: true));
            Button("inbox", "Inbox", new(actionLeft + 407 * d, search.Y, 66 * d, search.H),
                () => OpenLocalKuidStorage98(hashes: false));
        }
        else if (LocalKuidImportAvailable98)
            Button("import-folder", "Import folder", new(actionLeft + 174 * d, search.Y, 119 * d, search.H), OpenLocalKuidImport98);''')
