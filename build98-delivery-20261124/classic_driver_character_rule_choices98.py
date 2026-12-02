"""Use the admitted driver character catalogue in existing authored-rule readers."""

edit("NativeDriverAssignmentOwner.cs", '''        string key = CompiledSessionProperties83.Text(properties, "driver");
        if (CompiledSessionProperties83.Find(properties, "driver") is { ValueKind: JsonValueKind.Object } identity &&
            identity.TryGetProperty("version", out var revision) && revision.TryGetInt32(out int version))''',
     '''        return CompiledSessionProperties83.Find(properties, "driver") is { } identity
            ? ResolveDriverAsset98(identity) : "";
    }

    internal string ResolveDriverAsset98(JsonElement identity)
    {
        string key = CompiledSessionProperties83.Scalar(identity);
        if (identity.ValueKind == JsonValueKind.Object && identity.TryGetProperty("version", out var revision) &&
            uint.TryParse(CompiledSessionProperties83.Scalar(revision), out uint version) && version <= 127)''')

edit("TrainzLabWindow.SurveyorDriverSchedule98.cs", '''        using var roster = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(_options.AssetsDir, "catalog", "quickdrive_driver_assets.json")));
        var portraits = roster.RootElement.GetProperty("drivers").EnumerateArray().OrderBy(row => row.GetProperty("order").GetInt32())
            .Select(row => (Kuid: row.GetProperty("kuid").GetString()!, Name: row.GetProperty("name").GetString()!,
                Image: row.GetProperty("portrait").GetString()!)).ToArray();''',
     '''        var portraits = TrainzLab.Assets.ClassicSourceGroundTextures98.DriverCharacter
            .ReadChoices(_options.AssetsDir, _options.StateDir);''')
edit("TrainzLabWindow.SurveyorDriverSchedule98.cs", '''                .Select(row => (Name: CompiledSessionProperties83.Text(row.Value, "name"),
                    Kuid: CompiledSessionProperties83.Text(row.Value, "driver"))).ToArray()''',
     '''                .Select(row => (Name: CompiledSessionProperties83.Text(row.Value, "name"),
                    Identity: CompiledSessionProperties83.Find(row.Value, "driver"))).ToArray()''')
edit("TrainzLabWindow.SurveyorDriverSchedule98.cs", '''            string? kuid = name.Length == 0 ? portraits.FirstOrDefault().Kuid : namedDrivers.FirstOrDefault(row => row.Name == name).Kuid;
            string? portrait = kuid is null ? portraits.FirstOrDefault(row => row.Name == name).Image
                : portraits.FirstOrDefault(row => row.Kuid == kuid).Image;''',
     '''            string? portrait;
            if (name.Length == 0) portrait = portraits.FirstOrDefault()?.Image;
            else if (namedDrivers.FirstOrDefault(row => row.Name == name).Identity is { } identity)
            {
                string key = CompiledSessionProperties83.Scalar(identity);
                int version = identity.ValueKind == JsonValueKind.Object && identity.TryGetProperty("version", out var revision) &&
                    revision.TryGetInt32(out int value) ? value : 0;
                portrait = (portraits.FirstOrDefault(row => row.BaseKey == key && row.Version == version) ??
                    portraits.FirstOrDefault(row => row.BaseKey == key && row.Source is null))?.Image;
            }
            else portrait = portraits.FirstOrDefault(row => row.Name == name)?.Image;''')
edit("TrainzLabWindow.SurveyorDriverSchedule98.cs", '''                portrait = portraits.FirstOrDefault().Image;''',
     '''                portrait = portraits.FirstOrDefault()?.Image;''')

edit("TrainzLabWindow.SurveyorDriverCommandRules98.cs", '''        using var catalogue = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(_options.AssetsDir,
            "catalog", "quickdrive_driver_assets.json")));
        var drivers = catalogue.RootElement.GetProperty("drivers").EnumerateArray().Select(asset =>
            (Name: asset.GetProperty("name").GetString()!, Key: asset.GetProperty("kuid").GetString()!,
                Version: asset.GetProperty("nativeVersion").GetInt32()))
            .OrderBy(item => item.Name, StringComparer.Ordinal).ToArray();''',
     '''        var drivers = TrainzLab.Assets.ClassicSourceGroundTextures98.DriverCharacter
            .ReadChoices(_options.AssetsDir, _options.StateDir).OrderBy(item => item.Name, StringComparer.Ordinal).ToArray();''')
edit("TrainzLabWindow.SurveyorDriverCommandRules98.cs", '''            string? current = driverGroup[DriverCommandRules98.SelectedAsset]?["kuid"]?.GetValue<string>();
            string label = drivers.FirstOrDefault(item => item.Key == current).Name ?? "click to select";''',
     '''            var selected = driverGroup[DriverCommandRules98.SelectedAsset];
            string? current = selected?["kuid"]?.GetValue<string>();
            int version = selected?["version"]?.GetValue<int>() ?? 0;
            int index = Array.FindIndex(drivers, item => item.BaseKey == current && item.Version == version);
            if (index < 0) index = Array.FindIndex(drivers, item => item.BaseKey == current && item.Source is null);
            string label = index >= 0 ? drivers[index].Name : "click to select";''')
edit("TrainzLabWindow.SurveyorDriverCommandRules98.cs", '''                            index => { driverGroup[DriverCommandRules98.SelectedAsset] =
                                DriverCommandRules98.WriteKuid(drivers[index].Key, drivers[index].Version); Describe(); },
                            Describe, Math.Max(0, Array.FindIndex(drivers, item => item.Key == current))))],''',
     '''                            choice => { driverGroup[DriverCommandRules98.SelectedAsset] =
                                DriverCommandRules98.WriteKuid(drivers[choice].BaseKey, drivers[choice].Version); Describe(); },
                            Describe, Math.Max(0, index)))],''')
edit("DriverCommandRules98.cs", '''    internal static string DriverAsset(JsonElement properties) =>
        properties.GetProperty(Driver).TryGetProperty(SelectedAsset, out var selected) ? DriverAssignment.Scalar(selected) : "";''',
     '''    internal static JsonElement? DriverAsset(JsonElement properties) =>
        properties.GetProperty(Driver).TryGetProperty(SelectedAsset, out var selected) ? selected : null;''')
edit("DriverCommandRules98.cs", '''        string asset = DriverCommandRules98.DriverAsset(request.Properties);
        var driver = DriversInProcess83.Drivers.FirstOrDefault(item => item.Kuid == asset);''',
     '''        if (DriverCommandRules98.DriverAsset(request.Properties) is not { } identity) return [];
        var owner = DriversInProcess83;
        string asset = owner.ResolveDriverAsset98(identity);
        var driver = owner.Drivers.FirstOrDefault(item => item.Kuid == asset);''')
edit("SourceAuthoredTrainFilter83.cs", '''            foreach(var row in catalog.RootElement.GetProperty("drivers").EnumerateArray())
                directDriverAssetNames83[row.GetProperty("kuid").GetString()!]=row.GetProperty("name").GetString()!;''',
     '''            foreach(var row in catalog.RootElement.GetProperty("drivers").EnumerateArray())
                directDriverAssetNames83[row.GetProperty("kuid").GetString()!]=row.GetProperty("name").GetString()!;
            foreach (var row in TrainzLab.Assets.ClassicSourceGroundTextures98.DriverCharacter.ReadLocal(ClassicHtmlStateDirectory98))
                directDriverAssetNames83.TryAdd(row.RuntimeKey, row.Name);''')
