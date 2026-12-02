"""Accept ordinary prepared KUID folders through the existing Windows inbox journal."""

edit("PartitionedNativeProfileImports98.Archive.cs",
     '''                else if (IsClassicSourceDrop98(source))''',
     '''                else if (Directory.Exists(source) && File.Exists(Path.Combine(source, "package.json")))
                {
                    diagnostic = "local-asset-import";
                    WindowsClassicSourceDrops98.Queue(userData, source);
                }
                else if (IsClassicSourceDrop98(source))''')

edit("PartitionedNativeProfileImports98.Archive.cs",
     '''        foreach (string source in drops)
        {
            try''',
     '''        foreach (string source in drops)
        {
            string diagnostic = "partitioned-profile-import";
            try''')

edit("PartitionedNativeProfileImports98.Archive.cs",
     '''                DebugLog.Add(DebugSeverity.Warning, "partitioned-profile-import", Path.GetFileName(source) + ": " + error.Message);''',
     '''                DebugLog.Add(DebugSeverity.Warning, diagnostic, Path.GetFileName(source) + ": " + error.Message);''')

edit("WindowsClassicSourceDrops98.cs",
     '''            if (Directory.Exists(source))
                ClassicSourceImports98.QueueFolder(userData, name, FolderMembers(source));''',
     '''            if (Directory.Exists(source) && File.Exists(Path.Combine(source, "package.json")))
                AssetLoader.QueuePreparedLocalKuidFolder98(userData, relative =>
                {
                    string path = Path.Combine(source, relative);
                    UserSessionRegistry93.NoLinks(path);
                    return File.Exists(path) ? File.OpenRead(path) : null;
                }, CancellationToken.None);
            else if (Directory.Exists(source))
                ClassicSourceImports98.QueueFolder(userData, name, FolderMembers(source));''')
