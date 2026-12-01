using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.TrainAuthoring;

namespace TrainzLab.Assets;

internal sealed record PreparedBogieLod98(int Anchor, int[] HighParts, PreparedVehicleLod98[] Levels,
    Vector3 Min, Vector3 Max);

public static partial class AssetLoader
{
    private const string HighlandBaggageKey98 = "58422:100083";
    private const string HighlandBaggageKuid98 = "58422:100083:1";
    private const string HighlandBaggageBodySha98 = "f1e34c4844e05669e415ee27a59e989e8316abcc53a22e9d80c9feeeaca860ae";
    private static readonly SurveyorNativeKuid HighlandBaggageResource98 = new(100083, 58422u | (1u << 25));

    internal static IReadOnlyList<PreparedLocalVehicle98> LoadHighlandBaggage98(string mapDir,
        IReadOnlyList<PreparedLocalVehicle98> installed, List<MeshData> meshes, List<MaterialData> materials,
        Dictionary<string, TextureImage> textures)
    {
        string root = Path.Combine(mapDir, HighlandProfile4Session98.Bank, "roster-extension");
        string bodyDir = Path.Combine(root, "58422_100083_1"), truckDir = Path.Combine(root, "58422_100068_5");
        if (Path.GetFileName(mapDir) != HighlandProfile4Placement98.Map || !Directory.Exists(bodyDir)) return installed;
        if (installed.Any(model => model.Template.Kuid == HighlandBaggageKey98))
            throw new InvalidDataException("A local model duplicates Steaming Chips' authored luggage car.");

        using var receipt = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(Path.Combine(root, "receipt.json"),
            64 * 1024, HighlandFreightCallbacks98.ReceiptSha));
        var owner = receipt.RootElement.GetProperty("bodies").GetProperty(HighlandBaggageKuid98);
        if (SleeperText98(owner, "geometrySha256") != HighlandBaggageBodySha98 ||
            SleeperText98(owner, "truck") != "58422:100068:5")
            throw new InvalidDataException("The baggage car needs its original prepared body and truck.");
        using var bodyDocument = JsonDocument.Parse(Member(bodyDir, "geometry.json", 256 * 1024, HighlandBaggageBodySha98));
        var body = bodyDocument.RootElement;
        var config = new SurveyorNativeConfig(Member(bodyDir, "config.chump", 64 * 1024, SleeperText98(body, "configSha256")));
        var engine = TrainPhysicsCatalog.Engine("-1:42004201");
        float mass = PreparedElectricVehicle98.Number(config, "mass");
        if (SleeperText98(body, "kuid") != HighlandBaggageKuid98 || config.ReadKuid("kuid") != HighlandBaggageResource98 ||
            config.ReadText("kind") != "traincar" || mass != 51868 || PreparedElectricVehicle98.Number(config, "engine") != 0 ||
            config.ReadKuid("enginespec") != new SurveyorNativeKuid(42004201, uint.MaxValue) ||
            engine is null || engine.Sha256 != HighlandWagonEngineSha98 ||
            !config.Fields.Single(field => field.Name == "bogeys").Value.AsSpan().SequenceEqual(
                Convert.FromHexString("2b000000023000001000000006626f676579000d36e4000ae48601000f000000097265766572736564000100000000")))
            throw new InvalidDataException("The original baggage car config, passive enginespec or bogey declaration differs.");

        var levels = body.GetProperty("slots").GetProperty("body").EnumerateArray().ToArray();
        var bodyFrames = SleeperMounts98(levels[^1].GetProperty("mounts"));
        if (!levels.Select(level => level.GetProperty("threshold").GetSingle()).SequenceEqual([.1f, .4f, 1f]) ||
            levels.Any(level => SleeperMounts98(level.GetProperty("mounts")).Any(frame =>
                !bodyFrames.Any(original => original.Name == frame.Name && original.Position == frame.Position &&
                    original.Orientation.SequenceEqual(frame.Orientation)))))
            throw new InvalidDataException("The baggage car lost one of its authored body levels or attachment frames.");
        _ = Member(bodyDir, "meshes.bin", 32 * 1024 * 1024, SleeperText98(body, "meshesSha256"));
        var (bodyMeshes, _) = LoadCatalogMeshes(bodyDir, "meshes.bin");
        byte[] bodyTangents = Member(bodyDir, "bump_tangents.bin", 4 * 1024 * 1024, SleeperText98(body, "bumpTangentsSha256"));
        var truck = LoadHighlandPullmanBogie98(truckDir);
        using var truckDocument = JsonDocument.Parse(Member(truckDir, "geometry.json", 64 * 1024, HighlandPullmanBogie98.ManifestSha));
        var bodyMaterials = body.GetProperty("materials");
        var truckMaterials = ParseMaterials(truckDocument.RootElement.GetProperty("materials"));
        var newTextures = new Dictionary<string, TextureImage>(StringComparer.Ordinal);
        var newMeshes = new List<MeshData>();
        var newMaterials = new List<MaterialData>();
        var bump = new List<PreparedVehicleBumpPart98>();
        var lights = new Dictionary<int, RailyardMaterialTerms>();
        var ground = new Dictionary<string, Vector3[]>(StringComparer.Ordinal);
        var bodyIds = new Dictionary<int, int>();
        int consumedTangents = 0;
        var bodyLod = new List<PreparedVehicleLod98>();
        foreach (var level in levels)
        {
            var ids = new List<int>();
            foreach (var part in level.GetProperty("parts").EnumerateArray())
            {
                int meshId = part.GetProperty("meshId").GetInt32();
                var source = bodyMeshes[meshId];
                var row = bodyMaterials[source.MaterialId];
                if (source.Name != SleeperText98(part, "mesh") || part.GetProperty("parent").ValueKind != JsonValueKind.Null)
                    throw new InvalidDataException("A baggage car body draw changed source owner.");
                string diffuse = SleeperText98(row, "texture");
                var terms = Lights(part);
                int id = PublishMesh(source, diffuse, row.GetProperty("baseColor"), row.GetProperty("doubleSided").GetBoolean(), bodyDir);
                ids.Add(id);
                bodyIds.Add(meshId, id);
                lights.Add(id, terms);
                if (!part.TryGetProperty("bumpTangents", out var tangent)) continue;
                int offset = tangent.GetProperty("offset").GetInt32(), count = tangent.GetProperty("count").GetInt32();
                if (offset != consumedTangents || source.Vertices.Length != checked(count * MeshData.VertexStrideFloats))
                    throw new InvalidDataException("The baggage car bump tangent bank lost its source vertex order.");
                var slice = bodyTangents.AsMemory(offset, checked(count * 12));
                consumedTangents += slice.Length;
                bump.Add(new(id, slice, Image(bodyDir, SleeperText98(row, "normalTexture")),
                    terms.Ambient, terms.Diffuse, terms.Specular, terms.Emissive));
            }
            bodyLod.Add(new(level.GetProperty("threshold").GetSingle(), ids.ToArray()));
        }
        if (consumedTangents != bodyTangents.Length || bodyIds.Count != bodyMeshes.Count)
            throw new InvalidDataException("Incomplete baggage car body and bump data.");

        var truckIds = new int[truck.Meshes.Count];
        foreach (var part in truck.Slots.Values.SelectMany(slot => slot).SelectMany(level => level.Parts))
        {
            var source = truck.Meshes[part.MeshId];
            var material = truckMaterials[source.MaterialId];
            var pbr = truck.Materials.GetProperty(FormattableString.Invariant($"{source.MaterialId}"));
            var maps = pbr.GetProperty("textures");
            string albedo = SleeperText98(maps, "txAlbedo");
            if (material.Texture != albedo) throw new InvalidDataException("The baggage truck albedo has a different source owner.");
            int id = PublishMesh(source, albedo, pbr.GetProperty("tint"), material.DoubleSided, truckDir);
            truckIds[part.MeshId] = id;
            ground.Add(source.Name, []);
            bump.Add(new PreparedVehicleBumpPart98(id, truck.Tangents.AsMemory(part.TangentByteOffset, checked(part.VertexCount * 12)),
                Image(truckDir, SleeperText98(maps, "txNormal")), Vector3.One, Vector3.One, Vector3.Zero, Vector3.Zero)
                { PullmanParameters98 = Image(truckDir, SleeperText98(maps, "txParameters")) });
        }

        const string truckModel = "highland:baggage/truck", bodyModel = "highland:baggage/body";
        string name = SleeperText98(body, "name");
        var spec = new VehiclePhysicsSpec { Name = name, Traincar = HighlandBaggageKey98,
            EngineKuid = "-1:42004201", Engine = engine, MassKg = mass, Powered = false, Source = "prepared-highland-profile4",
            OriginalDccDisabledByte = NativeDccVehicleSpecification.DisabledFromEngineTag(0),
            OriginalRealEngineByte = (byte)(PreparedElectricVehicle98.Number(config, "real-engine", 1) != 0 ? 1 : 0),
            TunnelCameraOffset98 = NativeDriverTunnelCamera98.ReadOffset(config.Fields.FirstOrDefault(f => f.Name == "tunnelcamoffset")) };
        var bag0 = Mount("a.bog0");
        var bag1 = Mount("a.bog1");
        float front = -Mount("a.limfront").Position.Y, rear = Mount("a.limback").Position.Y;
        var parts = new List<ConsistPartData>();
        var definitions = new List<VehicleAnimationCatalogue.Part>();
        var bogies = new List<VehicleAnimationCatalogue.Bogie>();
        var bogieLod = new List<PreparedBogieLod98>();
        var min = new System.Numerics.Vector3(float.PositiveInfinity);
        var max = new System.Numerics.Vector3(float.NegativeInfinity);
        foreach (int id in bodyLod[^1].Meshes)
            Append(new ConsistPartData { MeshId = id, Name = "body", OriginalCouplerFront = front, OriginalCouplerRear = rear,
                OriginalContact0 = SleeperToGl98(bag0.Position), OriginalContact1 = SleeperToGl98(bag1.Position) }, -1, bodyModel);
        for (int ordinal = 0; ordinal < 2; ordinal++)
        {
            var mount = ordinal == 0 ? bag0 : bag1;
            Vector3 offset = SleeperToGl98(mount.Position);
            var preview = VehicleBoneCatalogue.ToRenderMatrix(mount.Position, mount.Orientation);
            int first = parts.Count;
            var wheels = truck.Slots["default"];
            var frame = truck.Slots["frame"];
            var wheelParts = wheels[^1].Parts.Select(AddTruck).ToArray();
            var frameParts = frame[^1].Parts.Select(AddTruck).ToArray();
            int rigidAnchor = frameParts.Single();
            AddLevels(wheels, wheelParts);
            AddLevels(frame, frameParts);
            bogies.Add(truck.Bind(ordinal, truckModel, Enumerable.Range(first, parts.Count - first).ToArray()));

            int AddTruck(HighlandPullmanPart98 mesh)
            {
                VehicleBoneBinding? binding = null;
                Matrix4 boneMatrix = Matrix4.Identity;
                if (mesh.Bone is { } parent)
                {
                    var pose = truck.Clip.Frame(0, truck.Model.Bones.Select((bone, index) => (bone, index))
                        .Single(row => row.bone.Name == parent).index);
                    boneMatrix = NativeVehicleAnimationModel.RenderActiveKinMatrix98(pose);
                    binding = new(parent, truck.Model.Source, truck.Model.Sha256, truckModel, pose.Translation,
                        [1, 0, 0, 0, 1, 0, 0, 0, 1], boneMatrix);
                }
                int index = parts.Count;
                Append(new ConsistPartData { MeshId = truckIds[mesh.MeshId], Name = $"bogey{ordinal}_{index - first}",
                    IsBogey = true, Offset = offset, PreviewMount98 = preview, BoneBinding = binding, BoneMatrix = boneMatrix },
                    ordinal, truckModel);
                return index;
            }

            void AddLevels(HighlandPullmanLevel98[] sourceLevels, int[] high)
            {
                if (sourceLevels.SkipLast(1).SelectMany(level => level.Parts).Any(leaf => leaf.Bone is not null))
                    throw new InvalidDataException("A lower-detail baggage bogie gained an animated source owner.");
                var firstLevel = sourceLevels.First().Parts.Select(part => truck.Meshes[part.MeshId]).ToArray();
                Vector3 low = firstLevel.Select(mesh => mesh.AabbMin).Aggregate(Vector3.ComponentMin);
                Vector3 highBound = firstLevel.Select(mesh => mesh.AabbMax).Aggregate(Vector3.ComponentMax);
                bogieLod.Add(new(rigidAnchor, high, sourceLevels.Select(level => new PreparedVehicleLod98(level.Threshold,
                    level.Parts.Select(part => truckIds[part.MeshId]).ToArray())).ToArray(), low, highBound));
            }
        }
        var spans = NativeProductionVehicleInputs.Spans(new TrainVehicle { Name = name, SourceParts = parts,
            Spec = spec, Length = 0, Reversed = false });
        var template = new QuickDriveVehicleTemplate(HighlandBaggageKey98, name, spec, parts, spans)
            { PreparedResource98 = HighlandBaggageResource98 };
        var shape = new NativeTrainCarShapeSpecification.Profile(HighlandBaggageKey98, min, max, (min + max) * .5f)
            { Provenance = "prepared-original-model-envelope" };
        var rigs = new Dictionary<string, VehicleAnimationCatalogue.Model> {
            [bodyModel] = new(SleeperText98(levels[^1], "member"), SleeperText98(levels[^1], "sha256"), [], bodyFrames),
            [truckModel] = truck.Model };
        var clips = new Dictionary<string, NativeKinAnimation> { [truckModel] = truck.Clip };
        string fingerprint = PreparedLocalVehicleStore98.Hash(Encoding.ASCII.GetBytes(
            HighlandBaggageBodySha98 + HighlandPullmanBogie98.ManifestSha + HighlandWagonEngineSha98));
        var model = new PreparedLocalVehicle98(HighlandBaggageResource98, fingerprint, template, null,
            new(HighlandBaggageKey98, definitions, bogies), rigs, clips, bodyLod.ToArray(), lights, shape, ground, "", "", "")
            { BumpParts98 = bump.ToArray(), BogieLod98 = bogieLod.ToArray() };
        meshes.AddRange(newMeshes);
        materials.AddRange(newMaterials);
        foreach (var (path, image) in newTextures) textures.Add(path, image);
        return [.. installed, model];

        static byte[] Member(string directory, string file, int limit, string hash) =>
            PreparedLocalVehicleStore98.Read(Path.Combine(directory, file), limit, hash);

        VehicleAnimationCatalogue.Attachment Mount(string label) => bodyFrames.Single(frame => frame.Name == label);

        TextureImage Image(string directory, string path)
        {
            if (!LocalTexturePath98(path)) throw new InvalidDataException("Invalid original baggage car texture path.");
            if (textures.TryGetValue(path, out var image) || newTextures.TryGetValue(path, out image)) return image;
            image = LoadTextures(directory, [new MaterialData { Id = 0, Name = path, Texture = path }], "addons/")[path];
            if (image.SourcePngSha256922 != Path.GetFileNameWithoutExtension(path))
                throw new InvalidDataException("The original baggage car texture digest differs.");
            newTextures.Add(path, image);
            return image;
        }

        int PublishMesh(MeshData source, string albedo, JsonElement rgba, bool doubleSided, string directory)
        {
            _ = Image(directory, albedo);
            int materialId = materials.Count + newMaterials.Count;
            newMaterials.Add(new() { Id = materialId, Name = source.Name, Texture = albedo, DoubleSided = doubleSided,
                BaseColor = new(rgba[0].GetSingle(), rgba[1].GetSingle(), rgba[2].GetSingle(), rgba[3].GetSingle()) });
            int id = meshes.Count + newMeshes.Count;
            newMeshes.Add(new() { Name = source.Name, MaterialId = materialId, Vertices = source.Vertices,
                Indices = source.Indices, AabbMin = source.AabbMin, AabbMax = source.AabbMax });
            return id;
        }

        void Append(ConsistPartData part, int ordinal, string modelName)
        {
            var mesh = newMeshes[part.MeshId - meshes.Count];
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            hash.AppendData(MemoryMarshal.AsBytes(mesh.Vertices.AsSpan()));
            hash.AppendData(MemoryMarshal.AsBytes(mesh.Indices.AsSpan()));
            definitions.Add(new(parts.Count, part.MeshId, part.Name, part.IsBogey, ordinal, modelName,
                part.BoneBinding?.Parent, Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant()));
            parts.Add(part);
            for (int at = 0; at < mesh.Vertices.Length; at += MeshData.VertexStrideFloats)
            {
                var p = Vector3.TransformPosition(new(mesh.Vertices[at], mesh.Vertices[at + 1], mesh.Vertices[at + 2]),
                    part.BoneMatrix) + part.Offset;
                var sourcePoint = new System.Numerics.Vector3(p.X, -p.Z, p.Y);
                min = System.Numerics.Vector3.Min(min, sourcePoint);
                max = System.Numerics.Vector3.Max(max, sourcePoint);
            }
        }
    }
}
