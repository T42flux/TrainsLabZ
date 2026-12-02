"""Queue eligible Classic consist drops from the ordinary Windows asset inbox."""

add("WindowsClassicSourceDrops98.cs")

edit("PartitionedNativeProfileImports98.Archive.cs", '''        foreach (string source in Directory.EnumerateFileSystemEntries(inbox).Order(StringComparer.Ordinal))''', '''        var drops = Directory.EnumerateFileSystemEntries(inbox).Order(StringComparer.Ordinal).ToArray();
        string userData = PlayerDataLayout98.UserData(state);
        WindowsClassicSourceDrops98.Resume(userData, inbox);
        foreach (string source in drops)''')

edit("PartitionedNativeProfileImports98.Archive.cs", '''                else if (IsClassicSourceDrop98(source))
                    DebugLog.Add(DebugSeverity.Warning, "local-asset-import",
                        Path.GetFileName(source) + ": " + LocalKuidPackage98.PrepareClassicSource98);''', '''                else if (IsClassicSourceDrop98(source))
                    WindowsClassicSourceDrops98.Queue(userData, source);''')

edit("PartitionedNativeProfileImports98.Archive.cs", '''            return Path.GetExtension(source).Equals(".cdp", StringComparison.OrdinalIgnoreCase) ||
                Path.GetExtension(source).Equals(".cdp2", StringComparison.OrdinalIgnoreCase);''', '''            return Path.GetExtension(source).Equals(".cdp", StringComparison.OrdinalIgnoreCase) ||
                Path.GetExtension(source).Equals(".cdp2", StringComparison.OrdinalIgnoreCase) ||
                Path.GetExtension(source).Equals(".chump", StringComparison.OrdinalIgnoreCase);''')

edit("TrainzLabWindow.Browser93.cs", '''Copy prepared content here, then restart TrainzLab. Raw CDP or hash folders need preparation.''',
    '''Copy a consist source or prepared content here, then restart TrainzLab.''')
