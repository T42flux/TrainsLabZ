"""Admit the exact Highland Woodchips gondola with its source truck and body LODs."""

add("AssetLoader.HighlandWoodchipsGondola98.cs")

edit("AssetLoader.HighlandIllinoisHopper98.cs",
    '''private sealed record HighlandIllinoisHopperMotion98''', '''private sealed record HighlandFreightLoadMotion98''')
edit("AssetLoader.HighlandIllinoisHopper98.cs",
    '''    private static HighlandIllinoisHopperMotion98 ReadHighlandIllinoisHopper98(string mapDirectory,
        string folder, JsonElement body, SurveyorNativeConfig config)
    {
        var references = body.GetProperty("references").GetProperty("kuid-table");
        if (SleeperText98(body, "kuid") != HighlandIllinoisHopperKuid98 ||''',
    '''    private static HighlandFreightLoadMotion98 ReadHighlandFreightLoad98(string mapDirectory,
        string folder, JsonElement body, SurveyorNativeConfig config, bool woodchips)
    {
        string kuid = woodchips ? "-25:30:127" : HighlandIllinoisHopperKuid98;
        string geometry = woodchips ? HighlandWoodchipsGeometrySha98 : HighlandIllinoisHopperGeometrySha98;
        string replacementTruck = woodchips ? HighlandWoodchipsTruckKuid98 : HighlandPrrBogie98;
        string commodity = woodchips ? "-3:10002" : "44179:60013";
        var (truckOwner, truckContent) = woodchips ? (60723, 40000) : (46162, 50005);
        int[] loadMeshes = woodchips ? [10] : [6, 7];
        var references = body.GetProperty("references").GetProperty("kuid-table");
        if (SleeperText98(body, "kuid") != kuid ||''')
edit("AssetLoader.HighlandIllinoisHopper98.cs",
    '''                key[0].GetInt32() == 46162 && key[1].GetInt32() == 50005 && key[2].GetInt32() == 0))
            throw new InvalidDataException("The Highland Illinois Central hopper script or authored truck reference differs.");''',
    '''                key[0].GetInt32() == truckOwner && key[1].GetInt32() == truckContent && key[2].GetInt32() == 0))
            throw new InvalidDataException("The Highland Gondola script or authored truck reference differs: " + kuid);''')
edit("AssetLoader.HighlandIllinoisHopper98.cs",
    '''        var receipt = extension.RootElement.GetProperty("bodies").GetProperty(HighlandIllinoisHopperKuid98);
        if (SleeperText98(receipt, "geometrySha256") != HighlandIllinoisHopperGeometrySha98 ||
            SleeperText98(receipt, "truck") != HighlandPrrBogie98)
            throw new InvalidDataException("The Highland Illinois Central hopper lost its exact body or official PRR replacement.");''',
    '''        var receipt = extension.RootElement.GetProperty("bodies").GetProperty(kuid);
        if (SleeperText98(receipt, "geometrySha256") != geometry ||
            SleeperText98(receipt, "truck") != replacementTruck)
            throw new InvalidDataException("The Highland Gondola lost its exact body or official truck replacement: " + kuid);''')
edit("AssetLoader.HighlandIllinoisHopper98.cs",
    '''        _ = HighlandFreightProductTextures98.Load(assets, "44179:60013");''',
    '''        _ = HighlandFreightProductTextures98.Load(assets, commodity);''')
edit("AssetLoader.HighlandIllinoisHopper98.cs",
    '''            !load.GetProperty("parts").EnumerateArray().Select(part => part.GetProperty("meshId").GetInt32()).SequenceEqual(new[] { 6, 7 }))
            throw new InvalidDataException("The Highland Illinois Central hopper's original load slot differs.");''',
    '''            !load.GetProperty("parts").EnumerateArray().Select(part => part.GetProperty("meshId").GetInt32()).SequenceEqual(loadMeshes))
            throw new InvalidDataException("The original Highland Gondola load slot differs: " + kuid);''')
edit("AssetLoader.HighlandIllinoisHopper98.cs",
    '''        if (capacity != 55750 || initial != capacity || SleeperText98(queue, "animated-mesh") != "load" ||
            SleeperText98(product, "kuid") != "44179:60013" || product.GetProperty("version").GetInt32() != 0)
            throw new InvalidDataException("The Highland Illinois Central hopper's original coal queue differs.");
        var inventory = new NativeProductInventory.Snapshot();
        inventory.Queues.Add(new() { Name = "load0", ProductKuid = "44179:60013", Capacity = capacity,
            Quantity = initial, MassPerUnit = coal.GetProperty("mass").GetSingle() });
        if (!inventory.Valid()) throw new InvalidDataException("Invalid original Highland Illinois Central coal inventory.");''',
    '''        if (capacity != (woodchips ? 60500u : 55750u) || initial != (woodchips ? 0u : capacity) ||
            SleeperText98(queue, "animated-mesh") != "load" || SleeperText98(product, "kuid") != commodity ||
            product.GetProperty("version").GetInt32() != (woodchips ? 127 : 0))
            throw new InvalidDataException("The original Highland Gondola product queue differs: " + kuid);
        var inventory = new NativeProductInventory.Snapshot();
        // Original Base.ja Woodchips config c90333ef... stores binary32 0x3ecccccd.
        inventory.Queues.Add(new() { Name = "load0", ProductKuid = commodity, Capacity = capacity,
            Quantity = initial, MassPerUnit = woodchips ? BitConverter.UInt32BitsToSingle(0x3ecccccd) : coal.GetProperty("mass").GetSingle() });
        if (!inventory.Valid()) throw new InvalidDataException("Invalid original Highland Gondola inventory: " + kuid);''')

edit("AssetLoader.HighlandFreight98.cs",
    '''        (13, "774c32ba3e5ed44fc215d7d11c7245c206700ec1b4082055a7d76699a8ecbdc0"),
        (33,''',
    '''        (13, "774c32ba3e5ed44fc215d7d11c7245c206700ec1b4082055a7d76699a8ecbdc0"),
        (30, HighlandWoodchipsGeometrySha98),
        (33,''')
edit("AssetLoader.HighlandFreight98.cs",
    '''            bool tanker = content == 52, illinoisHopper = content == 64;
            string bodyRoot = illinoisHopper ? Path.Combine(mapDir, HighlandProfile4Session98.Bank, "roster-extension") : root;
            string folder = Path.Combine(bodyRoot, FormattableString.Invariant($"-25_{content}_127"));
            if ((tanker || illinoisHopper) && !Directory.Exists(folder)) continue;''',
    '''            bool tanker = content == 52, woodchips = content == 30;
            bool gondola = woodchips || content == 64;
            string bodyRoot = gondola ? Path.Combine(mapDir, HighlandProfile4Session98.Bank, "roster-extension") : root;
            string folder = Path.Combine(bodyRoot, FormattableString.Invariant($"-25_{content}_127"));
            if ((tanker || gondola) && !Directory.Exists(folder)) continue;''')
edit("AssetLoader.HighlandFreight98.cs",
    '''(!tanker && !illinoisHopper && field.Name is ("script" or "class"))''',
    '''(!tanker && !gondola && field.Name is ("script" or "class"))''')
edit("AssetLoader.HighlandFreight98.cs",
    '''            var hopperMotion = illinoisHopper ? ReadHighlandIllinoisHopper98(mapDir, folder, body, config) : null;''',
    '''            var hopperMotion = gondola ? ReadHighlandFreightLoad98(mapDir, folder, body, config, woodchips) : null;
            HighlandWoodchipsTruck98? woodchipsTruck = null;
            if (woodchips)
            {
                string woodchipsFolder = Path.Combine(bodyRoot, "60723_40000_1");
                var (bank, sourceConfig, meshBase) = LoadBank(woodchipsFolder, HighlandWoodchipsTruckSha98, HighlandWoodchipsTruckKuid98);
                woodchipsTruck = ReadHighlandWoodchipsTruck98(woodchipsFolder, bank, sourceConfig, part => MeshId(meshBase, part));
            }
            var selectedTruckRig = woodchipsTruck?.Rig ?? truckRig;
            var selectedTruckParts = woodchipsTruck?.Parts ?? truckParts;''')
edit("AssetLoader.HighlandFreight98.cs",
    '''            var level = body.GetProperty("slots").GetProperty("body").EnumerateArray().Single();''',
    '''            var bodyLevels = body.GetProperty("slots").GetProperty("body").EnumerateArray().ToArray();
            if (woodchips) ValidateHighlandWoodchipsBodyLod98(bodyLevels);
            var level = woodchips ? bodyLevels[^1] : bodyLevels.Single();
            PreparedVehicleLod98[] lod = woodchips ? bodyLevels.Select(bodyLevel => new PreparedVehicleLod98(
                bodyLevel.GetProperty("threshold").GetSingle(), bodyLevel.GetProperty("parts").EnumerateArray()
                    .Select(part => MeshId(bodyBase, part)).ToArray())).ToArray() : [];''')
edit("AssetLoader.HighlandFreight98.cs",
    '''                foreach (var (id, parent, t, r, terms) in truckParts)
                {
                    var local = new VehicleBoneBinding(parent, truckName, truckSha, truckKey, t, r, VehicleBoneCatalogue.ToRenderMatrix(t, r));''',
    '''                foreach (var (id, parent, t, r, terms) in selectedTruckParts)
                {
                    var local = new VehicleBoneBinding(parent, selectedTruckRig.Source, selectedTruckRig.Sha256,
                        truckKey, t, r, VehicleBoneCatalogue.ToRenderMatrix(t, r));''')
edit("AssetLoader.HighlandFreight98.cs",
    '''                bogies.Add(new(ordinal, HighlandPrrBogie98, truckKey, 0, pitch, Enumerable.Range(first, truckParts.Length).ToArray()));''',
    '''                bogies.Add(new(ordinal, woodchips ? HighlandWoodchipsTruckKuid98 : HighlandPrrBogie98, truckKey, 0,
                    woodchipsTruck?.Distance ?? pitch, Enumerable.Range(first, selectedTruckParts.Length).ToArray()));''')
edit("AssetLoader.HighlandFreight98.cs",
    '''                [truckKey] = truckRig
            };
            var clips = new Dictionary<string, NativeKinAnimation> { [truckKey] = clip };''',
    '''                [truckKey] = selectedTruckRig
            };
            var clips = new Dictionary<string, NativeKinAnimation> { [truckKey] = woodchipsTruck?.Clip ?? clip };''')
edit("AssetLoader.HighlandFreight98.cs",
    '''                    HighlandIllinoisHopperCoalPixelsSha98 + HighlandProfile4Cargo98.TemplatesSha;''',
    '''                    (woodchips ? HighlandWoodchipsPixelsSha98 : HighlandIllinoisHopperCoalPixelsSha98) +
                    HighlandProfile4Cargo98.TemplatesSha;''')
edit("AssetLoader.HighlandFreight98.cs",
    '''                digest + HighlandPrrBogieSha98 + HighlandWagonEngineSha98 + additionalFingerprint));
            models.Add(new(resource, fingerprint, template, null, new(key, definitions, bogies), rigs,
                clips, [], lighting, shape, models.Count == 0 ? truckGround : new Dictionary<string, Vector3[]>(), "", "", "")''',
    '''                digest + (woodchips ? HighlandWoodchipsTruckSha98 : HighlandPrrBogieSha98) +
                HighlandWagonEngineSha98 + additionalFingerprint));
            var ground = woodchips ? selectedTruckParts.Select(part => newMeshes[part.id - meshes.Count].Name)
                .Distinct(StringComparer.Ordinal).ToDictionary(name => name, _ => Array.Empty<Vector3>(), StringComparer.Ordinal)
                : models.Count == 0 ? truckGround : new Dictionary<string, Vector3[]>();
            models.Add(new(resource, fingerprint, template, null, new(key, definitions, bogies), rigs,
                clips, lod, lighting, shape, ground, "", "", "")''')
