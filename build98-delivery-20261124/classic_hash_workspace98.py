"""Give each player five editable, empty Classic hash buckets."""

edit("PlayerDataLayout98.cs",
     '    internal static string Editing(string? stateDir) => Path.Combine(Open(stateDir).UserData, "editing");',
     '''    internal static string Editing(string? stateDir) => Path.Combine(Open(stateDir).UserData, "editing");

    internal static string ClassicHashWorkspace98(string? stateDir)
    {
        string editing = Editing(stateDir);
        string root = Path.Combine(editing, "hash-buckets");
        UserSessionRegistry93.NoLinks(root);
        if (Directory.Exists(root)) return root;

        string staging = Path.Combine(editing, ".hash-buckets-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(staging);
        try
        {
            for (int bucket = 1; bucket <= 5; bucket++)
                Directory.CreateDirectory(Path.Combine(staging, FormattableString.Invariant($"hash-{bucket:X2}")));
            try { Directory.Move(staging, root); }
            catch (IOException) when (Directory.Exists(root)) { UserSessionRegistry93.NoLinks(root); }
        }
        finally
        {
            if (Directory.Exists(staging)) Directory.Delete(staging, recursive: true);
        }
        return root;
    }''')

edit("Program.cs", '''                if (OperatingSystem.IsWindows())
                    Assets.AssetLoader.PrepareDesktopLocalContentInputs98(assetsDir, player);''',
     '''                if (OperatingSystem.IsWindows())
                {
                    try { PlayerDataLayout98.ClassicHashWorkspace98(player); }
                    catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
                    { DebugLog.Add(DebugSeverity.Warning, "local-asset-import", error.Message); }
                    Assets.AssetLoader.PrepareDesktopLocalContentInputs98(assetsDir, player);
                }''')

edit("WindowsLocalImportSelection98.cs", '''                string? selected = Pick(owner, folder);''',
     '''                string? startingFolder = folder ? PlayerDataLayout98.ClassicHashWorkspace98(state) : null;
                string? selected = Pick(owner, folder, startingFolder);''')
edit("WindowsLocalImportSelection98.cs",
     '    private static string? Pick(nint owner, bool folder)',
     '    private static string? Pick(nint owner, bool folder, string? startingFolder)')
edit("WindowsLocalImportSelection98.cs", '''            dialog.SetOkButtonLabel("Import");
            if (!folder)''', '''            dialog.SetOkButtonLabel("Import");
            if (startingFolder is not null)
            {
                Guid shellItem = typeof(IShellItem).GUID;
                int hr = SHCreateItemFromParsingName(startingFolder, 0, in shellItem, out nint item);
                if (hr >= 0)
                {
                    try { dialog.SetDefaultFolder(item); }
                    finally { Marshal.Release(item); }
                }
            }
            if (!folder)''')
edit("WindowsLocalImportSelection98.cs",
     '    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]',
     '''    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int SHCreateItemFromParsingName(string path, nint bindContext, in Guid type, out nint item);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]''')

edit("TrainzLabWindow.Browser93.cs", '''    private void OpenLocalKuidInbox98()
    {
        try
        {
            string inbox = Path.Combine(PlayerDataLayout98.Editing(_options.StateDir), "kuid-inbox");
            Directory.CreateDirectory(Path.Combine(inbox, "prepared-scenes"));''',
     '''    private void OpenLocalKuidStorage98(bool hashes)
    {
        try
        {
            if (hashes)
            {
                string workspace = PlayerDataLayout98.ClassicHashWorkspace98(_options.StateDir);
                using var browser = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(workspace) { UseShellExecute = true });
                _importedStatus98 = "Add your assets, then choose Import folder.";
                return;
            }
            string inbox = Path.Combine(PlayerDataLayout98.Editing(_options.StateDir), "kuid-inbox");
            Directory.CreateDirectory(Path.Combine(inbox, "prepared-scenes"));''')
edit("TrainzLabWindow.Browser93.cs",
     '            _importedStatus98 = "Could not open the local asset inbox. " + error.Message;',
     '            _importedStatus98 = "Could not open the local asset folders. " + error.Message;')

edit("TrainzLabWindow.ImportedContent98.cs", "WindowsLocalKuidPicker98 ? 477", "WindowsLocalKuidPicker98 ? 590")
edit("TrainzLabWindow.ImportedContent98.cs",
     '''            Button("inbox", "Inbox", new(actionLeft + 404 * d, search.Y, 66 * d, search.H), OpenLocalKuidInbox98);''',
     '''            Button("hash-folders", "Hash folders", new(actionLeft + 404 * d, search.Y, 106 * d, search.H),
                () => OpenLocalKuidStorage98(hashes: true));
            Button("inbox", "Inbox", new(actionLeft + 517 * d, search.Y, 66 * d, search.H),
                () => OpenLocalKuidStorage98(hashes: false));''')
