using System.Runtime.InteropServices;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.TrainAuthoring;

namespace TrainzLab.Assets;

public static partial class AssetLoader
{
    private const string HighlandSleeperKey98 = "58422:10107";
    private static readonly SurveyorNativeKuid HighlandSleeperResource98 = new(10107, 58422u | (5u << 25));
    private const string HighlandSleeperBodySha98 = "f73e3c6007742f7144765652bae5c29dcf641a70b862ba558af2dc97d495c263";
    private const string HighlandSleeperBogieSha98 = "5a008a36bd434d0f711ef5497fb69af02293c26db7666a0581a01057bdb9162f";
    private const string HighlandWagonEngineSha98 = "7e07fce33afb4465381faabd2f04097244b4485c1b7ebfead8d6d75104bfb923";

    private sealed record HighlandSleeperBank98(JsonElement Source, List<MeshData> Meshes, List<MaterialData> Materials,
        WorldMaterialFinish97f12?[] Finish);

    internal static IReadOnlyList<PreparedLocalVehicle98> LoadHighlandSleeper98(string mapDir,
        IReadOnlyList<PreparedLocalVehicle98> installed, List<MeshData> meshes, List<MaterialData> materials,
        Dictionary<string, TextureImage> textures)
    {
        string directory = Path.Combine(mapDir, HighlandProfile4Session98.Bank, "roster");
        string bodyRoot = Path.Combine(directory, "58422_10107_5");
        if (Path.GetFileName(mapDir) != HighlandProfile4Placement98.Map || !Directory.Exists(bodyRoot)) return installed;
        if (installed.Any(vehicle => vehicle.Template.Kuid == HighlandSleeperKey98))
            throw new InvalidDataException("A local model duplicates Steaming Chips' authored Pullman sleeper.");
        var newTextures = new Dictionary<string, TextureImage>(StringComparer.Ordinal);
        var body = LoadBank(bodyRoot, HighlandSleeperBodySha98, "58422:10107:5");
        var bogie = LoadBank(Path.Combine(directory, "58422_50114_0"), HighlandSleeperBogieSha98, "58422:50114:0");
        byte[] original = PreparedLocalVehicleStore98.Read(Path.Combine(bodyRoot, "config.chump"), 64 * 1024,
            SleeperText98(body.Source, "configSha256"));
        var config = new SurveyorNativeConfig(original);
        var engineKuid = new SurveyorNativeKuid(42004201, uint.MaxValue);
        var engine = TrainPhysicsCatalog.Engine("-1:42004201");
        if (config.ReadText("kind") != "traincar" || config.ReadKuid("kuid") != HighlandSleeperResource98 ||
            config.ReadKuid("enginespec") != engineKuid || engine is null || engine.Sha256 != HighlandWagonEngineSha98 ||
            PreparedElectricVehicle98.Number(config, "engine") != 0)
            throw new InvalidDataException("The Pullman sleeper requires its exact original unpowered config and enginespec.");
        string name = SleeperText98(body.Source, "name");
        float mass = PreparedElectricVehicle98.Number(config, "mass");
        if (mass <= 0) throw new InvalidDataException("The original Pullman sleeper has invalid mass.");
        var spec = new VehiclePhysicsSpec { Name = name, Traincar = HighlandSleeperKey98, EngineKuid = "-1:42004201",
            Engine = engine, MassKg = mass, Powered = false, Source = "prepared-highland-profile4",
            OriginalDccDisabledByte = NativeDccVehicleSpecification.DisabledFromEngineTag(0),
            OriginalRealEngineByte = (byte)(PreparedElectricVehicle98.Number(config, "real-engine", 1) != 0 ? 1 : 0),
            TunnelCameraOffset98 = NativeDriverTunnelCamera98.ReadOffset(config.Fields.FirstOrDefault(f => f.Name == "tunnelcamoffset")) };

        var bodyRows = body.Source.GetProperty("slots").GetProperty("body").EnumerateArray().ToArray();
        int bodyBase = meshes.Count, bogieBase = checked(bodyBase + body.Meshes.Count);
        var bodyLod = bodyRows.Select(level => new PreparedVehicleLod98(level.GetProperty("threshold").GetSingle(),
            level.GetProperty("parts").EnumerateArray().Select(part => bodyBase + VerifySleeperPart98(body, part)).ToArray())).ToArray();
        var high = bodyRows[^1];
        var truck = bogie.Source.GetProperty("slots").GetProperty("default").GetProperty("levels").EnumerateArray().Single();
        var bodyFrames = SleeperMounts98(high.GetProperty("mounts"));
        var truckFrames = SleeperMounts98(truck.GetProperty("mounts"));
        var truckGround = truckFrames.Where(frame => frame.Name.StartsWith("a.ground", StringComparison.OrdinalIgnoreCase))
            .Select(frame => frame.Position).ToArray();
        Vector3 frontContact = SleeperToGl98(Mount("a.bog0").Position), rearContact = SleeperToGl98(Mount("a.bog1").Position);
        float front = -Mount("a.limfront").Position.Y, rear = Mount("a.limback").Position.Y;
        var parts = new List<ConsistPartData>();
        var occurrences = new List<VehicleAnimationCatalogue.Part>();
        var bogies = new List<VehicleAnimationCatalogue.Bogie>();
        var lighting = new Dictionary<int, RailyardMaterialTerms>();
        var ground = new Dictionary<string, Vector3[]>(StringComparer.Ordinal);
        string bodyKey = "highland:sleeper/body", bogieKey = "highland:sleeper/bogie";
        var rigs = new Dictionary<string, VehicleAnimationCatalogue.Model>(StringComparer.Ordinal)
        {
            [bodyKey] = new(SleeperText98(high, "member"), SleeperText98(high, "sha256"), [], bodyFrames),
            [bogieKey] = new(SleeperText98(truck, "source"), SleeperText98(truck, "sha256"), [], truckFrames),
        };
        var min = new System.Numerics.Vector3(float.PositiveInfinity);
        var max = new System.Numerics.Vector3(float.NegativeInfinity);
        foreach (var part in high.GetProperty("parts").EnumerateArray())
        {
            int id = VerifySleeperPart98(body, part);
            Append(body.Meshes[id], part, new ConsistPartData { MeshId = bodyBase + id, Name = "body",
                OriginalContact0 = frontContact, OriginalContact1 = rearContact,
                OriginalCouplerFront = front, OriginalCouplerRear = rear }, -1, bodyKey);
        }
        // The numbered bogey table contains a single source entry. The same
        // authored source model is mounted at the two original ATCH positions.
        for (int ordinal = 0; ordinal < 2; ordinal++)
        {
            var indices = new List<int>();
            foreach (var part in truck.GetProperty("parts").EnumerateArray())
            {
                int id = VerifySleeperPart98(bogie, part);
                indices.Add(parts.Count);
                Append(bogie.Meshes[id], part, new ConsistPartData { MeshId = bogieBase + id,
                    Name = $"bogey{ordinal}_{indices.Count - 1}", IsBogey = true,
                    Offset = ordinal == 0 ? frontContact : rearContact }, ordinal, bogieKey);
                ground[bogie.Meshes[id].Name] = truckGround;
            }
            bogies.Add(new(ordinal, "58422:50114:0", null, 0, null, indices));
        }
        var spans = NativeProductionVehicleInputs.Spans(new TrainVehicle { Name = name, SourceParts = parts,
            Spec = spec, Length = 0, Reversed = false });
        var template = new QuickDriveVehicleTemplate(HighlandSleeperKey98, name, spec, parts, spans)
            { PreparedResource98 = HighlandSleeperResource98 };
        var shape = new NativeTrainCarShapeSpecification.Profile(HighlandSleeperKey98, min, max, (min + max) * .5f)
            { Provenance = "prepared-original-model-envelope" };
        string fingerprint = PreparedLocalVehicleStore98.Hash(System.Text.Encoding.ASCII.GetBytes(
            HighlandSleeperBodySha98 + HighlandSleeperBogieSha98 + HighlandWagonEngineSha98));
        var result = new PreparedLocalVehicle98(HighlandSleeperResource98, fingerprint, template,
            null, new(HighlandSleeperKey98, occurrences, bogies), rigs, new Dictionary<string, NativeKinAnimation>(),
            bodyLod, lighting, shape, ground, "CA", "", "");
        Publish(body); Publish(bogie);
        foreach (var (path, image) in newTextures) textures.Add(path, image);
        return [.. installed, result];

        HighlandSleeperBank98 LoadBank(string folder, string sha, string kuid)
        {
            using var document = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(Path.Combine(folder, "geometry.json"), 256 * 1024, sha));
            var source = document.RootElement;
            if (SleeperText98(source, "kuid") != kuid) throw new InvalidDataException("Foreign Highland Pullman geometry member.");
            _ = PreparedLocalVehicleStore98.Read(Path.Combine(folder, "meshes.bin"), 32 * 1024 * 1024, SleeperText98(source, "meshesSha256"));
            var (bankMeshes, _) = LoadCatalogMeshes(folder, "meshes.bin");
            var entries = source.GetProperty("materials");
            var basis = ParseMaterials(entries);
            var needed = basis.Concat(PreparedGarrattVehicle98.ReflectionMaps(source)).ToArray();
            if (needed.Any(material => !LocalTexturePath98(material.Texture)) ||
                bankMeshes.Any(mesh => (uint)mesh.MaterialId >= (uint)basis.Count || mesh.Vertices.Any(v => !float.IsFinite(v))))
                throw new InvalidDataException("Invalid Highland Pullman texture or mesh binding.");
            var images = LoadTextures(folder, needed.Where(material => !textures.ContainsKey(material.Texture!) &&
                !newTextures.ContainsKey(material.Texture!)).ToList(), "addons/");
            foreach (var (path, image) in images)
            {
                if (image.SourcePngSha256922 != Path.GetFileNameWithoutExtension(path))
                    throw new InvalidDataException("Highland Pullman texture differs from its source digest.");
                newTextures.Add(path, image);
            }
            var finish = entries.EnumerateArray().Select(material => PreparedGarrattVehicle98.Finish(material, textures, newTextures)).ToArray();
            return new(source.Clone(), bankMeshes, basis, finish);
        }

        void Publish(HighlandSleeperBank98 bank)
        {
            int materialBase = materials.Count;
            foreach (var item in bank.Materials)
                materials.Add(new MaterialData { Id = materials.Count, Texture = item.Texture, Name = item.Name,
                    BaseColor = item.BaseColor, DoubleSided = item.DoubleSided, InstalledSceneryFinish98 = bank.Finish[item.Id] });
            foreach (var mesh in bank.Meshes)
                meshes.Add(new MeshData { Name = mesh.Name, MaterialId = materialBase + mesh.MaterialId,
                    Vertices = mesh.Vertices, Indices = mesh.Indices, AabbMin = mesh.AabbMin, AabbMax = mesh.AabbMax });
        }

        VehicleAnimationCatalogue.Attachment Mount(string key) => bodyFrames.Single(frame => frame.Name == key);

        void Append(MeshData mesh, JsonElement source, ConsistPartData part, int ordinal, string model)
        {
            var terms = source.GetProperty("railyard");
            Vector3 Term(string key) => PreparedLocalVehicleStore98.Vector(terms.GetProperty(key));
            lighting[part.MeshId] = new(Term("ambient"), Term("diffuse"), Term("emissive"), Term("specular"),
                terms.GetProperty("shininess").GetSingle(), terms.GetProperty("opacity").GetSingle());
            using var hash = System.Security.Cryptography.IncrementalHash.CreateHash(System.Security.Cryptography.HashAlgorithmName.SHA256);
            hash.AppendData(MemoryMarshal.AsBytes(mesh.Vertices.AsSpan()));
            hash.AppendData(MemoryMarshal.AsBytes(mesh.Indices.AsSpan()));
            occurrences.Add(new(parts.Count, part.MeshId, part.Name, part.IsBogey, ordinal, model, null,
                Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant()));
            parts.Add(part);
            for (int at = 0; at < mesh.Vertices.Length; at += MeshData.VertexStrideFloats)
            {
                Vector3 p = new Vector3(mesh.Vertices[at], mesh.Vertices[at + 1], mesh.Vertices[at + 2]) + part.Offset;
                var sourcePoint = new System.Numerics.Vector3(p.X, -p.Z, p.Y);
                min = System.Numerics.Vector3.Min(min, sourcePoint);
                max = System.Numerics.Vector3.Max(max, sourcePoint);
            }
        }
    }

    private static int VerifySleeperPart98(HighlandSleeperBank98 bank, JsonElement part)
    {
        int id = part.GetProperty("meshId").GetInt32();
        if ((uint)id >= (uint)bank.Meshes.Count || bank.Meshes[id].Name != SleeperText98(part, "mesh") ||
            part.GetProperty("parent").ValueKind != JsonValueKind.Null)
            throw new InvalidDataException("Highland Pullman sleeper mesh changed from the source geometry.");
        return id;
    }

    private static VehicleAnimationCatalogue.Attachment[] SleeperMounts98(JsonElement source) =>
        source.EnumerateObject().Select(mount => new VehicleAnimationCatalogue.Attachment(mount.Name,
            PreparedLocalVehicleStore98.Vector(mount.Value.GetProperty("position")),
            mount.Value.GetProperty("orientation").EnumerateArray().Select(PreparedLocalVehicleStore98.Number).ToArray())).ToArray();

    private static string SleeperText98(JsonElement owner, string key) => PreparedLocalVehicleStore98.Text(owner, key);
    private static Vector3 SleeperToGl98(Vector3 point) => new(point.X, point.Z, -point.Y);
}
