"""Check the loose hash layout before staging, leaving packed archive members untouched."""

edit("ClassicSourceGroundTextureInput98.cs",
    "    internal static string SourcePath(string path)\n",
    "    internal static bool IsUnknownArchive(string name) => UnknownArchive.IsMatch(name);\n\n"
    "    internal static string SourcePath(string path)\n")

edit("ClassicSourceImports98.cs", '''        string root = SourcePath(rootName);
        if (root.Contains('/')) throw new InvalidDataException("Expected one Classic selected directory name.");
        var files = new Dictionary<string, Func<Stream>>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, open) in members)
        {
            cancellation.ThrowIfCancellationRequested();
            string path = SourcePath(name);
            if (files.Count == MaximumMembers || !files.TryAdd(path, open))
                throw new InvalidDataException("Too many or repeated Classic source members: " + path);
        }
        CheckFileDirectoryCollisions(files);
        var groups = GroupFolder(root, files);
''', '''        var files = ReadFolderMembers(rootName, members, cancellation, out _);
        var groups = GroupFolder(rootName, files);
''')

edit("ClassicSourceImports98.cs", '''    private static Dictionary<string, Dictionary<string, Func<Stream>>> GroupFolder(string root,
''', '''    internal const string PackedHashFolderMessage =
        "This bucket has packed .tzarc files. Choose a Trainz 12 hash folder with loose KUID folders.";

    internal static Dictionary<string, Func<Stream>> InspectFolder(string rootName,
        IEnumerable<(string Name, Func<Stream> Open)> members, out int skippedArchives)
    {
        var files = ReadFolderMembers(rootName, members, CancellationToken.None, out skippedArchives);
        _ = GroupFolder(rootName, files);
        return files;
    }

    private static Dictionary<string, Func<Stream>> ReadFolderMembers(string rootName,
        IEnumerable<(string Name, Func<Stream> Open)> members, CancellationToken cancellation, out int skippedArchives)
    {
        string root = SourcePath(rootName);
        if (root.Contains('/')) throw new InvalidDataException("Expected one Classic selected directory name.");
        bool bucket = ClassicSourceConsists98.IsBucket(root);
        var files = new Dictionary<string, Func<Stream>>(StringComparer.OrdinalIgnoreCase);
        skippedArchives = 0;
        int count = 0;
        foreach (var (name, open) in members)
        {
            cancellation.ThrowIfCancellationRequested();
            if (++count > MaximumMembers)
                throw new InvalidDataException("The selected Classic folder contains too many files.");

            string normalized = name.Replace('\\\\', '/');
            int separator = normalized.IndexOf('/');
            bool archiveSibling = separator < 0 ? bucket : !bucket &&
                separator == normalized.LastIndexOf('/') && ClassicSourceConsists98.IsBucket(normalized[..separator]);
            if (archiveSibling && ClassicSourceGroundTextures98.IsUnknownArchive(normalized))
            {
                _ = SourcePath(normalized[..normalized.LastIndexOf('.')]);
                skippedArchives++;
                continue;
            }

            string path = SourcePath(normalized);
            if (!files.TryAdd(path, open))
                throw new InvalidDataException("Repeated Classic source member: " + path);
        }
        if (skippedArchives != 0 && files.Count == 0)
            throw new InvalidDataException(PackedHashFolderMessage);
        if (skippedArchives != 0 && ConfigName(files) is not null)
            throw new InvalidDataException("A loose Classic KUID folder contains a packed archive.");
        if (files.Count == 0)
            throw new InvalidDataException("This folder is empty. Choose a KUID folder containing config.txt or config.chump.");
        CheckFileDirectoryCollisions(files);
        return files;
    }

    private static Dictionary<string, Dictionary<string, Func<Stream>>> GroupFolder(string root,
''')

edit("PartitionedNativeProfileImports98.Archive.cs", '''                        string detail = error.Message.Contains(LocalKuidPackage98.PrepareClassicSource98, StringComparison.Ordinal)
''', '''                        string detail = error.Message == ClassicSourceImports98.PackedHashFolderMessage ||
                            error.Message.Contains(LocalKuidPackage98.PrepareClassicSource98, StringComparison.Ordinal)
''')

edit("WindowsLocalImportSelection98.cs", '''                completion.SetResult(selected is null ? null : StageSelection(state, selected));
''', '''                if (selected is null)
                {
                    completion.SetResult(null);
                    return;
                }
                StageSelectionWithReport(state, selected, out int skippedArchives);
                completion.SetResult(skippedArchives == 0 ? "Queued. Restart TrainzLab to install." :
                    $"Skipped {skippedArchives} packed files. Restart to install the loose KUIDs.");
''')

edit("WindowsLocalImportSelection98.cs", '''    internal static string StageSelection(string? state, string selected)
    {
''', '''    internal static string StageSelection(string? state, string selected) => StageSelectionWithReport(state, selected, out _);

    private static string StageSelectionWithReport(string? state, string selected, out int skippedArchives)
    {
''')

edit("WindowsLocalImportSelection98.cs", '''        string editing = PlayerDataLayout98.Editing(state);
''', '''        skippedArchives = 0;
        var members = WindowsClassicSourceDrops98.FolderMembers(source);
        if (!prepared)
        {
            var loose = ClassicSourceImports98.InspectFolder(name, members, out skippedArchives);
            members = loose.Select(member => (member.Key, member.Value));
        }

        string editing = PlayerDataLayout98.Editing(state);
''')

edit("WindowsLocalImportSelection98.cs", '''            CopyMembers(source, copy, prepared, scene);''',
    '''            CopyMembers(members, copy, prepared, scene);''')

edit("WindowsLocalImportSelection98.cs", '''    private static void CopyMembers(string source, string destination, bool prepared, bool scene)
''', '''    private static void CopyMembers(IEnumerable<(string Name, Func<Stream> Open)> members, string destination,
        bool prepared, bool scene)
''')

edit("WindowsLocalImportSelection98.cs", '''        foreach (var member in WindowsClassicSourceDrops98.FolderMembers(source))
''', '''        foreach (var member in members)
''')

edit("TrainzLabWindow.ImportedContent98.cs", '''                _importedStatus98 = import.GetAwaiter().GetResult() is null
                    ? null : "Queued. Restart TrainzLab to install.";
''', '''                _importedStatus98 = import.GetAwaiter().GetResult();
''')
