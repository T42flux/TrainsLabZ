"""Recognize selected Classic asset collections in desktop and mobile inboxes."""

shared = patch_path.with_name("classic_source_hash_wrappers98.py")
exec(compile(shared.read_text(encoding="utf-8"), str(shared), "exec"))

edit("PartitionedNativeProfileImports98.Archive.cs",
     '''            string leaf = Path.GetFileName(directory);
            return HashBucket(leaf) || leaf.StartsWith("kuid ", StringComparison.OrdinalIgnoreCase) ||
                leaf.StartsWith("kuid2 ", StringComparison.OrdinalIgnoreCase);''',
     '''            if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0) return false;
            string leaf = Path.GetFileName(directory);
            return HashBucket(leaf) || leaf.StartsWith("kuid ", StringComparison.OrdinalIgnoreCase) ||
                leaf.StartsWith("kuid2 ", StringComparison.OrdinalIgnoreCase) ||
                File.Exists(Path.Combine(directory, "config.txt")) ||
                File.Exists(Path.Combine(directory, "config.chump"));''')
