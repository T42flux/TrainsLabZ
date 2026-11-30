using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.TrainAuthoring;

namespace TrainzLab.Assets;

public static partial class AssetLoader
{
    internal const string HighlandC41DonorSha98 = "e0c2b22ed4db94975b60a1e72215757351ab326ee4a8a2ae92c12fbf601aa92d";
    private sealed record HighlandC41Bank98(JsonElement Row, int MeshBase, int Count);

    internal static IReadOnlyList<PreparedLocalVehicle98> LoadHighlandC4198(string mapDir, string assetsDir, CabCatalogueSet? cabs,
        IReadOnlyList<PreparedLocalVehicle98> installed, List<MeshData> meshList, List<MaterialData> materialList,
        Dictionary<string, TextureImage> textureList)
    {
        string session = Path.Combine(mapDir, HighlandProfile4Session98.Bank);
        string root = Path.Combine(session, "c41");
        if (Path.GetFileName(mapDir) != HighlandProfile4Placement98.Map || !Directory.Exists(root)) return installed;
        using var document = JsonDocument.Parse(Read(root, "donors.json", 512 * 1024, HighlandC41DonorSha98));
        var donor = document.RootElement;
        using var tenderBones = JsonDocument.Parse(Read(root, "tender-motion.json", 16 * 1024,
            "5ae20a941604a4c52788b7e34aba3a47199602bcbd1265cd86e37ab4ae1b3160"));
        var meshes = new List<MeshData>();
        var materials = new List<MaterialData>();
        var textures = new Dictionary<string, TextureImage>(StringComparer.Ordinal);
        var locomotive = Bank("locomotive");
        using var originalGround = JsonDocument.Parse(Read(root, "bogie-ground.json", 16 * 1024,
            "a7b3a3f4886ca9b950dee2ce04a2276e166407538c76b5bf121b83be18f3d9b4"));
        var groundSource = originalGround.RootElement;
        if (groundSource.GetProperty("schema").GetString() != "trainzlab-highland-c41-bogie-ground/1" ||
            Text(groundSource, "geometrySha256") != Text(donor.GetProperty("geometry"), "locomotive"))
            throw new InvalidDataException("The C-41 ground attachments belong to another original geometry bank.");
        var tender = Bank("tender");
        var truck = Bank("tender-truck");
        var body = Config("body");
        var tenderConfig = Config("tender");
        var engine = HighlandC41Physics98.Load(Source("engine", "config.chump", 64 * 1024));
        var passive = TrainPhysicsCatalog.Engine("-1:42004201");
        if (passive is null || passive.Sha256 != HighlandWagonEngineSha98 || body.ReadKuid("enginespec") != new SurveyorNativeKuid(51009, 43955) ||
            tenderConfig.ReadKuid("enginespec") != new SurveyorNativeKuid(42004201, uint.MaxValue))
            throw new InvalidDataException("The original C-41 and tender enginespec owners changed.");
        var cab = cabs?.CatalogueFor("523:55901") ?? throw new InvalidDataException("The original C-41 cab is absent.");
        var cabRecord = donor.GetProperty("cab");
        _ = Read(assetsDir, "catalog/cab/523_55901/cab_manifest.json", 1024 * 1024, Text(cabRecord, "manifestSha256"));
        var audio = PreparedHighlandC41Audio98.Read(root, donor.GetProperty("audio"));
        using var products = JsonDocument.Parse(Read(session, HighlandProfile4Cargo98.TemplatesFile, 16 * 1024, HighlandProfile4Cargo98.TemplatesSha));
        var inventory = new NativeProductInventory.Snapshot();
        var productRows = products.RootElement.GetProperty("originalProducts");
        var queueRows = donor.GetProperty("tenderQueues");
        foreach (var (name, key) in new[] { ("load-coal", "44179:60013:10"), ("load-water", "-3:10004:127") })
        {
            var row = queueRows.GetProperty(name);
            string kuid = key[..key.LastIndexOf(':')];
            if (Text(row.GetProperty("product-kuid"), "kuid") != kuid)
                throw new InvalidDataException("Changed C-41 tender product family.");
            inventory.Queues.Add(new() { Name = name, ProductKuid = kuid, Capacity = row.GetProperty("size")[0].GetUInt32(),
                Quantity = row.GetProperty("initial-count")[0].GetUInt32(), MassPerUnit = productRows.GetProperty(key).GetProperty("mass").GetSingle() });
        }
        if (!inventory.Valid()) throw new InvalidDataException("The authored C-41 tender queues are invalid.");
        var engineModel = Vehicle(locomotive, body, engine, true);
        var tenderModel = Vehicle(tender, tenderConfig, passive, false);
        if (installed.Any(model => model.Template.Kuid == engineModel.Template.Kuid || model.Template.Kuid == tenderModel.Template.Kuid))
            throw new InvalidDataException("An installed model conflicts with the exact Highland starting pair.");
        meshList.AddRange(meshes);
        materialList.AddRange(materials);
        foreach (var (name, texture) in textures) textureList.Add(name, texture);
        return [.. installed, engineModel, tenderModel];

        PreparedLocalVehicle98 Vehicle(HighlandC41Bank98 bank, SurveyorNativeConfig config, EngineData physics, bool powered)
        {
            var resource = new SurveyorNativeKuid(powered ? 10150u : 10151u, 43955u | (powered ? 5u << 25 : 0));
            string key = powered ? "43955:10150" : "43955:10151";
            if (config.ReadText("kind") != "traincar" || config.ReadKuid("kuid") != resource ||
                PreparedElectricVehicle98.Number(config, "engine", 0) != (powered ? 1 : 0))
                throw new InvalidDataException("Unexpected C-41 traincar source config.");
            string name = config.ReadText("username");
            var spec = new VehiclePhysicsSpec { Name = name, Traincar = key, EngineKuid = physics.Kuid, Engine = physics,
                MassKg = PreparedElectricVehicle98.Number(config, "mass"), Powered = powered, Source = "prepared-highland-profile4",
                OriginalDccDisabledByte = NativeDccVehicleSpecification.DisabledFromEngineTag(powered ? 1 : 0),
                OriginalRealEngineByte = (byte)(PreparedElectricVehicle98.Number(config, "real-engine", 1) == 0 ? 0 : 1),
                TunnelCameraOffset98 = NativeDriverTunnelCamera98.ReadOffset(config.Fields.FirstOrDefault(field => field.Name == "tunnelcamoffset")) };
            var levels = (powered ? bank.Row.GetProperty("bodyLevels") : bank.Row.GetProperty("slots").GetProperty("body")).EnumerateArray().ToArray();
            var high = levels[^1];
            string defaultPath = Text(high, powered ? "source" : "member");
            var mounts = SleeperMounts98(powered ? bank.Row.GetProperty("attachments") : high.GetProperty("mounts")).ToList();
            if (powered) mounts.AddRange(SleeperMounts98(donor.GetProperty("runtimeMounts").GetProperty(defaultPath)));
            var attachments = mounts.ToDictionary(row => row.Name, StringComparer.Ordinal);
            spec.PreparedBodyAttachments98 = mounts.ToDictionary(row => row.Name, row => SleeperToGl98(row.Position), StringComparer.Ordinal);
            Vector3 front = SleeperToGl98(attachments["a.bog0"].Position), rear = SleeperToGl98(attachments["a.bog1"].Position);
            float limfront = -attachments["a.limfront"].Position.Y, limback = attachments["a.limback"].Position.Y;
            string bodyKey = "highland:" + key + "/body";
            var skeletons = new Dictionary<string, VehicleAnimationCatalogue.Model>(StringComparer.Ordinal)
                { [bodyKey] = new(defaultPath, Text(high, "sha256"), [], mounts) };
            var clips = new Dictionary<string, NativeKinAnimation>(StringComparer.Ordinal);
            var parts = new List<ConsistPartData>();
            var definitions = new List<VehicleAnimationCatalogue.Part>();
            var bogies = new List<VehicleAnimationCatalogue.Bogie>();
            var slots = new List<VehicleMeshSlotCatalogue.Slot>();
            var terms = new Dictionary<int, RailyardMaterialTerms>();
            var ground = new Dictionary<string, Vector3[]>(StringComparer.Ordinal);
            var min = new System.Numerics.Vector3(float.PositiveInfinity);
            var max = new System.Numerics.Vector3(float.NegativeInfinity);
            foreach (var part in high.GetProperty("parts").EnumerateArray())
                Add(part, "body", bodyKey, -1, Matrix4.Identity, new ConsistPartData { Name = "body", MeshId = PartId(bank, part),
                    OriginalContact0 = front, OriginalContact1 = rear, OriginalCouplerFront = limfront, OriginalCouplerRear = limback });

            if (powered)
            {
                foreach (var row in bank.Row.GetProperty("bogies").EnumerateArray())
                {
                    int ordinal = row.GetProperty("slot").GetInt32();
                    var drive = donor.GetProperty("wheelDrives")[ordinal];
                    byte direct = drive.GetProperty("directDrive").GetByte();
                    var clip = row.TryGetProperty("animation", out var clipRow)
                        ? NativeKinAnimation.Read(Read(Path.Combine(root, "locomotive"), Text(clipRow, "file"), 128 * 1024, Text(clipRow, "sha256"))) : null;
                    var bones = clip is null ? Array.Empty<VehicleAnimationCatalogue.Bone>() : PreparedElectricVehicle98.Bones(clipRow.GetProperty("bones"), clip);
                    float? period = clip is null ? null : drive.GetProperty("animationDistance").GetSingle();
                    var source = groundSource.GetProperty("slots").GetProperty(ordinal.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    if (Text(source, "kuid") != Text(row, "kuid") || Text(source, "geometrySha256") != Text(row, "sha256"))
                        throw new InvalidDataException("The C-41 ground attachments differ from the actual bogie hull.");
                    AddTruck(bank, row, ordinal, Text(row, "kuid"), clip, bones, period, direct,
                        SleeperMounts98(source.GetProperty("frames")));
                }
            }
            else
            {
                var truckRow = truck.Row.GetProperty("slots").GetProperty("default").GetProperty("levels").EnumerateArray().Single();
                var clip = NativeKinAnimation.Read(Read(Path.Combine(root, "tender-truck"), "anim.kin", 128 * 1024, Text(truck.Row, "animationSha256")));
                var bones = PreparedElectricVehicle98.Bones(truck.Row.GetProperty("bones"), clip);
                var wheelFrames = SleeperMounts98(truckRow.GetProperty("mounts")).Where(row => row.Name.StartsWith("a.ground", StringComparison.Ordinal)).ToArray();
                for (int ordinal = 0; ordinal < 2; ordinal++)
                    AddTruck(truck, truckRow, ordinal, "43955:50050:0", clip, bones, truck.Row.GetProperty("animationDistanceM").GetSingle(), 0, wheelFrames);
                foreach (string slot in new[] { "load", "waterhatch" })
                {
                    var row = bank.Row.GetProperty("slots").GetProperty(slot);
                    var clipRow = row.GetProperty("clip");
                    var motion = tenderBones.RootElement.GetProperty(slot);
                    string model = "highland:" + key + "/" + slot;
                    var animation = NativeKinAnimation.Read(Read(Path.Combine(root, "tender"), Text(clipRow, "file"), 128 * 1024, Text(clipRow, "sha256")));
                    var bonesForSlot = PreparedElectricVehicle98.Bones(motion.GetProperty("bones"), animation);
                    if (Text(motion, "sha256") != Text(row, "sha256")) throw new InvalidDataException("Tender slot model and skeleton differ.");
                    skeletons.Add(model, new(Text(row, "member"), Text(row, "sha256"), bonesForSlot, []));
                    clips.Add(model, animation);
                    var attachment = Matrix4.Identity;
                    if (slot == "waterhatch")
                    {
                        var mount = attachments["a.hatch"];
                        attachment = VehicleBoneCatalogue.ToRenderMatrix(mount.Position, mount.Orientation);
                    }
                    int first = parts.Count;
                    foreach (var part in row.GetProperty("parts").EnumerateArray())
                        Add(part, slot, model, -1, attachment, new ConsistPartData { Name = slot, MeshId = PartId(bank, part) });
                    slots.Add(new(slot, model, model, Enumerable.Range(first, parts.Count - first).ToArray(), true, 0,
                        attachment, slot == "load" ? ["load-coal"] : []));
                }
            }

            var spans = NativeProductionVehicleInputs.Spans(new TrainVehicle { Name = name, SourceParts = parts, Spec = spec, Length = 0, Reversed = false });
            var template = new QuickDriveVehicleTemplate(key, name, spec, parts, spans) { PreparedResource98 = resource };
            var shape = new NativeTrainCarShapeSpecification.Profile(key, min, max, (min + max) * .5f) { Provenance = "prepared-original-model-envelope" };
            var lod = levels.Select(level => new PreparedVehicleLod98(level.GetProperty("threshold").GetSingle(),
                level.GetProperty("parts").EnumerateArray().Select(part => PartId(bank, part)).ToArray())).ToArray();
            return new(resource, HighlandC41DonorSha98, template, null, new(key, definitions, bogies), skeletons, clips,
                lod, terms, shape, ground, "", "", "")
            {
                MeshSlots = slots.ToArray(), Interior = powered ? cab : null, HighlandC41Audio98 = powered ? audio : null,
                PreparedProducts98 = powered ? null : inventory,
                RenderAttachment = powered ? new(key, cab.AssetKuid, mounts.ToDictionary(row => row.Name,
                    row => new VehicleRenderAttachments.Frame(row.Position, row.Orientation), StringComparer.Ordinal)) : null
            };

            void AddTruck(HighlandC41Bank98 source, JsonElement row, int ordinal, string kuid, NativeKinAnimation? clip,
                IReadOnlyList<VehicleAnimationCatalogue.Bone> bones, float? period, byte drive, VehicleAnimationCatalogue.Attachment[] wheelFrames)
            {
                string model = "highland:" + key + "/bogey/" + ordinal;
                skeletons.Add(model, new(Text(row, "source"), Text(row, "sha256"), bones, wheelFrames));
                if (clip is not null) clips.Add(model, clip);
                var frame = attachments["a.bog" + ordinal];
                Matrix4 mount = VehicleBoneCatalogue.ToRenderMatrix(frame.Position, frame.Orientation);
                int first = parts.Count;
                // An empty original attachment set is still a known profile.
                var points = wheelFrames.Select(attachment => attachment.Position).ToArray();
                foreach (var part in row.GetProperty("parts").EnumerateArray())
                {
                    string partName = $"bogey{ordinal}_{parts.Count - first}";
                    int id = PartId(source, part);
                    Add(part, partName, model, ordinal, mount,
                        new ConsistPartData { Name = partName, MeshId = id, IsBogey = true, Offset = SleeperToGl98(frame.Position), PreviewMount98 = mount });
                    string meshName = meshes[id - meshList.Count].Name;
                    if (!ground.TryAdd(meshName, points) && !ground[meshName].SequenceEqual(points))
                        throw new InvalidDataException("Shared C-41 bogie geometry carries differing original ground profiles.");
                }
                bogies.Add(new(ordinal, kuid, clip is null ? null : model, drive, period, Enumerable.Range(first, parts.Count - first).ToArray()));
            }

            void Add(JsonElement row, string name, string model, int bogie, Matrix4 mount, ConsistPartData part)
            {
                int id = part.MeshId;
                var rig = skeletons[model];
                if (row.GetProperty("parent").GetString() is { } parent)
                {
                    if (!rig.Bones.Any(bone => bone.Name == parent)) throw new InvalidDataException("C-41 part lost its original bone.");
                    var pose = row.GetProperty("restTrainz");
                    var position = PreparedLocalVehicleStore98.Vector(pose.GetProperty("position"));
                    var rotation = pose.GetProperty("rotation").EnumerateArray().SelectMany(axis => axis.EnumerateArray()).Select(axis => axis.GetSingle()).ToArray();
                    var rest = VehicleBoneCatalogue.ToRenderMatrix(position, rotation);
                    part.BoneBinding = new(parent, rig.Source, rig.Sha256, model, position, rotation, rest);
                    part.BoneMatrix = rest;
                }
                var mesh = meshes[id - meshList.Count];
                using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                hash.AppendData(MemoryMarshal.AsBytes(mesh.Vertices.AsSpan()));
                hash.AppendData(MemoryMarshal.AsBytes(mesh.Indices.AsSpan()));
                definitions.Add(new(parts.Count, id, name, part.IsBogey, bogie, model, part.BoneBinding?.Parent,
                    Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant()));
                terms[id] = Lights(row);
                parts.Add(part);
                Matrix4 transform = part.BoneMatrix * mount;
                for (int at = 0; at < mesh.Vertices.Length; at += MeshData.VertexStrideFloats)
                {
                    Vector3 p = Vector3.TransformPosition(new(mesh.Vertices[at], mesh.Vertices[at + 1], mesh.Vertices[at + 2]), transform);
                    var native = new System.Numerics.Vector3(p.X, -p.Z, p.Y);
                    min = System.Numerics.Vector3.Min(min, native);
                    max = System.Numerics.Vector3.Max(max, native);
                }
            }
        }

        int PartId(HighlandC41Bank98 bank, JsonElement row)
        {
            int index = row.GetProperty("meshId").GetInt32();
            if ((uint)index >= (uint)bank.Count || meshes[bank.MeshBase + index - meshList.Count].Name != Text(row, "mesh"))
                throw new InvalidDataException("The C-41 mesh ordinal differs from its authored source.");
            return bank.MeshBase + index;
        }

        HighlandC41Bank98 Bank(string name)
        {
            string path = Path.Combine(root, name);
            using var doc = JsonDocument.Parse(Read(path, "geometry.json", 512 * 1024, Text(donor.GetProperty("geometry"), name)));
            var source = doc.RootElement;
            _ = Read(path, "meshes.bin", 16 * 1024 * 1024, Text(source, "meshesSha256"));
            var (local, _) = LoadCatalogMeshes(path, "meshes.bin");
            var entries = source.GetProperty("materials");
            var basis = ParseMaterials(entries);
            var maps = basis.Concat(PreparedGarrattVehicle98.ReflectionMaps(source)).ToArray();
            if (maps.Any(material => !LocalTexturePath98(material.Texture)) || local.Any(mesh => (uint)mesh.MaterialId >= (uint)basis.Count))
                throw new InvalidDataException("Invalid C-41 material or mesh source.");
            foreach (var (key, image) in LoadTextures(path, maps.Where(material => !textureList.ContainsKey(material.Texture!) &&
                !textures.ContainsKey(material.Texture!)).ToList(), "addons/"))
            {
                if (image.SourcePngSha256922 != Path.GetFileNameWithoutExtension(key)) throw new InvalidDataException("Changed C-41 texture bytes.");
                textures.Add(key, image);
            }
            int materialBase = materialList.Count + materials.Count, meshBase = meshList.Count + meshes.Count;
            foreach (var material in basis)
                materials.Add(new MaterialData { Id = materialBase + material.Id, Name = material.Name, BaseColor = material.BaseColor,
                    DoubleSided = material.DoubleSided, Texture = material.Texture,
                    InstalledSceneryFinish98 = PreparedGarrattVehicle98.Finish(entries[material.Id], textureList, textures) });
            foreach (var mesh in local)
                meshes.Add(new MeshData { Name = mesh.Name, MaterialId = materialBase + mesh.MaterialId, Vertices = mesh.Vertices,
                    Indices = mesh.Indices, AabbMin = mesh.AabbMin, AabbMax = mesh.AabbMax });
            return new(source.Clone(), meshBase, local.Count);
        }

        SurveyorNativeConfig Config(string name) => new(Source(name, "config.chump", 64 * 1024));
        byte[] Source(string name, string file, int limit) => Read(Path.Combine(root, "original", name), file, limit,
            Text(donor.GetProperty("sources").GetProperty(name).GetProperty("members").GetProperty(file), "sha256"));
        static byte[] Read(string path, string file, int limit, string sha) => PreparedLocalVehicleStore98.Read(Path.Combine(path, file), limit, sha);
        static string Text(JsonElement row, string key) => PreparedLocalVehicleStore98.Text(row, key);
    }
}
