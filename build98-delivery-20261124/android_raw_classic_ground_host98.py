"""Adapt Android SAF dispatch to the shared Classic ground and consist converter."""

import json


def apply_android_raw_classic_ground_host98(output, desktop):
    manifest = json.loads((desktop / "sources.json").read_text(encoding="utf-8-sig"))
    if not any(row["logical"].endswith("/ClassicSourceImports98.cs") for row in manifest["sources"]):
        return
    path = output / "files/src/Game/Android/ShellApp/AndroidShellActivity.cs"
    text = path.read_text(encoding="utf-8-sig")

    def replace(before, after):
        nonlocal text
        if text.count(before) != 1:
            raise ValueError(f"Android Classic source dispatch anchor differs: {before!r}")
        text = text.replace(before, after, 1)

    replace('"Prepared folder or Classic consist folder"', '"Prepared folder or Classic source folder"')
    replace('            string hint = TrainzLab.Assets.ClassicSourceConsists98.PreparationHint;',
            '            string hint = TrainzLab.Assets.ClassicSourceImports98.PreparationHint;')
    replace('''            if (!TrainzLab.Engine.PartitionedNativeProfileImports98.TryQueueArchive(userData, temporary, cancellation) &&
                !TrainzLab.Engine.PreparedLegacyMapImports98.TryQueueArchive(userData, temporary, cancellation) &&
                !TryQueueClassicPicker98(() => TrainzLab.Assets.ClassicSourceConsists98.TryQueue(userData, temporary, cancellation)))
            {
                TrainzLab.Assets.AssetLoader.ValidatePreparedLocalKuidDocument98(temporary, cancellation);
                File.Move(temporary, name + TrainzLab.Assets.LocalKuidPackage98.Extension);
            }''',
            '''            if (TrainzLab.Engine.PartitionedNativeProfileImports98.TryQueueArchive(userData, temporary, cancellation) ||
                TrainzLab.Engine.PreparedLegacyMapImports98.TryQueueArchive(userData, temporary, cancellation))
                return;
            if (TryQueueClassicPicker98(() =>
                {
                    using var source = File.OpenRead(temporary);
                    return TrainzLab.Assets.ClassicSourceImports98.TryQueue(userData, source, cancellation);
                }))
                return;
            TrainzLab.Assets.AssetLoader.ValidatePreparedLocalKuidDocument98(temporary, cancellation);
            File.Move(temporary, name + TrainzLab.Assets.LocalKuidPackage98.Extension);''')

    start = '        bool TryQueueClassicFolder()\n'
    end = '        using var preparedScene = OpenMember('
    if text.count(start) != 1 or text.count(end) != 1 or text.index(start) >= text.index(end):
        raise ValueError("Android Classic source folder boundaries differ.")
    replacement = '''        bool TryQueueClassicFolder()
        {
            static bool IsConfig(string name) => name.Equals("config.chump", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("config.txt", StringComparison.OrdinalIgnoreCase);

            var rootEntries = ListChildren(rootId);
            using var rootDocument = global::Android.Provider.DocumentsContract.BuildDocumentUriUsingTree(uri, rootId);
            using var rootCursor = resolver.Query(rootDocument, new[] { "_display_name" }, null, null, null);
            string? rootName = rootCursor?.MoveToNext() == true ? rootCursor.GetString(0) : null;
            bool classic = rootEntries.Keys.Any(name => IsConfig(name) || IsHashBucket(name)) ||
                rootName is not null && IsHashBucket(rootName) ||
                rootEntries.Values.Any(entry => entry is { } node && node.Mime == directoryMime &&
                    ListChildren(node.Id).Keys.Any(IsConfig));
            if (!classic) return false;
            if (string.IsNullOrWhiteSpace(rootName) || !SafeSourceName(rootName))
                throw new InvalidDataException("The selected Classic folder has no usable display name.");

            var seen = new HashSet<string>(StringComparer.Ordinal) { rootId };
            var members = new List<(string Name, Func<Stream> Open)>();

            void Collect(string id, string prefix, int depth)
            {
                var entries = ListChildren(id);
                if (incompleteListings.Contains(id))
                    throw new InvalidDataException("The provider returned an incomplete Classic folder listing.");
                foreach (var entry in entries)
                {
                    cancellation.ThrowIfCancellationRequested();
                    if (entry.Value is not { } node || !SafeSourceName(node.Name) || !seen.Add(node.Id))
                        throw new InvalidDataException($"Ambiguous Classic folder member {entry.Key}.");
                    string member = prefix + node.Name;
                    if (member.Length > TrainzLab.Assets.ClassicSourceImports98.MaximumPathLength ||
                        depth > TrainzLab.Assets.ClassicSourceImports98.MaximumPathDepth)
                        throw new InvalidDataException("The selected Classic folder has an oversized member path.");
                    if (node.Mime == directoryMime)
                        Collect(node.Id, member + "/", depth + 1);
                    else
                    {
                        if (members.Count == TrainzLab.Assets.ClassicSourceImports98.MaximumMembers)
                            throw new InvalidDataException("The selected Classic folder contains too many members.");
                        members.Add((member, () => OpenDocument(node.Id) ?? throw new IOException($"Cannot read {member}.")));
                    }
                }
            }

            Collect(rootId, "", 1);
            TrainzLab.Assets.ClassicSourceImports98.QueueFolder(userData, rootName, members, cancellation);
            return true;
        }

'''
    text = text[:text.index(start)] + replacement + text[text.index(end):]
    archive_owner = next((row for row in manifest["sources"]
                          if row["logical"].endswith("/PreparedRuntimeScenes98.cs")), None)
    if archive_owner and "public static bool TryQueueArchive(" in desktop.joinpath(
            archive_owner["source"]).read_text(encoding="utf-8-sig"):
        replace(
            "TrainzLab.Engine.PreparedLegacyMapImports98.TryQueueArchive(userData, temporary, cancellation))",
            "TrainzLab.Engine.PreparedLegacyMapImports98.TryQueueArchive(userData, temporary, cancellation) ||\n"
            "                TrainzLab.Engine.PreparedRuntimeScenes98.TryQueueArchive(userData, temporary, cancellation))",
        )
    if any(row["logical"].endswith("/ClassicRawRoutePrepare98.cs") for row in manifest["sources"]):
        # The picker must look up exact resources in the immutable deployment,
        # not the effective scene overlay that it can replace on restart.
        replace("            AndroidAppContext.Install(deployment.Root);",
                "            AndroidAppContext.Install(deployment.Root);\n"
                '            AppContext.SetData("TrainzLab.ClassicRouteImport.Stock98", deployment.AssetRoot);')
        for call in ("TryQueue(userData, source, cancellation)", "QueueFolder(userData, rootName, members, cancellation)"):
            replace("ClassicSourceImports98." + call, "ClassicSourceImports98." + call[:-1] +
                    ', AppContext.GetData("TrainzLab.ClassicRouteImport.Stock98") as string)')
    path.write_text(text, encoding="utf-8")
