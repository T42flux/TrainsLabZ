"""Route Android SAF Classic consist inputs to the shared source converter."""

import json
from pathlib import Path


def apply_android_raw_classic_consist_host98(output, desktop):
    manifest = json.loads((desktop / "sources.json").read_text(encoding="utf-8-sig"))
    owner = next((row for row in manifest["sources"] if row["logical"].endswith("/ClassicSourceConsists98.cs")), None)
    if owner is None or "public static string PreparationHint" not in Path(owner["source"]).read_text(encoding="utf-8-sig"):
        return
    path = output / "files/src/Game/Android/ShellApp/AndroidShellActivity.cs"
    text = path.read_text(encoding="utf-8-sig")

    def replace(before, after):
        nonlocal text
        if text.count(before) != 1:
            raise ValueError(f"Android Classic consist dispatch anchor differs: {before!r}")
        text = text.replace(before, after, 1)

    replace('"Asset package (.tlkuid), map or profile ZIP", "Prepared asset, map, scene, route or session folder"',
            '"Asset package, ZIP or Classic CDP/CDP2", "Prepared folder or Classic consist folder"')
    replace('                !TrainzLab.Engine.PreparedLegacyMapImports98.TryQueueArchive(userData, temporary, cancellation))',
            '''                !TrainzLab.Engine.PreparedLegacyMapImports98.TryQueueArchive(userData, temporary, cancellation) &&
                !TryQueueClassicPicker98(() => TrainzLab.Assets.ClassicSourceConsists98.TryQueue(userData, temporary, cancellation)))''')
    replace('''        int listed = 0;

        Stream? OpenMember(string path)
        {
            string id = rootId;
            string[] parts = path.Split('/');
            for (int part = 0; part < parts.Length; part++)
            {
                cancellation.ThrowIfCancellationRequested();
                if (!children.TryGetValue(id, out var entries))
                {
                    using var childUri = global::Android.Provider.DocumentsContract.BuildChildDocumentsUriUsingTree(uri, id);
                    using var cursor = resolver.Query(childUri, new[] { "document_id", "_display_name", "mime_type" },
                        null, null, null) ?? throw new IOException("The selected folder cannot be listed.");
                    entries = new(StringComparer.OrdinalIgnoreCase);
                    while (cursor.MoveToNext())
                    {
                        cancellation.ThrowIfCancellationRequested();
                        if (++listed > 32768) throw new InvalidDataException("The prepared folder has too many document entries.");
                        string? name = cursor.GetString(1);
                        string? childId = cursor.GetString(0);
                        string? mime = cursor.GetString(2);
                        if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(childId) || string.IsNullOrEmpty(mime)) continue;
                        if (!entries.TryAdd(name, (name, childId, mime))) entries[name] = null;
                    }
                    children.Add(id, entries);
                }
                if (!entries.TryGetValue(parts[part], out var match)) return null;''',
            '''        var incompleteListings = new HashSet<string>(StringComparer.Ordinal);
        int listed = 0;

        Dictionary<string, (string Name, string Id, string Mime)?> ListChildren(string id)
        {
            cancellation.ThrowIfCancellationRequested();
            if (children.TryGetValue(id, out var entries)) return entries;
            using var childUri = global::Android.Provider.DocumentsContract.BuildChildDocumentsUriUsingTree(uri, id);
            using var cursor = resolver.Query(childUri, new[] { "document_id", "_display_name", "mime_type" },
                null, null, null) ?? throw new IOException("The selected folder cannot be listed.");
            entries = new(StringComparer.OrdinalIgnoreCase);
            while (cursor.MoveToNext())
            {
                cancellation.ThrowIfCancellationRequested();
                if (++listed > 32768) throw new InvalidDataException("The selected folder has too many document entries.");
                string? name = cursor.GetString(1);
                string? childId = cursor.GetString(0);
                string? mime = cursor.GetString(2);
                if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(childId) || string.IsNullOrEmpty(mime))
                {
                    incompleteListings.Add(id);
                    continue;
                }
                if (!entries.TryAdd(name, (name, childId, mime))) entries[name] = null;
            }
            children.Add(id, entries);
            return entries;
        }

        Stream? OpenDocument(string id)
        {
            cancellation.ThrowIfCancellationRequested();
            using var document = global::Android.Provider.DocumentsContract.BuildDocumentUriUsingTree(uri, id);
            return resolver.OpenInputStream(document);
        }

        Stream? OpenMember(string path)
        {
            string id = rootId;
            string[] parts = path.Split('/');
            for (int part = 0; part < parts.Length; part++)
            {
                if (!ListChildren(id).TryGetValue(parts[part], out var match)) return null;''')
    replace('''            using var document = global::Android.Provider.DocumentsContract.BuildDocumentUriUsingTree(uri, id);
            return resolver.OpenInputStream(document);
        }

        using var preparedScene''',
            '''            return OpenDocument(id);
        }

        static bool IsHashBucket(string name) => name.Length == 7 &&
            name.StartsWith("hash-", StringComparison.OrdinalIgnoreCase) &&
            System.Uri.IsHexDigit(name[5]) && System.Uri.IsHexDigit(name[6]);

        static bool SafeSourceName(string name) => name is not ("." or "..") &&
            !name.Contains('/') && !name.Contains('\\\\') && !name.Any(char.IsControl);

        bool TryQueueClassicFolder()
        {
            var rootEntries = ListChildren(rootId);
            bool single = rootEntries.ContainsKey("config.chump");
            using var rootDocument = global::Android.Provider.DocumentsContract.BuildDocumentUriUsingTree(uri, rootId);
            using var rootCursor = resolver.Query(rootDocument, new[] { "_display_name" }, null, null, null);
            string? rootName = rootCursor?.MoveToNext() == true ? rootCursor.GetString(0) : null;
            bool bucket = rootName is not null && IsHashBucket(rootName);
            if (!single && !bucket && !rootEntries.Keys.Any(IsHashBucket)) return false;
            if (string.IsNullOrWhiteSpace(rootName) || !SafeSourceName(rootName))
                throw new InvalidDataException("The selected Classic folder has no usable display name.");

            var seen = new HashSet<string>(StringComparer.Ordinal) { rootId };
            var configs = new List<(string Name, Func<Stream> Open)>();

            IEnumerable<(string Name, string Id, string Mime)> RawChildren(string id)
            {
                var entries = ListChildren(id);
                if (incompleteListings.Contains(id))
                    throw new InvalidDataException("The provider returned an incomplete Classic folder listing.");
                foreach (var entry in entries)
                {
                    cancellation.ThrowIfCancellationRequested();
                    if (entry.Value is not { } node || !SafeSourceName(node.Name) || !seen.Add(node.Id))
                        throw new InvalidDataException($"Ambiguous Classic folder member {entry.Key}.");
                    yield return node;
                }
            }

            void AddConfig(string id, string path)
            {
                bool found = false;
                foreach (var node in RawChildren(id))
                {
                    if (node.Mime == directoryMime || !node.Name.Equals("config.chump", StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException($"Classic consist folder {path} contains an unsupported member {node.Name}.");
                    if (configs.Count == TrainzLab.Assets.ClassicSourceConsists98.MaximumConfigs)
                        throw new InvalidDataException("The selected Classic folder contains too many configs.");
                    string member = path + "/" + node.Name;
                    configs.Add((member, () => OpenDocument(node.Id) ?? throw new IOException($"Cannot read {member}.")));
                    found = true;
                }
                if (!found) throw new InvalidDataException($"Classic consist folder {path} has no config.chump.");
            }

            void ReadBucket(string id, string path)
            {
                foreach (var node in RawChildren(id))
                {
                    if (node.Mime != directoryMime)
                        throw new InvalidDataException($"Classic storage bucket {path} contains an unsupported member {node.Name}.");
                    AddConfig(node.Id, path + "/" + node.Name);
                }
            }

            if (single) AddConfig(rootId, rootName);
            else if (bucket) ReadBucket(rootId, rootName);
            else
            {
                foreach (var node in RawChildren(rootId))
                {
                    if (node.Mime != directoryMime || !IsHashBucket(node.Name))
                        throw new InvalidDataException($"Classic storage contains an unsupported member {node.Name}.");
                    ReadBucket(node.Id, rootName + "/" + node.Name);
                }
            }

            if (configs.Count == 0) throw new InvalidDataException("The selected Classic storage has no config.chump members.");
            TrainzLab.Assets.ClassicSourceConsists98.QueueConfigs(userData, configs, cancellation);
            return true;
        }

        using var preparedScene''')
    replace('''                if (preparedMap is null ||
                    !TrainzLab.Engine.PreparedLegacyMapImports98.TryQueueFolder(userData, preparedMap, OpenMember, cancellation))
                    TrainzLab.Assets.AssetLoader.QueuePreparedLocalKuidFolder98(userData, OpenMember, cancellation);''',
            '''                if (preparedMap is not null &&
                    TrainzLab.Engine.PreparedLegacyMapImports98.TryQueueFolder(userData, preparedMap, OpenMember, cancellation))
                    return;
                if (ListChildren(rootId).ContainsKey("package.json") || !TryQueueClassicPicker98(TryQueueClassicFolder))
                    TrainzLab.Assets.AssetLoader.QueuePreparedLocalKuidFolder98(userData, OpenMember, cancellation);''')
    replace('    private void ShowLocalKuidPickerFailure98(Exception error)',
            '''    private static bool TryQueueClassicPicker98(Func<bool> queue)
    {
        try { return queue(); }
        catch (InvalidDataException error)
        {
            string hint = TrainzLab.Assets.ClassicSourceConsists98.PreparationHint;
            if (error.Message.Contains(hint, StringComparison.Ordinal)) throw;
            throw new InvalidDataException(error.Message + " " + hint, error);
        }
    }

    private void ShowLocalKuidPickerFailure98(Exception error)''')
    path.write_text(text, encoding="utf-8")
