"""Keep the existing authored industrial receivers when the shared route compiler updates unrelated ledger rows."""

edit("NativeIndustrySource83.Northbay98.cs", '''        foreach (var member in root.GetProperty("inputs").EnumerateObject())
            _ = PreparedLocalVehicleStore98.Read(Path.Combine(mapDirectory, member.Name), 64 * 1024 * 1024, member.Value.GetString());''', '''        RouteCatalogues98.EnsureRegistered(mapDirectory);
        bool shared = RouteCatalogues98.DeclaredFile(NorthbayFreeDrive98.MapId, "industryAttachments") is not null;
        foreach (var member in root.GetProperty("inputs").EnumerateObject())
        {
            if (shared && member.Name is ("source_scenery.json" or "external-map-names.json")) continue;
            _ = PreparedLocalVehicleStore98.Read(Path.Combine(mapDirectory, member.Name), 64 * 1024 * 1024, member.Value.GetString());
        }
        if (shared) CheckSharedNorthbayIndustryRows98(mapDirectory, root.GetProperty("records"));''')
edit("NativeIndustrySource83.Northbay98.cs", '''    private static (string Label,string Track)[]? NorthbayFixedDestinations98''', '''    private static void CheckSharedNorthbayIndustryRows98(string mapDirectory, JsonElement original)
    {
        var names = NativeMapNameSource.Load(mapDirectory);
        using var scene = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(Path.Combine(mapDirectory, "source_scenery.json"),
            64 * 1024 * 1024, names.SourceHashes["source_scenery.json"]));
        var actors = scene.RootElement.GetProperty("records").EnumerateArray()
            .Where(row => row.GetProperty("tag").GetString() == "DNIm")
            .ToDictionary(row => row.GetProperty("recordOffset").GetInt32());
        foreach (var expected in original.EnumerateArray())
        {
            int offset = expected.GetProperty("recordOffset").GetInt32();
            uint id = expected.GetProperty("recordId").GetUInt32();
            string? name = expected.GetProperty("name").GetString();
            if (!actors.TryGetValue(offset, out var actor) || actor.GetProperty("recordId").GetUInt32() != id ||
                actor.GetProperty("sourceKuid").GetString() != expected.GetProperty("wireKuid").GetString() ||
                actor.GetProperty("name").GetString() != name ||
                !actor.GetProperty("sourcePoseWords").EnumerateArray().Select(value => value.GetUInt32())
                    .SequenceEqual(expected.GetProperty("sourcePoseWords").EnumerateArray().Select(value => value.GetUInt32())) ||
                !names.TryActor("route:native:route:" + id, out var owner) || owner.Name != name)
                throw new InvalidDataException("The shared industry ledger differs from its authored actor at " + offset);
        }
    }

    private static (string Label,string Track)[]? NorthbayFixedDestinations98''')
