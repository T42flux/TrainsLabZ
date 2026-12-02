"""Reuse stock directory enumeration metadata when stamping the prepared route view."""

edit("PreparedRuntimeScenes98.cs", r'''        var pending = new Stack<string>();
        pending.Push(root);
        while (pending.TryPop(out string? directory))
        {
            foreach (string path in Directory.EnumerateFileSystemEntries(directory))
            {
                var attributes = File.GetAttributes(path);
                if ((attributes & FileAttributes.ReparsePoint) != 0)
                    throw new InvalidDataException("Stock resource view cannot traverse an alias: " + path);
                if ((attributes & FileAttributes.Directory) != 0) pending.Push(path);
                else yield return (Path.GetRelativePath(root, path).Replace('\\', '/'), new FileInfo(path));
            }
        }''', r'''        var pending = new Stack<DirectoryInfo>();
        pending.Push(new DirectoryInfo(root));
        while (pending.TryPop(out var directory))
        {
            foreach (var entry in directory.EnumerateFileSystemInfos())
            {
                if ((entry.Attributes & FileAttributes.ReparsePoint) != 0)
                    throw new InvalidDataException("Stock resource view cannot traverse an alias: " + entry.FullName);
                if (entry is DirectoryInfo child) pending.Push(child);
                else if (entry is FileInfo file)
                    yield return (Path.GetRelativePath(root, file.FullName).Replace('\\', '/'), file);
            }
        }''')
