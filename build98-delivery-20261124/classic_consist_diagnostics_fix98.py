"""Keep the Windows import diagnostics channel and host preparation hint for other raw inputs."""

edit("WindowsClassicSourceDrops98.cs", '''        using var guard = OpenLock(retained);
        foreach (string pending in Directory.EnumerateDirectories(retained, "*.pending").ToArray())''', '''        var pendingDrops = Directory.EnumerateDirectories(retained, "*.pending").ToArray();
        if (pendingDrops.Length == 0) return;
        using var guard = OpenLock(retained);
        foreach (string pending in pendingDrops)''')

edit("PartitionedNativeProfileImports98.Archive.cs", '''        WindowsClassicSourceDrops98.Resume(userData, inbox);''', '''        try { WindowsClassicSourceDrops98.Resume(userData, inbox); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            DebugLog.Add(DebugSeverity.Warning, "local-asset-import", "Classic source recovery: " + error.Message);
        }''')

edit("PartitionedNativeProfileImports98.Archive.cs", '''                else if (IsClassicSourceDrop98(source))
                    WindowsClassicSourceDrops98.Queue(userData, source);''', '''                else if (IsClassicSourceDrop98(source))
                {
                    try { WindowsClassicSourceDrops98.Queue(userData, source); }
                    catch (InvalidDataException error)
                    {
                        string detail = error.Message.Contains(LocalKuidPackage98.PrepareClassicSource98, StringComparison.Ordinal)
                            ? error.Message : error.Message + " " + LocalKuidPackage98.PrepareClassicSource98;
                        DebugLog.Add(DebugSeverity.Warning, "local-asset-import", Path.GetFileName(source) + ": " + detail);
                    }
                }''')
