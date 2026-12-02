"""Prepare config-only Classic consists through the shared portable receiver."""

add('ClassicSourceConsists98.cs')

edit('LocalKuidConsists98.cs', r'''        string hash = PreparedLocalVehicleStore98.Hash(raw);
        var config = new SurveyorNativeConfig(raw);
        if (name.Length is 0 or > 512 || config.ReadKuid("kuid") != key || config.ReadText("kind") != "consist" ||
            config.ReadText("username") != name || config.Fields.Any(field => field.Name is "script" or "class"))
            throw new InvalidDataException("The original consist identity or runtime owner differs.");
        var group = config.Fields.SingleOrDefault(field => field.Name == "consist-list" && field.Kind == 0)
            ?? throw new InvalidDataException("The original consist has no ordered car list.");
        var authored = ImportedContentInventory98.ConfigContainer(group).Fields;
        using var description''', r'''        var (authored, required) = DecodeLocalConsistSource98(raw, new SurveyorNativeConfig(raw));
        if (authored.Key != key || authored.Name != name)
            throw new InvalidDataException("The original consist identity or runtime owner differs.");
        using var description''')

edit('LocalKuidConsists98.cs', r'''            PreparedLocalVehicleStore98.Text(row, "sourceSha256") != hash ||
            entries.ValueKind != JsonValueKind.Array || entries.GetArrayLength() != authored.Count ||
            authored.Count is 0 or > 4096)
            throw new InvalidDataException("The prepared consist differs from its original configuration.");

        var required = dependencies.ToHashSet();
        var authoredRequirements = new HashSet<SurveyorNativeKuid>();''', r'''            PreparedLocalVehicleStore98.Text(row, "sourceSha256") != authored.SourceSha256 ||
            entries.ValueKind != JsonValueKind.Array || entries.GetArrayLength() != authored.Cars.Count)
            throw new InvalidDataException("The prepared consist differs from its original configuration.");

        for (int i = 0; i < authored.Cars.Count; i++)
        {
            var car = authored.Cars[i];
            var entry = entries[i];
            if (PortableKey98(PreparedLocalVehicleStore98.Text(entry, "kuid")) != car.Key ||
                entry.GetProperty("facing").ValueKind != (car.Facing ? JsonValueKind.True : JsonValueKind.False))
                throw new InvalidDataException($"The prepared consist car {i} differs from its exact authored KUID or direction.");
        }
        if (!required.SetEquals(dependencies))
            throw new InvalidDataException("The prepared consist dependency table differs from its original configuration.");
        return authored;
    }

    internal static (LocalPreparedConsist98 Consist, HashSet<SurveyorNativeKuid> Dependencies) DecodeLocalConsistSource98(
        byte[] raw, SurveyorNativeConfig config)
    {
        var key = config.ReadKuid("kuid");
        string name = config.ReadText("username");
        if (key.IsNullResource97f11 || name.Length is 0 or > 512 || config.ReadText("kind") != "consist" ||
            config.Fields.Any(field => field.Name is "script" or "class"))
            throw new InvalidDataException("The original consist identity or runtime owner differs.");
        var group = config.Fields.SingleOrDefault(field => field.Name == "consist-list" && field.Kind == 0)
            ?? throw new InvalidDataException("The original consist has no ordered car list.");
        var authored = ImportedContentInventory98.ConfigContainer(group).Fields;
        if (authored.Count is 0 or > 4096)
            throw new InvalidDataException("The original consist needs 1–4096 ordered car records.");

        var authoredRequirements = new HashSet<SurveyorNativeKuid>();''')

edit('LocalKuidConsists98.cs', r'''            var entry = entries[i];
            var declaredFacing = entry.GetProperty("facing").ValueKind;
            if (car.Fields.Count != 2 || facing is < 0 or > 1 || vehicle.IsNullResource97f11 || !required.Contains(vehicle) ||
                PortableKey98(PreparedLocalVehicleStore98.Text(entry, "kuid")) != vehicle ||
                declaredFacing != (facing == 1 ? JsonValueKind.True : JsonValueKind.False))
                throw new InvalidDataException($"The prepared consist car {i} differs from its exact authored KUID or direction.");''', r'''            if (car.Fields.Count != 2 || facing is < 0 or > 1 || vehicle.IsNullResource97f11)
                throw new InvalidDataException($"Consist car {i} needs an exact KUID and authored direction of 0 or 1.");''')

edit('LocalKuidConsists98.cs', r'''        if (!required.SetEquals(authoredRequirements))
            throw new InvalidDataException("The prepared consist dependency table differs from its original configuration.");
        return new(key, name, hash, Array.AsReadOnly(cars));''', r'''        return (new(key, name, PreparedLocalVehicleStore98.Hash(raw), Array.AsReadOnly(cars)), authoredRequirements);''')
