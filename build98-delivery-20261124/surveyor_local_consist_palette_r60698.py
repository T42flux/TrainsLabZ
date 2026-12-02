"""Bind prepared local consists using the current native stock and model catalogue."""

add("SurveyorLocalConsistPalette98.cs")

edit('SurveyorEditorSession.Trains93.cs', r'''        if (!File.Exists(path)) return;
        var stock = _installedStockPalette98.GroupBy(Identity, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First().Key, StringComparer.Ordinal);
        foreach (var source in QuickDriveConsistCatalog.Load(path).Where(row => row.SurveyorOrder >= 0)
            .OrderBy(row => row.SurveyorOrder))
        {
            if (!source.Vehicles.All(vehicle => stock.ContainsKey(vehicle.Kuid))) continue;
            _installedConsists98.Add(source.Kuid, (source, source.Vehicles.Select(vehicle => stock[vehicle.Kuid]).ToArray()));
        }''',
    r'''        if (File.Exists(path))
        {
            var stock = _installedStockPalette98.GroupBy(Identity, StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.First().Key, StringComparer.Ordinal);
            foreach (var source in QuickDriveConsistCatalog.Load(path).Where(row => row.SurveyorOrder >= 0)
                .OrderBy(row => row.SurveyorOrder))
            {
                if (!source.Vehicles.All(vehicle => stock.ContainsKey(vehicle.Kuid))) continue;
                _installedConsists98.Add(source.Kuid, (source, source.Vehicles.Select(vehicle => stock[vehicle.Kuid]).ToArray()));
            }
        }
        var local = _actualScene18.Assets.LocalAddons98.Consists;
        if (local.Count == 0) return;
        var sources = _installedConsists98.Values.Select(row => row.Source.SourceSha256).ToHashSet(StringComparer.Ordinal);
        foreach (var bound in SurveyorLocalConsistPalette98.Bind(local.Values, _installedStockPalette98, actualModels))
            if (!sources.Contains(bound.Source.SourceSha256))
                _installedConsists98.TryAdd(bound.Source.Kuid, bound);''')
