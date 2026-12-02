"""Send all members of Windows Classic drops to the shared import dispatcher."""

edit("WindowsClassicSourceDrops98.cs", '''            bool queued = Directory.Exists(source)
                ? ClassicSourceConsists98.TryQueueFolder(userData, source)
                : ClassicSourceConsists98.TryQueue(userData, source);
            if (!queued) throw new InvalidDataException(LocalKuidPackage98.PrepareClassicSource98);''', '''            if (Directory.Exists(source))
                ClassicSourceImports98.QueueFolder(userData, name, FolderMembers(source));
            else
            {
                using var input = File.OpenRead(source);
                if (!ClassicSourceImports98.TryQueue(userData, input))
                    throw new InvalidDataException(LocalKuidPackage98.PrepareClassicSource98);
            }''')

edit("WindowsClassicSourceDrops98.cs", '''    private static void Complete(string userData, string inbox, string pending)''', '''    private static IEnumerable<(string Name, Func<Stream> Open)> FolderMembers(string root)
    {
        var directories = new Stack<string>();
        directories.Push(root);
        int folders = 1;
        while (directories.TryPop(out string? directory))
        {
            UserSessionRegistry93.NoLinks(directory);
            foreach (string path in Directory.EnumerateFileSystemEntries(directory))
            {
                UserSessionRegistry93.NoLinks(path);
                if ((File.GetAttributes(path) & FileAttributes.Directory) != 0)
                {
                    if (++folders > 8192) throw new InvalidDataException("Classic input has too many folders.");
                    directories.Push(path);
                }
                else
                {
                    string relative = Path.GetRelativePath(root, path).Replace(Path.DirectorySeparatorChar, '/');
                    yield return (relative, () =>
                    {
                        UserSessionRegistry93.NoLinks(path);
                        return File.OpenRead(path);
                    });
                }
            }
        }
    }

    private static void Complete(string userData, string inbox, string pending)''')

edit("PartitionedNativeProfileImports98.Archive.cs", '''        return Directory.EnumerateDirectories(source, "hash-*").Any(directory => HashBucket(Path.GetFileName(directory)));''', '''        return Directory.EnumerateDirectories(source).Any(directory =>
        {
            string leaf = Path.GetFileName(directory);
            return HashBucket(leaf) || leaf.StartsWith("kuid ", StringComparison.OrdinalIgnoreCase) ||
                leaf.StartsWith("kuid2 ", StringComparison.OrdinalIgnoreCase);
        });''')

edit("TrainzLabWindow.Browser93.cs", "Copy a consist source or prepared content here, then restart TrainzLab.",
     "Copy Classic paint, consist sources or prepared content here, then restart TrainzLab.")
