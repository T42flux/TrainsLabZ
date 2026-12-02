"""Supplier edits added with wq.py."""

edit('PlaytestMissingScenery98.cs', r'''            if (RouteCatalogues98.Find(Assets.MapId) is null) return [];

            string directory = NativeEffectiveMetadata93.DirectoryFor(Assets);
            string obsPath''',
    r'''            if (RouteCatalogues98.Find(Assets.MapId) is null) return [];
            return ReadOriginalMissingScenery98(NativeEffectiveMetadata93.DirectoryFor(Assets), Assets.MapId);
        }

        internal static IReadOnlyList<MissingSceneryOccurrence98> ReadOriginalMissingScenery98(string directory, string map)
        {
            string obsPath''')

edit('PlaytestMissingScenery98.cs', r'''                byte[] bytes = File.ReadAllBytes(obsPath);
                using var manifest = JsonDocument.Parse(File.ReadAllBytes(drawPath));
                var root = manifest.RootElement;
                if (root.GetProperty("schema").GetString() != "source-scenery/1" ||
                    root.GetProperty("sourceObsSha256").GetString() != NativeDomainBytes93.Hash(bytes))
                    throw new InvalidDataException("Missing scenery source does not match the route OBS.");''',
    r'''                byte[] bytes = File.ReadAllBytes(obsPath);
                byte[] ledger = File.ReadAllBytes(drawPath);
                using var manifest = JsonDocument.Parse(ledger);
                var root = manifest.RootElement;
                if (root.GetProperty("schema").GetString() != "source-scenery/1")
                    throw new InvalidDataException("Missing scenery source has the wrong scene ledger schema.");
                string obsHash = NativeDomainBytes93.Hash(bytes);
                if (root.TryGetProperty("sourceObsSha256", out var pinned))
                {
                    if (pinned.GetString() != obsHash)
                        throw new InvalidDataException("Missing scenery source does not match the route OBS.");
                }
                else
                {
                    // The generic route preparer pins both files through the same
                    // native map authority that the existing junction reader uses.
                    var hashes = NativeMapNameSource.Load(directory).SourceHashes;
                    if (hashes.GetValueOrDefault("mapfile.obs") != obsHash ||
                        hashes.GetValueOrDefault("source_scenery.json") != NativeDomainBytes93.Hash(ledger))
                        throw new InvalidDataException("Missing scenery source has no verified original OBS and scene ledger pair.");
                }''')

edit('PlaytestMissingScenery98.cs', r'''                    Console.Error.WriteLine($"Missing scenery in {Assets.MapId}: {missing.Count} placed actors, " +''',
    r'''                    Console.Error.WriteLine($"Missing scenery in {map}: {missing.Count} placed actors, " +''')

edit('PlaytestMissingScenery98.cs', r'''                Console.Error.WriteLine($"Missing scenery markers for {Assets.MapId}: {error.Message}");''',
    r'''                Console.Error.WriteLine($"Missing scenery markers for {map}: {error.Message}");''')
