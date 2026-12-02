"""Publish portable native stock donors through their existing exact store."""

add("PortableNativeStock98.cs")

store = "LocalNativeStock98.cs"
edit(store,
     '''        try { return LoadStore(assets, state, root); }''',
     '''        try { return LoadStore(assets, root); }''')
edit(store,
     '''    private static IReadOnlyList<NativeTrainStockSource93> LoadStore(string assets, string state, string root)''',
     '''    private static IReadOnlyList<NativeTrainStockSource93> LoadStore(string assets, string root)''')
edit(store,
     '''        using var shapes = JsonDocument.Parse(File.ReadAllBytes(
            Path.Combine(assets, NativeTrainCarShapeSpecification.RelativePath)));''',
     '''        using var shapes = ReadShapes98(assets);''')
edit(store,
     '''                var source = Read(state, receipt);
                var selection = source.LocalSelection98!.Value;
                var key = selection.Resource;
                string model = FormattableString.Invariant($"{key.User}:{key.Content}");
                if (!profiles.TryGetProperty(model, out var shape) ||
                    !shape.TryGetProperty("nativeAssetId", out var identity) ||
                    identity.GetArrayLength() != 3 ||
                    unchecked((int)identity[0].GetInt64()) != key.User ||
                    identity[1].GetUInt32() != key.Content || identity[2].GetUInt32() != key.Version)
                    throw new InvalidDataException("Local vehicle requires its exact installed model revision.");
                new NativeTrainStockBroker93().Admit(source);''',
     '''                var source = Read(root, receipt);
                ValidateModel98(profiles, source);''')
edit(store,
     '''            var current = Read(state, Path.Combine(PlayerDataLayout98.StatePath(state, Store), ReceiptName(hash, selection.Train, selection.Ordinal)));''',
     '''            string root = PlayerDataLayout98.StatePath(state, Store);
            var current = Read(root, Path.Combine(root, ReceiptName(hash, selection.Train, selection.Ordinal)));''')
edit(store,
     '''    private static NativeTrainStockSource93 Read(string state, string receipt)''',
     '''    private static JsonDocument ReadShapes98(string assets) => JsonDocument.Parse(File.ReadAllBytes(
        Path.Combine(assets, NativeTrainCarShapeSpecification.RelativePath)));

    private static string ValidateModel98(JsonElement profiles, NativeTrainStockSource93 source)
    {
        var key = source.LocalSelection98!.Value.Resource;
        string model = FormattableString.Invariant($"{key.User}:{key.Content}");
        if (!profiles.TryGetProperty(model, out var shape) ||
            !shape.TryGetProperty("nativeAssetId", out var identity) ||
            identity.GetArrayLength() != 3 || unchecked((int)identity[0].GetInt64()) != key.User ||
            identity[1].GetUInt32() != key.Content || identity[2].GetUInt32() != key.Version)
            throw new InvalidDataException("Local vehicle requires its exact installed model revision.");
        new NativeTrainStockBroker93().Admit(source);
        return model;
    }

    internal static NativeTrainStockSource93 ReadPortable98(string assets, string receipt)
    {
        var source = Read(Path.GetDirectoryName(receipt)!, receipt);
        using var shapes = ReadShapes98(assets);
        string model = ValidateModel98(shapes.RootElement.GetProperty("profiles"), source);
        using var templates = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(assets, "catalog", "quickdrive_vehicle_templates.json")));
        if (!templates.RootElement.GetProperty("templates").EnumerateArray().Any(row =>
            row.GetProperty("kuid").GetString() == model && row.GetProperty("parts").GetArrayLength() > 0))
            throw new InvalidDataException("Install the exact vehicle model and its dependencies before importing its donor.");
        return source;
    }

    private static NativeTrainStockSource93 Read(string root, string receipt)''')
edit(store,
     '''        byte[] bytes = ReadBytes(PlayerDataLayout98.StatePath(state, member), 8 * 1024 * 1024);''',
     '''        byte[] bytes = ReadBytes(Path.Combine(root, "banks", hash + ".trc"), 8 * 1024 * 1024);''')

packages = "LocalKuidPackages98.cs"
edit(packages,
     '''            if (traincar is not null)
            {
                PublishPortableTraincar98(scratch, local, assets, traincar, startup);''',
     '''            if (rows is [{ Kind: "stockdonor" }])
            {
                PublishPortableStockDonor98(scratch, local, assets, rows[0]);
                return;
            }
            if (traincar is not null)
            {
                PublishPortableTraincar98(scratch, local, assets, traincar, startup);''')
edit(packages,
     '''            bool traincar = kind == "traincar";
            string leaf = FormattableString.Invariant($"{key.User}-{key.Content}-{key.Version}");
            string original = traincar ? "vehicles/" + leaf : PortableOriginalFolder98(key);
            string converted = traincar ? original : "converted/" + leaf;''',
     '''            bool traincar = kind == "traincar", stockDonor = kind == "stockdonor";
            string leaf = FormattableString.Invariant($"{key.User}-{key.Content}-{key.Version}");
            string original = stockDonor ? "stock" : traincar ? "vehicles/" + leaf : PortableOriginalFolder98(key);
            string converted = traincar || stockDonor ? original : "converted/" + leaf;''')
edit(packages,
     '''                kind is not ("scenery" or "track" or "groundtexture" or "traincar" or "consist") || traincar && rows.GetArrayLength() != 1)''',
     '''                kind is not ("scenery" or "track" or "groundtexture" or "traincar" or "consist" or "stockdonor") ||
                (traincar || stockDonor) && rows.GetArrayLength() != 1)''')
edit(packages,
     '''            var dependencies = references.EnumerateArray().Select(reference => PortableKey98(reference.GetString())).ToArray();''',
     '''            if (stockDonor && references.GetArrayLength() != 0)
                throw new InvalidDataException($"A portable stock donor uses its exact installed model KUID {key}.");
            var dependencies = references.EnumerateArray().Select(reference => PortableKey98(reference.GetString())).ToArray();''')
edit(packages,
     '''        var traincar = assets is [{ Kind: "traincar" }] ? assets[0] : null;
        var owned = assets.SelectMany''',
     '''        var traincar = assets is [{ Kind: "traincar" }] ? assets[0] : null;
        bool stockDonor = assets is [{ Kind: "stockdonor" }];
        var owned = assets.SelectMany''')
edit(packages,
     '''            if (traincar is not null)
                allowed = PortableTraincarMember98(name, traincar.Original, hash);
            else''',
     '''            if (traincar is not null)
                allowed = PortableTraincarMember98(name, traincar.Original, hash);
            else if (stockDonor)
                allowed = PortableStockDonorMember98(name, hash, size);
            else''')
edit(packages,
     '''        if (traincar is not null)
        {
            CheckPortableTraincarMembers98(exactNames, traincar.Original);
            return result;
        }
        foreach (var asset in assets)''',
     '''        if (traincar is not null)
        {
            CheckPortableTraincarMembers98(exactNames, traincar.Original);
            return result;
        }
        if (stockDonor)
        {
            CheckPortableStockDonorMembers98(exactNames);
            return result;
        }
        foreach (var asset in assets)''')
