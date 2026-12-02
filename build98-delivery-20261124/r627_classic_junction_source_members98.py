"""Carry monolithic Classic junction input pins through the external name owner."""

edit("NativeMapNameSource.External98.cs", '''        NorthbayJunctionScene98.AddSourceHashes(directory, map.RootElement, verifiedMembers);
        HighlandTrackTargets98.AddNameSourceHashes(directory, verifiedMembers);
        var result = new NativeMapNameSource { SourceHashes = verifiedMembers };''', '''        NorthbayJunctionScene98.AddSourceHashes(directory, map.RootElement, verifiedMembers);
        HighlandTrackTargets98.AddNameSourceHashes(directory, verifiedMembers);
        if (declaration.TryGetProperty("junctionSourceMembers", out var junctionMembers))
        {
            if (root.TryGetProperty("sourceObsMembers", out _) || sourceRoute.ValueKind != JsonValueKind.Object ||
                sourceRoute.GetProperty("config").GetString() != "native-source/route" ||
                junctionMembers.ValueKind != JsonValueKind.Object || junctionMembers.EnumerateObject().Count() != 2)
                throw new InvalidDataException("Classic junction inputs require their monolithic authored OBS source.");
            string original = Path.Combine(directory, "native-source", "route", "mapfile.obs");
            if (UserSessionSourceCoordinator93.HashFile(original, 64 * 1024 * 1024) != sourceObs)
                throw new InvalidDataException("Classic junction inputs differ from the original OBS catalogue.");
            foreach (string name in new[] { "source_scenery.json", "source_attachments.json" })
            {
                string actual = UserSessionSourceCoordinator93.HashFile(Path.Combine(directory, name), 64 * 1024 * 1024);
                if (!junctionMembers.TryGetProperty(name, out var expected) || expected.GetString() != actual ||
                    !verifiedMembers.TryAdd(name, actual))
                    throw new InvalidDataException("Classic junction input differs from its declared source: " + name);
            }
        }
        var result = new NativeMapNameSource { SourceHashes = verifiedMembers };''')
