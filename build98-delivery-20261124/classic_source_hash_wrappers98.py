"""Use the Classic hash bucket grammar for the selected directory's basename."""

edit("ClassicSourceImports98.cs", '''        bool selectedBucket = root.StartsWith("hash-", StringComparison.OrdinalIgnoreCase);
        if (selectedBucket && !ClassicSourceConsists98.IsBucket(root))
            throw new InvalidDataException("Malformed Classic selected hash bucket name.");
        if (!selectedBucket && ConfigName(files) is not null)
            return new(StringComparer.OrdinalIgnoreCase) { [root] = files };
        if (ClassicSourceConsists98.IsKuidLeaf(root))
            throw new InvalidDataException("The selected Classic KUID folder has no direct config.");''', '''        bool hasDirectConfig = ConfigName(files) is not null;
        bool hasBucketChildren = !hasDirectConfig && files.Keys.Any(path =>
        {
            int slash = path.IndexOf('/');
            return slash > 0 && ClassicSourceConsists98.IsBucket(path[..slash]);
        });
        bool selectedBucket = !hasBucketChildren && ClassicSourceConsists98.IsBucket(root);
        if (!selectedBucket && hasDirectConfig)
            return new(StringComparer.OrdinalIgnoreCase) { [root] = files };
        if (!hasBucketChildren && ClassicSourceConsists98.IsKuidLeaf(root))
            throw new InvalidDataException("The selected Classic KUID folder has no direct config.");''')
