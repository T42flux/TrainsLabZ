"""Supplier edits added with wq.py."""

edit('NativeMapNameSource.External98.cs', r'''        if (actors.GetArrayLength() is < 1 or > 150000)
            throw new InvalidDataException("Invalid external actor identity count.");''',
    r'''        int actorCount = actors.GetArrayLength();
        if (actorCount > 150000 || (actorCount == 0 && !HasEmptyOriginalObjects98(directory, sourceObs)))
            throw new InvalidDataException("Invalid external actor identity count.");''')

edit('NativeMapNameSource.External98.cs', r'''    private static NativeMapNameSource? LoadExternalMapNames98(string directory)''',
    r'''    private static bool HasEmptyOriginalObjects98(string directory, string? sourceObs)
    {
        if (sourceObs is null) return false;
        string path = Path.Combine(directory, "native-source", "route", "mapfile.obs");
        if (!File.Exists(path)) return false;
        UserSessionRegistry93.NoLinks(path);
        if (new FileInfo(path).Length is < 1 or > 64 * 1024 * 1024) return false;
        byte[] bytes = File.ReadAllBytes(path);
        string digest = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        if (!string.Equals(digest, sourceObs, StringComparison.Ordinal)) return false;
        var original = new SurveyorNativeRecords(bytes, prefix: 9);
        return original.Records.Count == 0 && original.EndOffset == bytes.Length;
    }

    private static NativeMapNameSource? LoadExternalMapNames98(string directory)''')
