"""Give the exact private Northbay route a source-scoped industry loader."""

add("NativeIndustrySource83.Northbay98.cs")

edit("NativeIndustrySource83.cs",
    '''        internal IReadOnlyList<Track922> Tracks922 {get;init;}=[];''',
    '''        internal IReadOnlyList<Track922> Tracks922 {get;init;}=[];
        internal string? NorthbayScriptUnavailable98 {get;init;}''')

edit("NativeIndustrySource83.cs",
    '''        string mapId=Path.GetFileName(Path.TrimEndingDirectorySeparator(mapDirectory));
        byte[] catalogRaw=File.ReadAllBytes''',
    '''        string mapId=Path.GetFileName(Path.TrimEndingDirectorySeparator(mapDirectory));
        if (mapId == NorthbayFreeDrive98.MapId)
            return LoadNorthbay98(mapDirectory, portals);
        byte[] catalogRaw=File.ReadAllBytes''')

edit("GslHost.InProcessIndustryLoading83.cs",
    '''        foreach(var owner in source.Industries.Where(i=>loadingRuntimeClass922(i.ClassName)||
            rosworth&&i.ClassName=="PowerStation"||IndustryRuntime922.IsUsaCoalUnloader98(i)))''',
    '''        foreach(var owner in source.Industries.Where(i=>i.NorthbayScriptUnavailable98 is null &&
            (loadingRuntimeClass922(i.ClassName)||rosworth&&i.ClassName=="PowerStation"||IndustryRuntime922.IsUsaCoalUnloader98(i))))''')

edit("GslHost.InProcessIndustryLoading83.cs",
    '''            var props=command.Properties.ValueKind==JsonValueKind.Object?command.Properties.EnumerateObject().ToDictionary(p=>p.Name,p=>p.Value.Clone()):new Dictionary<string,JsonElement>();
            props["industryName"]''',
    '''            if (owner.NorthbayScriptUnavailable98 is { } reason)
                return new(InProcessDriverEffectState83.Failed, reason);
            var props=command.Properties.ValueKind==JsonValueKind.Object?command.Properties.EnumerateObject().ToDictionary(p=>p.Name,p=>p.Value.Clone()):new Dictionary<string,JsonElement>();
            props["industryName"]''')

edit("GslHost.InProcessIndustryCheckpoint83.cs",
    '''                !OwnsCargoCommand(driver,c)||!managers.TryGetValue(c.Manager,out var manager)||''',
    '''                !OwnsCargoCommand(driver,c)||!managers.TryGetValue(c.Manager,out var manager)||
                source.Industries.Any(industry=>industry.RecordOffset==c.Industry&&industry.NorthbayScriptUnavailable98 is not null)||''')

edit("NativeIndustryLoading83.cs",
    '''                car is null||car.NativeIdentity!=r.Vehicle||!profiles.TryGetValue(car.Spec.Traincar,out var profile)||profile!=r.Profile||!candidate.ContainsKey((r.Industry,r.QueueName)))''',
    '''                car is null||car.NativeIdentity!=r.Vehicle||!profiles.TryGetValue(car.Spec.Traincar,out var profile)||profile!=r.Profile||
                source.Industries.Any(industry=>industry.RecordOffset==r.Industry&&industry.NorthbayScriptUnavailable98 is not null)||
                !candidate.ContainsKey((r.Industry,r.QueueName)))''')
