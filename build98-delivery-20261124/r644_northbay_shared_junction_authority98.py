"""Retain the original Northbay lever authority beside the shared Classic route catalogues."""

edit("NorthbayJunctionScene98.cs", '''        foreach (var document in Documents)
        {
            if (junctions.GetProperty("inputs").GetProperty(document.File).GetString() != document.Sha256 ||''', '''        RouteCatalogues98.EnsureRegistered(directory);
        if (RouteCatalogues98.DeclaredFile(NorthbayFreeDrive98.MapId, "junctionTriggerRanges") is not null &&
            source.GetProperty("externalMapNames98").TryGetProperty("junctionSourceMembers", out _))
        {
            VerifySharedJunctionLedger98(directory);
            hashes.Add("external-junction-sources/manifest.json", AssetProof);
            return true;
        }
        foreach (var document in Documents)
        {
            if (junctions.GetProperty("inputs").GetProperty(document.File).GetString() != document.Sha256 ||''')
edit("NorthbayJunctionScene98.cs", '''    internal static bool OwnsSourceHashes(IReadOnlyDictionary<string, string> hashes)
        => Documents.All(document => hashes.TryGetValue(document.File, out var sha) && sha == document.Sha256);''', '''    internal static bool OwnsSourceHashes(IReadOnlyDictionary<string, string> hashes)
        => hashes.TryGetValue("external-junction-sources/manifest.json", out var assets) && assets == AssetProof ||
            Documents.All(document => hashes.TryGetValue(document.File, out var sha) && sha == document.Sha256);

    // The old full-ledger digest also covered unrelated trackside rows. A Classic
    // rebuild can add those rows while the original junction owner remains intact.
    private static void VerifySharedJunctionLedger98(string directory)
    {
        using var proof = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(directory, "external-junction-sources", "manifest.json")));
        var root = proof.RootElement;
        if (Hash(Path.Combine(directory, "native-source", "route", "mapfile.obs")) != root.GetProperty("originalObsSha256").GetString() ||
            Hash(Path.Combine(directory, "authored_route.trk")) != root.GetProperty("originalTrackSha256").GetString())
            throw new InvalidDataException("The shared junction ledger differs from its original OBS/TRK sources.");
        using var scenery = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(directory, "source_scenery.json")));
        using var attachments = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(directory, "source_attachments.json")));
        var records = Junctions(scenery, "records");
        var mounts = Junctions(attachments, "instances");
        var owners = root.GetProperty("actors");
        if (records.Count != owners.GetArrayLength() || mounts.Count != owners.GetArrayLength())
            throw new InvalidDataException("The shared junction ledger differs from the original actor population.");
        foreach (var original in owners.EnumerateArray())
        {
            int offset = original.GetProperty("rawTagOffset").GetInt32();
            if (!records.TryGetValue(offset, out var record) || !mounts.TryGetValue(offset, out var mount) ||
                record.GetProperty("recordId").GetUInt32() != original.GetProperty("actor").GetUInt32() ||
                record.GetProperty("sourceKuid").GetString() != original.GetProperty("exactWireKuid").GetString() ||
                mount.GetProperty("sourceKuid").GetString() != original.GetProperty("exactWireKuid").GetString() ||
                mount.GetProperty("resolvedHandle").GetUInt32() != original.GetProperty("routeHandle").GetUInt32() ||
                BitConverter.SingleToUInt32Bits(mount.GetProperty("resolvedDistance").GetSingle()) != original.GetProperty("distanceBits").GetUInt32() ||
                mount.GetProperty("resolvedForward").GetBoolean() != original.GetProperty("forward").GetBoolean() ||
                !Words(record, "sourcePoseWords").SequenceEqual(Words(original, "originalPoseWords")) ||
                !Words(record, "placementIndices").SequenceEqual(Words(mount, "placementIndices")) ||
                !Floats(mount, "resolvedPosition").SequenceEqual(Floats(original, "resolvedPosition")) ||
                BitConverter.SingleToUInt32Bits(mount.GetProperty("yaw").GetSingle()) !=
                    BitConverter.SingleToUInt32Bits(original.GetProperty("resolvedYawDegrees").GetSingle()))
                throw new InvalidDataException("The shared junction mount differs from its original actor at " + offset);
        }

        static Dictionary<int, JsonElement> Junctions(JsonDocument bank, string rows) => bank.RootElement.GetProperty(rows)
            .EnumerateArray().Where(row => row.GetProperty("tag").GetString() == "bOnj")
            .ToDictionary(row => row.GetProperty("recordOffset").GetInt32());
        static IEnumerable<uint> Words(JsonElement row, string name) => row.GetProperty(name).EnumerateArray().Select(value => value.GetUInt32());
        static IEnumerable<uint> Floats(JsonElement row, string name) => row.GetProperty(name).EnumerateArray()
            .Select(value => BitConverter.SingleToUInt32Bits(value.GetSingle()));
    }''')
edit("NorthbayJunctionScene98.cs", '''        string path = Path.Combine(assetsDirectory, "backend",
            NativeRouteContent111.JunctionTriggerFile(Path.GetFileName(Path.TrimEndingDirectorySeparator(mapDirectory))));
        if (!IsVerified(mapDirectory)) return path;''', '''        string map = Path.GetFileName(Path.TrimEndingDirectorySeparator(mapDirectory));
        RouteCatalogues98.EnsureRegistered(mapDirectory);
        string path = Path.Combine(assetsDirectory, "backend", NativeRouteContent111.JunctionTriggerFile(map));
        if (RouteCatalogues98.DeclaredFile(map, "junctionTriggerRanges") is not null || !IsVerified(mapDirectory)) return path;''')
