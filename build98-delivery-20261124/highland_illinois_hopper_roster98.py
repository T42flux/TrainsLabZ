"""Admit the exact loaded IC hopper with its shared PRR truck and authored load slot."""

add("AssetLoader.HighlandIllinoisHopper98.cs")

edit("AssetLoader.HighlandFreight98.cs",
    '''            var spans = NativeProductionVehicleInputs.Spans(new TrainVehicle { Name = name, SourceParts = parts, Spec = spec, Length = 0, Reversed = false });
            var template = new QuickDriveVehicleTemplate(key, name, spec, parts, spans) { PreparedResource98 = resource };
            var shape = new NativeTrainCarShapeSpecification.Profile(key, min, max, (min + max) * .5f)
                { Provenance = "prepared-original-model-envelope" };
            var rigs =''',
    '''            var rigs =''')
edit("AssetLoader.HighlandFreight98.cs",
    '''        (52, "2420183f4aade3e2d6e449bf79d730fb4349e9c011857775e136ff92f39b8ba2"),
        (88,''',
    '''        (52, "2420183f4aade3e2d6e449bf79d730fb4349e9c011857775e136ff92f39b8ba2"),
        (64, HighlandIllinoisHopperGeometrySha98),
        (88,''')
edit("AssetLoader.HighlandFreight98.cs",
    '''            string folder = Path.Combine(root, FormattableString.Invariant($"-25_{content}_127"));
            bool tanker = content == 52;
            if (tanker && !Directory.Exists(folder)) continue;''',
    '''            bool tanker = content == 52, illinoisHopper = content == 64;
            string bodyRoot = illinoisHopper ? Path.Combine(mapDir, HighlandProfile4Session98.Bank, "roster-extension") : root;
            string folder = Path.Combine(bodyRoot, FormattableString.Invariant($"-25_{content}_127"));
            if ((tanker || illinoisHopper) && !Directory.Exists(folder)) continue;''')
edit("AssetLoader.HighlandFreight98.cs",
    '''                config.Fields.Any(field => (!tanker && field.Name is ("script" or "class")) || field.Name is ("enginesound" or "hornsound")))''',
    '''                config.Fields.Any(field => (!tanker && !illinoisHopper && field.Name is ("script" or "class")) ||
                    field.Name is ("enginesound" or "hornsound")))''')
edit("AssetLoader.HighlandFreight98.cs",
    '''            string name = SleeperText98(body, "name");
            float mass = PreparedElectricVehicle98.Number(config, "mass");''',
    '''            var hopperMotion = illinoisHopper ? ReadHighlandIllinoisHopper98(mapDir, folder, body, config) : null;
            string name = SleeperText98(body, "name");
            float mass = PreparedElectricVehicle98.Number(config, "mass");''')
edit("AssetLoader.HighlandFreight98.cs",
    '''            string fingerprint = PreparedLocalVehicleStore98.Hash(Encoding.ASCII.GetBytes(digest + HighlandPrrBogieSha98 + HighlandWagonEngineSha98));
            models.Add(new(resource, fingerprint, template, null, new(key, definitions, bogies), rigs,
                new Dictionary<string, NativeKinAnimation> { [truckKey] = clip }, [], lighting, shape,
                models.Count == 0 ? truckGround : new Dictionary<string, Vector3[]>(), "", "", "")
                { BumpParts98 = models.Count == 0 ? bump.ToArray() : [] });''',
    '''            var clips = new Dictionary<string, NativeKinAnimation> { [truckKey] = clip };
            VehicleMeshSlotCatalogue.Slot[] slots = [];
            string additionalFingerprint = "";
            if (hopperMotion is not null)
            {
                string loadKey = "highland:" + key + "/load";
                rigs.Add(loadKey, hopperMotion.Rig);
                clips.Add(loadKey, hopperMotion.Clip);
                int first = parts.Count;
                foreach (var part in hopperMotion.Load.GetProperty("parts").EnumerateArray())
                {
                    string parent = SleeperText98(part, "parent");
                    if (!hopperMotion.Rig.Bones.Any(bone => bone.Name == parent))
                        throw new InvalidDataException("The Illinois Central hopper load lost its original rig parent.");
                    var rest = part.GetProperty("restTrainz");
                    var translation = PreparedLocalVehicleStore98.Vector(rest.GetProperty("position"));
                    var rotation = rest.GetProperty("rotation").EnumerateArray().SelectMany(axis => axis.EnumerateArray())
                        .Select(PreparedLocalVehicleStore98.Number).ToArray();
                    var matrix = VehicleBoneCatalogue.ToRenderMatrix(translation, rotation);
                    var binding = new VehicleBoneBinding(parent, hopperMotion.Rig.Source, hopperMotion.Rig.Sha256,
                        loadKey, translation, rotation, matrix);
                    Append(new ConsistPartData { MeshId = MeshId(bodyBase, part), Name = "load",
                        BoneBinding = binding, BoneMatrix = matrix }, Lights(part), -1, loadKey);
                }
                slots = [new("load", loadKey, loadKey, Enumerable.Range(first, parts.Count - first).ToArray(),
                    true, 0f, Matrix4.Identity, ["load0"])];
                additionalFingerprint = HighlandFreightCallbacks98.ReceiptSha +
                    HighlandIllinoisHopperCoalPixelsSha98 + HighlandProfile4Cargo98.TemplatesSha;
            }
            var spans = NativeProductionVehicleInputs.Spans(new TrainVehicle { Name = name, SourceParts = parts, Spec = spec, Length = 0, Reversed = false });
            var template = new QuickDriveVehicleTemplate(key, name, spec, parts, spans) { PreparedResource98 = resource };
            var shape = new NativeTrainCarShapeSpecification.Profile(key, min, max, (min + max) * .5f)
                { Provenance = "prepared-original-model-envelope" };
            string fingerprint = PreparedLocalVehicleStore98.Hash(Encoding.ASCII.GetBytes(
                digest + HighlandPrrBogieSha98 + HighlandWagonEngineSha98 + additionalFingerprint));
            models.Add(new(resource, fingerprint, template, null, new(key, definitions, bogies), rigs,
                clips, [], lighting, shape, models.Count == 0 ? truckGround : new Dictionary<string, Vector3[]>(), "", "", "")
            {
                BumpParts98 = models.Count == 0 ? bump.ToArray() : [],
                MeshSlots = slots,
                PreparedProducts98 = hopperMotion?.Inventory,
            });''')
edit("AssetLoader.HighlandFreight98.cs",
    '''                lighting[part.MeshId] = terms;
                parts.Add(part);
                var transform =''',
    '''                lighting[part.MeshId] = terms;
                parts.Add(part);
                // The authored load slot uses the parent's bounds. Its hidden
                // pose must not expand the physical car collision envelope.
                if (ordinal < 0 && model != bodyName) return;
                var transform =''')
