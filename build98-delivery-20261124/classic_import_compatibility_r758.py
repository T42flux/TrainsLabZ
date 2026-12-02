"""Return previously claimed raw files to the inbox under folder-only intake."""

edit("WindowsClassicSourceDrops98.cs", '''            if (Directory.Exists(source) && File.Exists(Path.Combine(source, "package.json")))
                AssetLoader.QueuePreparedLocalKuidFolder98(userData, relative =>
                {
                    string path = Path.Combine(source, relative);
                    UserSessionRegistry93.NoLinks(path);
                    return File.Exists(path) ? File.OpenRead(path) : null;
                }, CancellationToken.None);
            else if (Directory.Exists(source))
                ClassicSourceImports98.QueueFolder(userData, name, FolderMembers(source), routeStock: routeStock);
            else
            {
                using var input = File.OpenRead(source);
                if (!ClassicSourceImports98.TryQueue(userData, input, routeStock: routeStock))
                    throw new InvalidDataException(LocalKuidPackage98.PrepareClassicSource98);
            }''', '''            if (!Directory.Exists(source))
                throw new InvalidDataException("Choose a KUID folder or a Trainz hash folder.");
            if (File.Exists(Path.Combine(source, "package.json")))
                AssetLoader.QueuePreparedLocalKuidFolder98(userData, relative =>
                {
                    string path = Path.Combine(source, relative);
                    UserSessionRegistry93.NoLinks(path);
                    return File.Exists(path) ? File.OpenRead(path) : null;
                }, CancellationToken.None);
            else
                ClassicSourceImports98.QueueFolder(userData, name, FolderMembers(source), routeStock: routeStock);''')
