"""Admit source-backed consist templates through the existing local KUID store."""

add("LocalKuidConsists98.cs")

addons = "LocalKuidAddons98.cs"
edit(addons,
     '''    internal readonly Dictionary<SurveyorNativeKuid, string> GroundNames = new();''',
     '''    internal readonly Dictionary<SurveyorNativeKuid, string> GroundNames = new();
    internal readonly Dictionary<SurveyorNativeKuid, LocalPreparedConsist98> Consists = new();''')
edit(addons,
     '''                    LoadLocalAddon98(root, folder, key, materials, meshes, textures, splines, ground, loaded);
                    seen.Add(key);''',
     '''                    if (row.TryGetProperty("kind", out var kind) && kind.GetString() == "consist")
                    {
                        var dependencies = row.GetProperty("dependencies").EnumerateArray()
                            .Select(reference => PortableKey98(reference.GetString()));
                        var consist = ReadLocalConsist98(PortablePath98(root, PortableOriginalFolder98(key)), folder, key,
                            PreparedLocalVehicleStore98.Text(row, "name"), dependencies);
                        loaded.Consists.Add(key, consist);
                    }
                    else LoadLocalAddon98(root, folder, key, materials, meshes, textures, splines, ground, loaded);
                    seen.Add(key);''')
edit(addons,
     '''        or JsonException or InvalidDataException or ArgumentException or InvalidOperationException
        or KeyNotFoundException or FormatException or OverflowException;''',
     '''        or JsonException or InvalidDataException or ArgumentException or InvalidOperationException
        or KeyNotFoundException or FormatException or OverflowException or NotSupportedException;''')

packages = "LocalKuidPackages98.cs"
edit(packages,
     '''                string converted = PortablePath98(scratch, row.Converted);
                var payload = Path.Combine(converted, "asset.json");''',
     '''                string converted = PortablePath98(scratch, row.Converted);
                if (row.Kind == "consist")
                {
                    ReadLocalConsist98(PortablePath98(scratch, row.Original), converted, row.Key,
                        row.IndexRow["name"]!.GetValue<string>(), row.Dependencies);
                    continue;
                }
                var payload = Path.Combine(converted, "asset.json");''')
edit(packages,
     '''                kind is not ("scenery" or "track" or "groundtexture" or "traincar") || traincar && rows.GetArrayLength() != 1)''',
     '''                kind is not ("scenery" or "track" or "groundtexture" or "traincar" or "consist") || traincar && rows.GetArrayLength() != 1)''')
edit(packages,
     '''        var owned = assets.SelectMany(row => new[] { row.Original, row.Converted }).ToHashSet(StringComparer.Ordinal);''',
     '''        var owned = assets.SelectMany(row => new[] { row.Original, row.Converted }).ToHashSet(StringComparer.Ordinal);
        var consists = assets.Where(row => row.Kind == "consist").Select(row => row.Converted).ToHashSet(StringComparer.Ordinal);''')
edit(packages,
     '''                        (!name.StartsWith("converted/", StringComparison.Ordinal) ||
                         name[(folder + 1)..] is "asset.json" or "meshes.bin");''',
     '''                        (!name.StartsWith("converted/", StringComparison.Ordinal) ||
                         (consists.Contains(name[..folder]) ? name[(folder + 1)..] == "consist.json" :
                            name[(folder + 1)..] is "asset.json" or "meshes.bin"));''')
edit(packages,
     '''            if (!exactNames.Contains(asset.Converted + "/asset.json") ||
                asset.Kind != "groundtexture" && !exactNames.Contains(asset.Converted + "/meshes.bin") ||
                !result.Keys.Any(name => name.StartsWith(asset.Original + "/", StringComparison.Ordinal) &&
                    name[(asset.Original.Length + 1)..].ToLowerInvariant() is "config.txt" or "config.chump"))''',
     '''            bool consist = asset.Kind == "consist";
            if (!exactNames.Contains(asset.Converted + (consist ? "/consist.json" : "/asset.json")) ||
                !consist && asset.Kind != "groundtexture" && !exactNames.Contains(asset.Converted + "/meshes.bin") ||
                !result.Keys.Any(name => name.StartsWith(asset.Original + "/", StringComparison.Ordinal) &&
                    (name[(asset.Original.Length + 1)..].Equals("config.chump", StringComparison.OrdinalIgnoreCase) ||
                     !consist && name[(asset.Original.Length + 1)..].Equals("config.txt", StringComparison.OrdinalIgnoreCase))))''')

inventory = "ImportedContentInventory98.cs"
edit(inventory,
     '''        "map" => "Routes", "profile" => "Sessions", "traincar" => powered ? "Locomotives" : "Trains",''',
     '''        "map" => "Routes", "profile" => "Sessions", "traincar" => powered ? "Locomotives" : "Trains", "consist" => "Trains",''')
edit(inventory,
     '''                if (kind is not ("scenery" or "track" or "groundtexture")) return;''',
     '''                if (kind is not ("scenery" or "track" or "groundtexture" or "consist")) return;''')
edit(inventory,
     '''                if (!File.Exists(config) && !File.Exists(configText)) return;
                using var asset = JsonDocument.Parse''',
     '''                if (!File.Exists(config) && !File.Exists(configText)) return;
                var refs = entry.GetProperty("dependencies").EnumerateArray()
                    .Select(value => AssetLoader.ImportedContentKey98(value.GetString())).Distinct().ToDictionary(id => id);
                if (kind == "consist")
                {
                    var consist = AssetLoader.ReadLocalConsist98(original, converted, key, Text(entry, "name"), refs.Keys);
                    items.Add(key, new(key, consist.Name, kind, checked(TreeSize(original) + TreeSize(converted)), null, null, refs)
                    {
                        InstalledUtc = File.GetCreationTimeUtc(converted)
                    });
                    return;
                }
                using var asset = JsonDocument.Parse''')
edit(inventory,
     '''                var refs = entry.GetProperty("dependencies").EnumerateArray()
                    .Select(value => AssetLoader.ImportedContentKey98(value.GetString())).Distinct().ToDictionary(id => id);
                string description = native is not null ? Description(native) : "";''',
     '''                string description = native is not null ? Description(native) : "";''')
edit(inventory,
     '''    private static SurveyorNativeConfig ConfigContainer(SurveyorNativeConfigField field)''',
     '''    internal static SurveyorNativeConfig ConfigContainer(SurveyorNativeConfigField field)''')
