"""Withhold only the route whose companion handoff failed and preserve independent selections."""

edit("PreparedRuntimeScenes98.cs", """                var descriptors = ReadEditors(package);
                foreach (var file in package.Files)""", """                var descriptors = ReadEditors(package);
                QueueCompanions98(inbox, package);
                foreach (var file in package.Files)""")
edit("PreparedRuntimeScenes98.cs", """        QueueCompanions98(inbox, packages);
        return target;""", """        return target;""")

# Match the checked-in first receiver, retaining its KUID and path checks above this method.
name = "PreparedRuntimeSceneCompanions98.cs"
original = (patch_path.parent / name).read_text(encoding="utf-8")
start = original.index("    private static void QueueCompanions98(")
end = original.rindex("\n}")
edit(name, original[start:end], """    private static void QueueCompanions98(string sceneInbox, Package package)
    {
        if (package.Companions.Count == 0) return;
        string marker = Member(sceneInbox, ".companions/" + package.Digest);
        UserSessionRegistry93.NoLinks(marker);
        if (File.Exists(marker)) return;
        string inbox = Path.GetDirectoryName(sceneInbox)!;
        var staged = new List<(string Pending, string Target)>();
        try
        {
            foreach (string member in package.Companions)
            {
                string source = Member(package.Folder, member);
                if (new FileInfo(source).Length > LocalKuidPackage98.MaximumArchiveBytes)
                    throw new InvalidDataException("Companion archive exceeds the portable package size limit.");
                string digest = package.Files[member];
                string target = Member(inbox, digest + LocalKuidPackage98.Extension);
                UserSessionRegistry93.NoLinks(target);
                if (File.Exists(target))
                {
                    if (HashFile(target) != digest)
                        throw new InvalidDataException("Companion target contains different data: " + digest);
                    continue;
                }
                string pending = target + ".pending-" + Guid.NewGuid().ToString("N");
                staged.Add((pending, target));
                File.Copy(source, pending);
                if (HashFile(pending) != digest)
                    throw new InvalidDataException("Companion archive differs from its scene receipt.");
            }
            // Publish only after every member is present and valid. A retry recognizes previously delivered files.
            foreach (var file in staged) File.Move(file.Pending, file.Target, overwrite: false);
            Directory.CreateDirectory(Path.GetDirectoryName(marker)!);
            using var delivered = new FileStream(marker, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        }
        finally
        {
            foreach (var file in staged) if (File.Exists(file.Pending)) File.Delete(file.Pending);
        }
    }""")
