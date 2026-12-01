"""Admit the legacy Highland coal hopper's exact wheels, coal load and animated doors."""

add("AssetLoader.HighlandLegacyCoalHopper98.cs")
edit("AssetLoader.HighlandWoodchipsGondola98.cs",
    '''ValidateHighlandWoodchipsBodyLod98''', '''ValidateHighlandTwoLevelFreightBody98''')
edit("AssetLoader.HighlandWoodchipsGondola98.cs",
    '''The Highland Woodchips gondola needs both authored body levels.''',
    '''The Highland freight model needs both authored body levels.''')
edit("AssetLoader.HighlandWoodchipsGondola98.cs",
    '''The Highland Woodchips body levels disagree on the source mount:''',
    '''The Highland freight body levels disagree on the source mount:''')

edit("AssetLoader.HighlandFreight98.cs",
    '''        foreach (var (content, digest) in HighlandFreightBodies98)
        {
            string key = FormattableString.Invariant($"-25:{content}");
            bool tanker = content == 52, woodchips = content == 30;
            bool gondola = woodchips || content == 64;
            string bodyRoot = gondola ? Path.Combine(mapDir, HighlandProfile4Session98.Bank, "roster-extension") : root;
            string folder = Path.Combine(bodyRoot, FormattableString.Invariant($"-25_{content}_127"));
            if ((tanker || gondola) && !Directory.Exists(folder)) continue;
            var resource = new SurveyorNativeKuid(content, unchecked((uint)-25));
            var (body, config, bodyBase) = LoadBank(folder, digest, key + ":127");''',
    '''        foreach (var (content, digest) in HighlandFreightBodies98.Append((60006u, HighlandLegacyCoalHopperGeometrySha98)))
        {
            bool tanker = content == 52, woodchips = content == 30, legacyCoal = content == 60006;
            bool gondola = woodchips || content == 64;
            string kuid = legacyCoal ? HighlandLegacyCoalHopperKuid98 : FormattableString.Invariant($"-25:{content}:127");
            string key = kuid[..kuid.LastIndexOf(':')];
            string bodyRoot = gondola || legacyCoal ? Path.Combine(mapDir, HighlandProfile4Session98.Bank, "roster-extension") : root;
            string folder = Path.Combine(bodyRoot, kuid.Replace(':', '_'));
            if ((tanker || gondola || legacyCoal) && !Directory.Exists(folder)) continue;
            var resource = new SurveyorNativeKuid(content, legacyCoal ? 44179u | (1u << 25) : unchecked((uint)-25));
            var (body, config, bodyBase) = LoadBank(folder, digest, kuid);''')
edit("AssetLoader.HighlandFreight98.cs",
    '''(!tanker && !gondola && field.Name is ("script" or "class"))''',
    '''(!tanker && !gondola && !legacyCoal && field.Name is ("script" or "class"))''')
edit("AssetLoader.HighlandFreight98.cs",
    '''            var selectedTruckRig = woodchipsTruck?.Rig ?? truckRig;''',
    '''            var legacyMotion = legacyCoal ? ReadHighlandLegacyCoalHopper98(mapDir, folder, body, config) : null;
            HighlandLegacyCoalTruck98? legacyTruck = null;
            if (legacyCoal)
            {
                var (bank, sourceConfig, meshBase) = LoadBank(Path.Combine(bodyRoot, "-1_100063_127"),
                    HighlandLegacyCoalTruckSha98, HighlandLegacyCoalTruckKuid98);
                legacyTruck = ReadHighlandLegacyCoalTruck98(bank, sourceConfig, part => MeshId(meshBase, part));
            }
            var selectedTruckRig = legacyTruck?.Rig ?? woodchipsTruck?.Rig ?? truckRig;''')
edit("AssetLoader.HighlandFreight98.cs",
    '''            if (woodchips) ValidateHighlandWoodchipsBodyLod98(bodyLevels);
            var level = woodchips ? bodyLevels[^1] : bodyLevels.Single();
            PreparedVehicleLod98[] lod = woodchips ? bodyLevels.Select(bodyLevel => new PreparedVehicleLod98(''',
    '''            bool authoredBodyLod = woodchips || legacyCoal;
            if (authoredBodyLod) ValidateHighlandTwoLevelFreightBody98(bodyLevels);
            var level = authoredBodyLod ? bodyLevels[^1] : bodyLevels.Single();
            PreparedVehicleLod98[] lod = authoredBodyLod ? bodyLevels.Select(bodyLevel => new PreparedVehicleLod98(''')
edit("AssetLoader.HighlandFreight98.cs",
    '''                var mount = ordinal == 0 ? frontMount : rearMount;
                Matrix4 rotation =''',
    '''                var mount = ordinal == 0 ? frontMount : rearMount;
                if (legacyTruck is not null)
                {
                    // Original content-only bogey reference has no reversal.
                    // Keep the exact ATCH basis independent of that flag.
                    var preview = VehicleBoneCatalogue.ToRenderMatrix(mount.Position, mount.Orientation);
                    foreach (var (id, terms) in legacyTruck.Parts)
                        Append(new ConsistPartData { MeshId = id, Name = $"bogey{ordinal}_{parts.Count - first}",
                            IsBogey = true, Offset = SleeperToGl98(mount.Position), PreviewMount98 = preview },
                            terms, ordinal, truckKey);
                    bogies.Add(new(ordinal, HighlandLegacyCoalTruckKuid98, null, 0, null,
                        Enumerable.Range(first, legacyTruck.Parts.Length).ToArray()));
                    continue;
                }
                Matrix4 rotation =''')
edit("AssetLoader.HighlandFreight98.cs",
    '''            var mounts = SleeperMounts98(level.GetProperty("mounts"));
            var frontMount =''',
    '''            var mounts = SleeperMounts98(level.GetProperty("mounts"));
            if (legacyCoal)
            {
                var sourceFrames = mounts.ToDictionary(mount => mount.Name, mount => SleeperToGl98(mount.Position), StringComparer.Ordinal);
                foreach (string attachment in new[] { "a.unload_left_pfx0", "a.unload_left_pfx1", "a.unload_right_pfx0", "a.unload_right_pfx1" })
                    if (!sourceFrames.ContainsKey(attachment))
                        throw new InvalidDataException("The original Highland coal hopper lost its unload mount: " + attachment);
                spec.PreparedBodyAttachments98 = sourceFrames;
            }
            var frontMount =''')
edit("AssetLoader.HighlandFreight98.cs",
    '''            var clips = new Dictionary<string, NativeKinAnimation> { [truckKey] = woodchipsTruck?.Clip ?? clip };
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
                    (woodchips ? HighlandWoodchipsPixelsSha98 : HighlandIllinoisHopperCoalPixelsSha98) +
                    HighlandProfile4Cargo98.TemplatesSha;
            }''',
    '''            var clips = new Dictionary<string, NativeKinAnimation>();
            if (legacyTruck is null) clips.Add(truckKey, woodchipsTruck?.Clip ?? clip);
            var slots = new List<VehicleMeshSlotCatalogue.Slot>();
            if (hopperMotion is not null)
                AppendSlot("load", hopperMotion.Load, hopperMotion.Rig, hopperMotion.Clip);
            if (legacyMotion is not null)
                foreach (var slot in legacyMotion.Slots)
                    AppendSlot(slot.Name, slot.Source, slot.Rig, slot.Clip);
            string additionalFingerprint = slots.Count == 0 ? "" : HighlandFreightCallbacks98.ReceiptSha +
                (woodchips ? HighlandWoodchipsPixelsSha98 : HighlandIllinoisHopperCoalPixelsSha98) +
                HighlandProfile4Cargo98.TemplatesSha;''')
edit("AssetLoader.HighlandFreight98.cs",
    '''            string fingerprint = PreparedLocalVehicleStore98.Hash(Encoding.ASCII.GetBytes(
                digest + (woodchips ? HighlandWoodchipsTruckSha98 : HighlandPrrBogieSha98) +
                HighlandWagonEngineSha98 + additionalFingerprint));
            var ground = woodchips ? selectedTruckParts.Select(part => newMeshes[part.id - meshes.Count].Name)
                .Distinct(StringComparer.Ordinal).ToDictionary(name => name, _ => Array.Empty<Vector3>(), StringComparer.Ordinal)
                : models.Count == 0 ? truckGround : new Dictionary<string, Vector3[]>();''',
    '''            string selectedTruckSha = legacyCoal ? HighlandLegacyCoalTruckSha98 :
                woodchips ? HighlandWoodchipsTruckSha98 : HighlandPrrBogieSha98;
            string fingerprint = PreparedLocalVehicleStore98.Hash(Encoding.ASCII.GetBytes(
                digest + selectedTruckSha + HighlandWagonEngineSha98 + additionalFingerprint));
            var ground = legacyCoal || woodchips ? parts.Where(part => part.IsBogey)
                .Select(part => newMeshes[part.MeshId - meshes.Count].Name)
                .Distinct(StringComparer.Ordinal).ToDictionary(name => name, _ => Array.Empty<Vector3>(), StringComparer.Ordinal)
                : models.Count == 0 ? truckGround : new Dictionary<string, Vector3[]>();''')
edit("AssetLoader.HighlandFreight98.cs",
    '''                MeshSlots = slots,
                PreparedProducts98 = hopperMotion?.Inventory,
            });

            void Append(ConsistPartData part, RailyardMaterialTerms terms, int ordinal, string model)''',
    '''                MeshSlots = slots.ToArray(),
                PreparedProducts98 = legacyMotion?.Inventory ?? hopperMotion?.Inventory,
            });

            void AppendSlot(string name, JsonElement source, VehicleAnimationCatalogue.Model rig, NativeKinAnimation animation)
            {
                string model = "highland:" + key + "/" + name;
                rigs.Add(model, rig);
                clips.Add(model, animation);
                int first = parts.Count;
                bool isLoad = name == "load";
                foreach (var part in source.GetProperty("parts").EnumerateArray())
                {
                    string parent = SleeperText98(part, "parent");
                    if (!rig.Bones.Any(bone => bone.Name == parent))
                        throw new InvalidDataException("The Highland freight slot lost its original rig parent: " + name);
                    var rest = part.GetProperty("restTrainz");
                    var translation = PreparedLocalVehicleStore98.Vector(rest.GetProperty("position"));
                    var rotation = rest.GetProperty("rotation").EnumerateArray().SelectMany(axis => axis.EnumerateArray())
                        .Select(PreparedLocalVehicleStore98.Number).ToArray();
                    var matrix = VehicleBoneCatalogue.ToRenderMatrix(translation, rotation);
                    var binding = new VehicleBoneBinding(parent, rig.Source, rig.Sha256, model, translation, rotation, matrix);
                    Append(new ConsistPartData { MeshId = MeshId(bodyBase, part), Name = name, BoneBinding = binding,
                        BoneMatrix = matrix }, Lights(part), -1, model, useParentBounds: isLoad);
                }
                slots.Add(new(name, model, model, Enumerable.Range(first, parts.Count - first).ToArray(),
                    true, 0f, Matrix4.Identity, isLoad ? ["load0"] : []));
            }

            void Append(ConsistPartData part, RailyardMaterialTerms terms, int ordinal, string model, bool useParentBounds = false)''')
edit("AssetLoader.HighlandFreight98.cs",
    '''                if (ordinal < 0 && model != bodyName) return;''',
    '''                if (useParentBounds) return;''')
