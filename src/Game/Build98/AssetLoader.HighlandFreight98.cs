using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.TrainAuthoring;

namespace TrainzLab.Assets;

internal sealed record PreparedVehicleBumpPart98(int MeshId, ReadOnlyMemory<byte> Tangents, TextureImage Normal,
    Vector3 Ambient, Vector3 Diffuse, Vector3 Specular, Vector3 Emissive)
{
    internal TextureImage? PullmanParameters98 { get; init; }
}

public static partial class AssetLoader
{
    private const string HighlandPrrBogieSha98 = "e6bb7b2f6d444226456337be61984679c40af0a5a89ff4eb6f5e557d72712e5e";
    private const string HighlandPrrBogie98 = "46162:50005:12";

    private static readonly (uint Content, string Digest)[] HighlandFreightBodies98 =
    [
        (13, "774c32ba3e5ed44fc215d7d11c7245c206700ec1b4082055a7d76699a8ecbdc0"),
        (30, HighlandWoodchipsGeometrySha98),
        (33, "e0f958f702b349da257f6a2fd589341158e3b32ce2626abcdebf1f1ae5d5bb81"),
        (52, "2420183f4aade3e2d6e449bf79d730fb4349e9c011857775e136ff92f39b8ba2"),
        (64, HighlandIllinoisHopperGeometrySha98),
        (88, "65a5410af2a70a9b278bfa3512d75ae94090d4e5bea71b675d41e971707a9873"),
        (89, "cb36a23716563664a7632b923bff301018507491911ea1435bac1accd2b83f04"),
        (90, "65cc67e008f727d07829f7b2f00c6b70c5abaa9ea3375c5855b601ea3d91c53a"),
        (123, "29a41043c799e77255b0af0fdec879a7f7e100a28513333e42e12664e0ce0570"),
    ];

    internal static IReadOnlyList<PreparedLocalVehicle98> LoadHighlandFreight98(string mapDir,
        IReadOnlyList<PreparedLocalVehicle98> installed, List<MeshData> meshes, List<MaterialData> materials,
        Dictionary<string, TextureImage> textures)
    {
        string root = Path.Combine(mapDir, HighlandProfile4Session98.Bank, "roster");
        string truckRoot = Path.Combine(root, "46162_50005_12");
        if (Path.GetFileName(mapDir) != HighlandProfile4Placement98.Map || !Directory.Exists(truckRoot)) return installed;

        var newMeshes = new List<MeshData>();
        var newMaterials = new List<MaterialData>();
        var newTextures = new Dictionary<string, TextureImage>(StringComparer.Ordinal);
        var models = new List<PreparedLocalVehicle98>();
        var wagonEngine = TrainPhysicsCatalog.Engine("-1:42004201");
        if (wagonEngine is null || wagonEngine.Sha256 != HighlandWagonEngineSha98)
            throw new InvalidDataException("The Highland freight models require the exact original passive enginespec.");

        var (truck, truckConfig, truckBase) = LoadBank(truckRoot, HighlandPrrBogieSha98, HighlandPrrBogie98);
        uint truckPacked = 46162u | (12u << 25);
        if (truckConfig.ReadText("kind") != "bogey" || truckConfig.ReadKuid("kuid") != new SurveyorNativeKuid(50005, truckPacked))
            throw new InvalidDataException("The official Highland PRR replacement truck has changed.");
        var truckLevel = truck.GetProperty("slots").GetProperty("default").GetProperty("levels").EnumerateArray().Single();
        string clipSha = SleeperText98(truck, "animationSha256");
        var clip = NativeKinAnimation.Read(PreparedLocalVehicleStore98.Read(Path.Combine(truckRoot, "anim.kin"), 64 * 1024, clipSha), clipSha);
        var bones = PreparedElectricVehicle98.Bones(truck.GetProperty("bones"), clip);
        string truckSha = SleeperText98(truckLevel, "sha256"), truckName = SleeperText98(truckLevel, "source");
        var truckMounts = SleeperMounts98(truckLevel.GetProperty("mounts"));
        if (truckMounts.Any(frame => frame.Name.StartsWith("a.ground", StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("The pinned Highland PRR replacement gained an authored ground attachment.");
        var truckRig = new VehicleAnimationCatalogue.Model(truckName, truckSha, bones, truckMounts);
        float pitch = PreparedElectricVehicle98.Number(truckConfig, "animdist");
        if (pitch <= 0 || pitch != truck.GetProperty("animationDistanceM").GetSingle() || clip.FrameCount != truck.GetProperty("animationFrames").GetInt32() ||
            clip.FramesPerSecond != truck.GetProperty("animationFps").GetSingle())
            throw new InvalidDataException("The Highland PRR truck timing changed from its author config or KIN resource.");
        byte[] tangents = PreparedLocalVehicleStore98.Read(Path.Combine(truckRoot, "bump_tangents.bin"), 128 * 1024,
            SleeperText98(truck, "bumpTangentsSha256"));
        var bump = new List<PreparedVehicleBumpPart98>();
        var truckParts = truckLevel.GetProperty("parts").EnumerateArray().Select(part =>
        {
            int id = MeshId(truckBase, part);
            var terms = Lights(part);
            string parent = part.GetProperty("parent").GetString() ?? throw new InvalidDataException("Missing PRR truck bone owner.");
            var binding = part.GetProperty("restTrainz");
            var t = PreparedLocalVehicleStore98.Vector(binding.GetProperty("position"));
            var r = binding.GetProperty("rotation").EnumerateArray().SelectMany(row => row.EnumerateArray())
                .Select(PreparedLocalVehicleStore98.Number).ToArray();
            if (!bones.Any(b => b.Name == parent)) throw new InvalidDataException("Unknown Highland PRR truck bone.");
            var partMesh = newMeshes[id - meshes.Count];
            if (part.TryGetProperty("bumpTangents", out var tangent))
            {
                int offset = tangent.GetProperty("offset").GetInt32(), count = tangent.GetProperty("count").GetInt32();
                if (offset < 0 || count <= 0 || checked(count * MeshData.VertexStrideFloats) != partMesh.Vertices.Length ||
                    offset > tangents.Length - checked(count * 12))
                    throw new InvalidDataException("The Highland PRR truck tangent slice differs from its vertex bank.");
                var slice = tangents.AsMemory(offset, count * 12);
                foreach (float value in MemoryMarshal.Cast<byte, float>(slice.Span))
                    if (!float.IsFinite(value)) throw new InvalidDataException("Nonfinite Highland PRR tangent.");
                string normal = SleeperText98(truck.GetProperty("materials")[partMesh.MaterialId - materials.Count], "normalTexture");
                bump.Add(new(id, slice, newTextures.TryGetValue(normal, out var map) ? map : textures[normal],
                    terms.Ambient, terms.Diffuse, terms.Specular, terms.Emissive));
            }
            return (id, parent, t, r, terms);
        }).ToArray();
        if (bump.Count != 3 || bump.Sum(part => part.Tangents.Length) != tangents.Length)
            throw new InvalidDataException("Incomplete Highland PRR bump bank.");
        // Register the known empty source profile once for the shared mesh bank.
        var truckGround = truckParts.Select(part => newMeshes[part.id - meshes.Count].Name)
            .Distinct(StringComparer.Ordinal)
            .ToDictionary(name => name, _ => Array.Empty<Vector3>(), StringComparer.Ordinal);

        foreach (var (content, digest) in HighlandFreightBodies98.Append((60006u, HighlandLegacyCoalHopperGeometrySha98)))
        {
            bool tanker = content == 52, woodchips = content == 30, legacyCoal = content == 60006;
            bool gondola = woodchips || content == 64;
            string kuid = legacyCoal ? HighlandLegacyCoalHopperKuid98 : FormattableString.Invariant($"-25:{content}:127");
            string key = kuid[..kuid.LastIndexOf(':')];
            string bodyRoot = gondola || legacyCoal ? Path.Combine(mapDir, HighlandProfile4Session98.Bank, "roster-extension") : root;
            string folder = Path.Combine(bodyRoot, kuid.Replace(':', '_'));
            if ((tanker || gondola || legacyCoal) && !Directory.Exists(folder)) continue;
            var resource = new SurveyorNativeKuid(content, legacyCoal ? 44179u | (1u << 25) : unchecked((uint)-25));
            var (body, config, bodyBase) = LoadBank(folder, digest, kuid);
            if (tanker)
            {
                if (config.ReadText("script") != "GATX_oilco" || config.ReadText("class") != "GATX_oilco")
                    throw new InvalidDataException("The original GATX vehicle class differs.");
                byte[] script = PreparedLocalVehicleStore98.Read(Path.Combine(folder, "gatx_oilco.gs"), 4096,
                    "7a7e560b148d54988b88995da9501578ce8e2aa90213e4ec45c533cd47eea6ae");
                if (!script.AsSpan().SequenceEqual("include \"vehicle.gs\"\r\n\r\n\r\nclass GATX_oilco isclass Vehicle\r\n{\r\n\r\n};\r\n\r\n\r\n\r\n"u8))
                    throw new InvalidDataException("Unexpected behavior in the original GATX vehicle source.");
            }
            if (installed.Any(model => model.Template.Kuid == key) || config.ReadText("kind") != "traincar" || config.ReadKuid("kuid") != resource ||
                config.ReadKuid("enginespec") != new SurveyorNativeKuid(42004201, uint.MaxValue) || PreparedElectricVehicle98.Number(config, "engine") != 0 ||
                config.Fields.Any(field => (!tanker && !gondola && !legacyCoal && field.Name is ("script" or "class")) ||
                    field.Name is ("enginesound" or "hornsound")))
                throw new InvalidDataException("A Highland PRR freight body has an unexpected source owner: " + key);
            var hopperMotion = gondola ? ReadHighlandFreightLoad98(mapDir, folder, body, config, woodchips) : null;
            HighlandWoodchipsTruck98? woodchipsTruck = null;
            if (woodchips)
            {
                string woodchipsFolder = Path.Combine(bodyRoot, "60723_40000_1");
                var (bank, sourceConfig, meshBase) = LoadBank(woodchipsFolder, HighlandWoodchipsTruckSha98, HighlandWoodchipsTruckKuid98);
                woodchipsTruck = ReadHighlandWoodchipsTruck98(woodchipsFolder, bank, sourceConfig, part => MeshId(meshBase, part));
            }
            var legacyMotion = legacyCoal ? ReadHighlandLegacyCoalHopper98(mapDir, folder, body, config) : null;
            HighlandLegacyCoalTruck98? legacyTruck = null;
            if (legacyCoal)
            {
                var (bank, sourceConfig, meshBase) = LoadBank(Path.Combine(bodyRoot, "-1_100063_127"),
                    HighlandLegacyCoalTruckSha98, HighlandLegacyCoalTruckKuid98);
                legacyTruck = ReadHighlandLegacyCoalTruck98(bank, sourceConfig, part => MeshId(meshBase, part));
            }
            var selectedTruckRig = legacyTruck?.Rig ?? woodchipsTruck?.Rig ?? truckRig;
            var selectedTruckParts = woodchipsTruck?.Parts ?? truckParts;
            string name = SleeperText98(body, "name");
            float mass = PreparedElectricVehicle98.Number(config, "mass");
            if (mass <= 0) throw new InvalidDataException("A Highland freight body has invalid tare mass: " + key);
            var spec = new VehiclePhysicsSpec { Name = name, Traincar = key, EngineKuid = "-1:42004201", Engine = wagonEngine,
                MassKg = mass, Powered = false, Source = "prepared-highland-profile4",
                OriginalDccDisabledByte = NativeDccVehicleSpecification.DisabledFromEngineTag(0),
                OriginalRealEngineByte = (byte)(PreparedElectricVehicle98.Number(config, "real-engine", 1) != 0 ? 1 : 0),
                TunnelCameraOffset98 = NativeDriverTunnelCamera98.ReadOffset(config.Fields.FirstOrDefault(f => f.Name == "tunnelcamoffset")) };
            var bodyLevels = body.GetProperty("slots").GetProperty("body").EnumerateArray().ToArray();
            bool authoredBodyLod = woodchips || legacyCoal;
            if (authoredBodyLod) ValidateHighlandTwoLevelFreightBody98(bodyLevels);
            var level = authoredBodyLod ? bodyLevels[^1] : bodyLevels.Single();
            PreparedVehicleLod98[] lod = authoredBodyLod ? bodyLevels.Select(bodyLevel => new PreparedVehicleLod98(
                bodyLevel.GetProperty("threshold").GetSingle(), bodyLevel.GetProperty("parts").EnumerateArray()
                    .Select(part => MeshId(bodyBase, part)).ToArray())).ToArray() : [];
            var mounts = SleeperMounts98(level.GetProperty("mounts"));
            if (legacyCoal)
            {
                var sourceFrames = mounts.ToDictionary(mount => mount.Name, mount => SleeperToGl98(mount.Position), StringComparer.Ordinal);
                foreach (string attachment in new[] { "a.unload_left_pfx0", "a.unload_left_pfx1", "a.unload_right_pfx0", "a.unload_right_pfx1" })
                    if (!sourceFrames.ContainsKey(attachment))
                        throw new InvalidDataException("The original Highland coal hopper lost its unload mount: " + attachment);
                spec.PreparedBodyAttachments98 = sourceFrames;
            }
            var frontMount = mounts.Single(row => row.Name == "a.bog0");
            var rearMount = mounts.Single(row => row.Name == "a.bog1");
            Vector3 front = SleeperToGl98(frontMount.Position), rear = SleeperToGl98(rearMount.Position);
            float frontCoupler = -mounts.Single(row => row.Name == "a.limfront").Position.Y;
            float rearCoupler = mounts.Single(row => row.Name == "a.limback").Position.Y;
            if (frontCoupler <= 0 || rearCoupler <= 0) throw new InvalidDataException("Invalid Highland freight coupler frames.");
            string bodyName = "highland:" + key + "/body", truckKey = "highland:" + key + "/truck";
            var parts = new List<ConsistPartData>();
            var definitions = new List<VehicleAnimationCatalogue.Part>();
            var bogies = new List<VehicleAnimationCatalogue.Bogie>();
            var lighting = new Dictionary<int, RailyardMaterialTerms>();
            var min = new System.Numerics.Vector3(float.PositiveInfinity);
            var max = new System.Numerics.Vector3(float.NegativeInfinity);
            foreach (var part in level.GetProperty("parts").EnumerateArray())
            {
                if (part.GetProperty("parent").ValueKind != JsonValueKind.Null)
                    throw new InvalidDataException("An admitted Highland freight body acquired a bone owner.");
                Append(new ConsistPartData { MeshId = MeshId(bodyBase, part), Name = "body", OriginalContact0 = front,
                    OriginalContact1 = rear, OriginalCouplerFront = frontCoupler, OriginalCouplerRear = rearCoupler }, Lights(part), -1, bodyName);
            }
            for (int ordinal = 0; ordinal < 2; ordinal++)
            {
                int first = parts.Count;
                var mount = ordinal == 0 ? frontMount : rearMount;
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
                Matrix4 rotation = VehicleBoneCatalogue.ToRenderMatrix(Vector3.Zero, mount.Orientation);
                float yaw = MathHelper.RadiansToDegrees(MathF.Atan2(rotation.M31, rotation.M33));
                foreach (var (id, parent, t, r, terms) in selectedTruckParts)
                {
                    var local = new VehicleBoneBinding(parent, selectedTruckRig.Source, selectedTruckRig.Sha256,
                        truckKey, t, r, VehicleBoneCatalogue.ToRenderMatrix(t, r));
                    Append(new ConsistPartData { MeshId = id, Name = $"bogey{ordinal}_{parts.Count - first}", IsBogey = true,
                        Offset = SleeperToGl98(mount.Position), YawDeg = yaw, BoneBinding = local,
                        BoneMatrix = local.RenderRestMatrix }, terms, ordinal, truckKey);
                }
                bogies.Add(new(ordinal, woodchips ? HighlandWoodchipsTruckKuid98 : HighlandPrrBogie98, truckKey, 0,
                    woodchipsTruck?.Distance ?? pitch, Enumerable.Range(first, selectedTruckParts.Length).ToArray()));
            }
            var rigs = new Dictionary<string, VehicleAnimationCatalogue.Model>(StringComparer.Ordinal)
            {
                [bodyName] = new(SleeperText98(level, "member"), SleeperText98(level, "sha256"), [], mounts),
                [truckKey] = selectedTruckRig
            };
            var clips = new Dictionary<string, NativeKinAnimation>();
            if (legacyTruck is null) clips.Add(truckKey, woodchipsTruck?.Clip ?? clip);
            var slots = new List<VehicleMeshSlotCatalogue.Slot>();
            if (hopperMotion is not null)
                AppendSlot("load", hopperMotion.Load, hopperMotion.Rig, hopperMotion.Clip);
            if (legacyMotion is not null)
                foreach (var slot in legacyMotion.Slots)
                    AppendSlot(slot.Name, slot.Source, slot.Rig, slot.Clip);
            string additionalFingerprint = slots.Count == 0 ? "" : HighlandFreightCallbacks98.ReceiptSha +
                (woodchips ? HighlandWoodchipsPixelsSha98 : HighlandIllinoisHopperCoalPixelsSha98) +
                HighlandProfile4Cargo98.TemplatesSha;
            var spans = NativeProductionVehicleInputs.Spans(new TrainVehicle { Name = name, SourceParts = parts, Spec = spec, Length = 0, Reversed = false });
            var template = new QuickDriveVehicleTemplate(key, name, spec, parts, spans) { PreparedResource98 = resource };
            var shape = new NativeTrainCarShapeSpecification.Profile(key, min, max, (min + max) * .5f)
                { Provenance = "prepared-original-model-envelope" };
            string selectedTruckSha = legacyCoal ? HighlandLegacyCoalTruckSha98 :
                woodchips ? HighlandWoodchipsTruckSha98 : HighlandPrrBogieSha98;
            string fingerprint = PreparedLocalVehicleStore98.Hash(Encoding.ASCII.GetBytes(
                digest + selectedTruckSha + HighlandWagonEngineSha98 + additionalFingerprint));
            var ground = legacyCoal || woodchips ? parts.Where(part => part.IsBogey)
                .Select(part => newMeshes[part.MeshId - meshes.Count].Name)
                .Distinct(StringComparer.Ordinal).ToDictionary(name => name, _ => Array.Empty<Vector3>(), StringComparer.Ordinal)
                : models.Count == 0 ? truckGround : new Dictionary<string, Vector3[]>();
            models.Add(new(resource, fingerprint, template, null, new(key, definitions, bogies), rigs,
                clips, lod, lighting, shape, ground, "", "", "")
            {
                BumpParts98 = models.Count == 0 ? bump.ToArray() : [],
                MeshSlots = slots.ToArray(),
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

            void Append(ConsistPartData part, RailyardMaterialTerms terms, int ordinal, string model, bool useParentBounds = false)
            {
                var mesh = newMeshes[part.MeshId - meshes.Count];
                using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                hash.AppendData(MemoryMarshal.AsBytes(mesh.Vertices.AsSpan()));
                hash.AppendData(MemoryMarshal.AsBytes(mesh.Indices.AsSpan()));
                definitions.Add(new(parts.Count, part.MeshId, part.Name, part.IsBogey, ordinal, model,
                    part.BoneBinding?.Parent, Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant()));
                lighting[part.MeshId] = terms;
                parts.Add(part);
                // The authored load slot uses the parent's bounds. Its hidden
                // pose must not expand the physical car collision envelope.
                if (useParentBounds) return;
                var transform = part.BoneMatrix * Matrix4.CreateRotationY(MathHelper.DegreesToRadians(part.YawDeg)) * Matrix4.CreateTranslation(part.Offset);
                for (int at = 0; at < mesh.Vertices.Length; at += MeshData.VertexStrideFloats)
                {
                    Vector3 p = Vector3.TransformPosition(new(mesh.Vertices[at], mesh.Vertices[at + 1], mesh.Vertices[at + 2]), transform);
                    var sourcePoint = new System.Numerics.Vector3(p.X, -p.Z, p.Y);
                    min = System.Numerics.Vector3.Min(min, sourcePoint);
                    max = System.Numerics.Vector3.Max(max, sourcePoint);
                }
            }
        }

        meshes.AddRange(newMeshes);
        materials.AddRange(newMaterials);
        foreach (var (path, image) in newTextures) textures.Add(path, image);
        return [.. installed, .. models];

        int MeshId(int owner, JsonElement part)
        {
            int id = checked(owner + part.GetProperty("meshId").GetInt32());
            if (id < owner || (uint)(id - meshes.Count) >= (uint)newMeshes.Count ||
                newMeshes[id - meshes.Count].Name != SleeperText98(part, "mesh"))
                throw new InvalidDataException("The Highland freight mesh differs from its retained source ordinal.");
            return id;
        }

        (JsonElement Source, SurveyorNativeConfig Config, int MeshBase) LoadBank(string folder, string digest, string key)
        {
            using var doc = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(Path.Combine(folder, "geometry.json"), 256 * 1024, digest));
            var row = doc.RootElement;
            if (SleeperText98(row, "kuid") != key) throw new InvalidDataException("Unexpected Highland freight bank identity.");
            var config = new SurveyorNativeConfig(PreparedLocalVehicleStore98.Read(Path.Combine(folder, "config.chump"), 64 * 1024,
                SleeperText98(row, "configSha256")));
            _ = PreparedLocalVehicleStore98.Read(Path.Combine(folder, "meshes.bin"), 32 * 1024 * 1024, SleeperText98(row, "meshesSha256"));
            var (bankMeshes, _) = LoadCatalogMeshes(folder, "meshes.bin");
            var entries = row.GetProperty("materials");
            var basis = ParseMaterials(entries);
            var normals = entries.EnumerateArray().Where(material => material.TryGetProperty("normalTexture", out _))
                .Select(material => new MaterialData { Id = 0, Name = "Highland freight normal", Texture = SleeperText98(material, "normalTexture") });
            var needed = basis.Concat(PreparedGarrattVehicle98.ReflectionMaps(row)).Concat(normals).ToArray();
            if (needed.Any(material => !LocalTexturePath98(material.Texture)) ||
                bankMeshes.Any(mesh => (uint)mesh.MaterialId >= (uint)basis.Count || mesh.Vertices.Any(v => !float.IsFinite(v))))
                throw new InvalidDataException("Invalid Highland freight texture or mesh binding.");
            foreach (var (path, image) in LoadTextures(folder, needed.Where(material => !textures.ContainsKey(material.Texture!) &&
                !newTextures.ContainsKey(material.Texture!)).ToList(), "addons/"))
            {
                if (image.SourcePngSha256922 != Path.GetFileNameWithoutExtension(path))
                    throw new InvalidDataException("Highland freight texture differs from its source digest.");
                newTextures.Add(path, image);
            }
            int materialBase = materials.Count + newMaterials.Count, meshBase = meshes.Count + newMeshes.Count;
            foreach (var item in basis)
                newMaterials.Add(new MaterialData { Id = materialBase + item.Id, Texture = item.Texture, Name = item.Name,
                    BaseColor = item.BaseColor, DoubleSided = item.DoubleSided,
                    InstalledSceneryFinish98 = PreparedGarrattVehicle98.Finish(entries[item.Id], textures, newTextures) });
            foreach (var mesh in bankMeshes)
                newMeshes.Add(new MeshData { Name = mesh.Name, MaterialId = materialBase + mesh.MaterialId,
                    Vertices = mesh.Vertices, Indices = mesh.Indices, AabbMin = mesh.AabbMin, AabbMax = mesh.AabbMax });
            return (row.Clone(), config, meshBase);
        }
    }

    private static RailyardMaterialTerms Lights(JsonElement part)
    {
        var terms = part.GetProperty("railyard");
        Vector3 Read(string key) => PreparedLocalVehicleStore98.Vector(terms.GetProperty(key));
        return new(Read("ambient"), Read("diffuse"), Read("emissive"), Read("specular"),
            terms.GetProperty("shininess").GetSingle(), terms.GetProperty("opacity").GetSingle());
    }
}
