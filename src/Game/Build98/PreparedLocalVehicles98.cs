using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.TrainAuthoring;

namespace TrainzLab.Assets;

internal sealed record PreparedVehicleLod98(float Threshold, int[] Meshes);
internal sealed record PreparedAttachmentLod98(float Cutoff, int[] Meshes);

internal sealed record PreparedLocalVehicle98(
    SurveyorNativeKuid Resource, string ManifestSha256, QuickDriveVehicleTemplate Template, NativeTrainStockSource93? Donor,
    VehicleAnimationCatalogue.Vehicle Animation, IReadOnlyDictionary<string, VehicleAnimationCatalogue.Model> Skeletons,
    IReadOnlyDictionary<string, NativeKinAnimation> Clips, PreparedVehicleLod98[] Lod,
    IReadOnlyDictionary<int, RailyardMaterialTerms> Lighting, NativeTrainCarShapeSpecification.Profile Shape,
    IReadOnlyDictionary<string, Vector3[]> GroundAttachments,
    string Origin, string Company, string Description)
{
    internal VehicleMeshSlotCatalogue.Slot[] MeshSlots { get; init; } = [];
    internal PreparedAttachmentLod98? AttachmentLod98 { get; init; }
    internal PreparedBogieLod98[] BogieLod98 { get; init; } = [];
    internal PreparedVehicleBumpPart98[] BumpParts98 { get; init; } = [];
    internal CabCatalogue? Interior { get; init; }
    internal VehicleRenderAttachments.Vehicle? RenderAttachment { get; init; }
    internal PreparedElectricAudio98? ElectricAudio { get; init; }
    internal PreparedVehicleNumbers98? AlphaNumbers98 { get; init; }
    internal PreparedDieselAudio98? DieselAudio { get; init; }
    internal PreparedHornAudio98? HornAudio { get; init; }
    internal PreparedGarrattAudio98? GarrattAudio { get; init; }
    internal PreparedHighlandC41Audio98? HighlandC41Audio98 { get; init; }
    internal NativeProductInventory.Snapshot? PreparedProducts98 { get; init; }
    internal IReadOnlyDictionary<string,uint>? FreshInstanceCargo98 { get; init; }
    internal string? InitialCargoText98 => FreshInstanceCargo98 is { Count: > 0 } cargo
        ? "Initial cargo on placement includes " + string.Join(", ", cargo.Select(queue =>
            $"{queue.Value} {(queue.Value == 1 ? "unit" : "units")} in {queue.Key}"))
        : null;
    internal CabControlSources.Interior? GarrattCabSource98 { get; init; }
    internal (CabControlSources.Interior Source, string Digest)? ClassicSteamCab98 { get; init; }
    internal (CabControlSources.Interior Source, string Digest)? ClassicElectricCab98 { get; init; }
    internal (CabControlSources.Interior Source, string Digest)? PreparedCabControls98 =>
        ClassicSteamCab98 ?? ClassicElectricCab98;
    internal PreparedClassicCabAudio98? ClassicElectricCabAudio98 { get; init; }
    internal PreparedClassicCabAudio98? ClassicSteamCabAudio98 { get; init; }
    internal GarrattCabNamedSound98? GarrattCabSounds98 { get; init; }
    internal PreparedElectricLamps98? ElectricLamps98 { get; init; }
    internal PreparedAuthoredElectricHeadlights98? AuthoredElectricHeadlights98 { get; init; }
}

public sealed partial class SceneAssets
{
    internal IReadOnlyList<PreparedLocalVehicle98> PreparedVehicles98 { get; init; } = Array.Empty<PreparedLocalVehicle98>();

    internal bool MatchesPreparedVehicle98(QuickDriveSavedVehicle descriptor) =>
        PreparedVehicles98.Any(vehicle => vehicle.Template.Kuid == descriptor.Kuid &&
            vehicle.ManifestSha256 == descriptor.LocalModelSha256);
}

internal static class PreparedLocalVehicleStore98
{
    private const string Store = "UserData/local/vehicles";
    internal const string PortableDirectory98 = ".portable";

    internal static bool IsIndexedPortableDirectory98(string directory) =>
        Path.GetFileName(Path.GetDirectoryName(directory)) == PortableDirectory98;

    internal static IEnumerable<string> Directories(string? state)
    {
        if (state is null) yield break;
        string root = PlayerDataLayout98.StatePath(state, Store);
        if (!Directory.Exists(root)) yield break;
        UserSessionRegistry93.NoLinks(root);
        var direct = Directory.EnumerateDirectories(root).Where(directory => !Path.GetFileName(directory).StartsWith('.'));
        foreach (string directory in direct.Concat(AssetLoader.IndexedPortableTraincarDirectories98(state)).Order(StringComparer.Ordinal))
            if (File.Exists(Path.Combine(directory, "vehicle.json")))
                yield return directory;
    }

    internal static List<NativeTrainStockSource93> Donors(string? state)
    {
        var result = new List<NativeTrainStockSource93>();
        foreach (string directory in Directories(state))
        {
            try
            {
                using var document = Open(directory, out var resource, out _);
                if (Text(document.RootElement, "schema") is not (PreparedGarrattVehicle98.Schema or
                    PreparedClassicSteamComponent98.VehicleSchema))
                    result.Add(ReadDonor(directory, document.RootElement, resource));
            }
            catch (Exception error) when (DataError(error))
            {
                Console.Error.WriteLine($"Prepared stock {Path.GetFileName(directory)}: {error.Message}");
            }
        }
        return result;
    }

    internal static bool Authenticates(string? state, NativeTrainStockSource93 candidate) =>
        candidate.InstalledMember.StartsWith(Store + "/", StringComparison.Ordinal) &&
        Donors(state).Any(current => current.InstalledMember == candidate.InstalledMember &&
            current.LocalSelection98 == candidate.LocalSelection98 &&
            current.NativeBytes.AsSpan().SequenceEqual(candidate.NativeBytes));

    internal static JsonDocument Open(string directory, out SurveyorNativeKuid resource, out string manifestSha256) =>
        OpenPackage(directory, out resource, out manifestSha256, classicSteamComponent: false);

    internal static JsonDocument OpenPackage(string directory, out SurveyorNativeKuid resource, out string manifestSha256,
        bool classicSteamComponent)
    {
        byte[] bytes = Read(Path.Combine(directory, "vehicle.json"), 1024 * 1024);
        manifestSha256 = Hash(bytes);
        var document = JsonDocument.Parse(bytes);
        try
        {
            var row = document.RootElement;
            string schema = Text(row, "schema");
            if (classicSteamComponent ? schema != PreparedClassicSteamComponent98.Schema :
                schema is not ("trainzlab-local-vehicle-preparation/2" or PreparedElectricVehicle98.Schema or
                    PreparedGarrattVehicle98.Schema or PreparedClassicSteamComponent98.VehicleSchema))
                throw new InvalidDataException("Unknown prepared vehicle format for this admission path.");
            if (PreparedClassicSteamComponent98.HasSteamGeometry(schema) && row.TryGetProperty("donor", out _))
                throw new InvalidDataException("A Classic steam preparation cannot grant Surveyor donor authority.");
            resource = Kuid(row.GetProperty("kuid"));
            if (Path.GetFileName(directory) != FormattableString.Invariant($"{resource.User}-{resource.Content}-{resource.Version}"))
                throw new InvalidDataException("Prepared vehicle directory differs from its exact resource KUID.");
            if (schema == PreparedGarrattVehicle98.Schema)
                PreparedGarrattVehicle98.Validate(row, resource, manifestSha256);
            return document;
        }
        catch { document.Dispose(); throw; }
    }

    internal static NativeTrainStockSource93 ReadDonor(string directory, JsonElement row, SurveyorNativeKuid resource)
    {
        NativeTrainStockSource93 source;
        string owner = IsIndexedPortableDirectory98(directory) ? Store + "/" + PortableDirectory98 : Store;
        bool authoredQueues = false;
        if (Text(row, "schema") == PreparedElectricVehicle98.Schema)
        {
            if (row.TryGetProperty("donor", out _) || Text(row, "nativePlacement") != PreparedElectricNativeStock98.Placement)
                throw new InvalidDataException("Invalid prepared electric train placement source.");
            source = PreparedElectricNativeStock98.Create(directory, row, resource, owner);
        }
        else if (!row.TryGetProperty("donor", out _) &&
                 Text(row, "nativePlacement") == PreparedFreshNativeStock98.Placement)
        {
            // Imported car without an original train bank: write its fresh record from its own configs.
            source = PreparedFreshNativeStock98.Create(directory, row, resource, owner);
            authoredQueues = row.TryGetProperty("productQueues", out var queues) && queues.GetArrayLength() != 0;
        }
        else
        {
            var proof = row.GetProperty("donor");
            byte[] bank = Read(Path.Combine(directory, "donor.trc"), 8 * 1024 * 1024, Text(proof, "bankSha256"));
            source = new NativeTrainStockSource93(owner + "/" + Path.GetFileName(directory) + "/donor.trc", false, bank)
            {
                LocalSelection98 = (proof.GetProperty("train").GetUInt32(), proof.GetProperty("ordinal").GetInt32(), resource)
            };
        }
        var broker = new NativeTrainStockBroker93();
        broker.Admit(source);
        var frame = broker.Require(broker.Stock.Single().Key);
        if (!authoredQueues && !NativeTrainStockBroker93.HasEmptyProductPass98(frame.State))
            throw new InvalidDataException("The imported traincar requires a native donor without product queues.");
        return source;
    }

    internal static byte[] Read(string path, int maximum, string? expected = null)
    {
        UserSessionRegistry93.NoLinks(path);
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (stream.Length <= 0 || stream.Length > maximum)
            throw new InvalidDataException("Prepared vehicle member has an invalid extent.");
        byte[] bytes = new byte[(int)stream.Length];
        stream.ReadExactly(bytes);
        if (expected is not null && Hash(bytes) != expected)
            throw new InvalidDataException("Prepared vehicle member differs from its digest.");
        return bytes;
    }

    internal static string Hash(ReadOnlySpan<byte> bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    internal static string Text(JsonElement row, string field) => row.GetProperty(field).GetString() ??
        throw new InvalidDataException("Missing prepared vehicle field: " + field);
    internal static float Number(JsonElement row) => row.GetSingle() is float value && float.IsFinite(value) ? value :
        throw new InvalidDataException("Nonfinite prepared vehicle value.");
    internal static SurveyorNativeKuid Kuid(JsonElement row)
    {
        int user = row[0].GetInt32();
        uint version = row[2].GetUInt32();
        if (row.GetArrayLength() != 3 || user is < -16777216 or > 16777215 || version > 127)
            throw new InvalidDataException("Invalid prepared vehicle KUID.");
        return new(row[1].GetUInt32(), (unchecked((uint)user) & 0x1ffffff) | (version << 25));
    }
    internal static Vector3 Vector(JsonElement row) => row.GetArrayLength() == 3 ? new(Number(row[0]), Number(row[1]), Number(row[2])) :
        throw new InvalidDataException("Prepared vehicle vector must have three components.");
    internal static bool DataError(Exception error) => error is IOException or UnauthorizedAccessException or
        InvalidDataException or JsonException or InvalidOperationException or ArgumentException or
        NotSupportedException or KeyNotFoundException or OverflowException or FormatException or IndexOutOfRangeException;

    internal static VehicleAnimationCatalogue.Attachment[] ReadCouplerFrames(string directory, string member, string sha) =>
        ReadAttachmentFrames(directory, member, sha, "a.limfront", "a.limback");

    internal static VehicleAnimationCatalogue.Attachment[] ReadAttachmentFrames(string directory, string member, string sha,
        params string[] names)
    {
        string root = Path.GetFullPath(Path.Combine(directory, "original", "body")) + Path.DirectorySeparatorChar;
        string path = Path.GetFullPath(Path.Combine(root, member));
        if (!path.StartsWith(root, StringComparison.Ordinal))
            throw new InvalidDataException("The prepared source body leaves its original members folder.");
        byte[] bytes = Read(path, 64 * 1024 * 1024, sha);
        using var stream = new MemoryStream(bytes, writable: false);
        using var reader = new BinaryReader(stream);
        if (!reader.ReadBytes(4).AsSpan().SequenceEqual("JIRF"u8) || reader.ReadUInt32() != bytes.Length - 8)
            throw new InvalidDataException("Invalid original coupler model extent.");
        if (!reader.ReadBytes(4).AsSpan().SequenceEqual("IDXM"u8)) stream.Position = 8;
        while (stream.Position + 8 <= stream.Length)
        {
            bool attachment = reader.ReadBytes(4).AsSpan().SequenceEqual("ATCH"u8);
            long end = reader.ReadUInt32() + stream.Position;
            if (end > stream.Length) throw new InvalidDataException("Truncated original model chunk.");
            if (!attachment) { stream.Position = end; continue; }
            _ = reader.ReadUInt32(); // ATCH version.
            uint count = reader.ReadUInt32();
            if (count > (end - stream.Position) / 52)
                throw new InvalidDataException("The original attachment count exceeds its chunk.");
            var result = new List<VehicleAnimationCatalogue.Attachment>(2);
            for (uint index = 0; index < count; index++)
            {
                uint length = reader.ReadUInt32();
                bool wide = (length & 0x40000000) != 0;
                int extent = (int)(length & 0x3fffffff);
                if (extent + 48L > end - stream.Position)
                    throw new InvalidDataException("Truncated original attachment record.");
                string name = (wide ? Encoding.Unicode : Encoding.Latin1).GetString(reader.ReadBytes(extent)).Split('\0')[0];
                if (names.Length > 0 && !names.Contains(name, StringComparer.Ordinal)) { stream.Position += 48; continue; }
                var orientation = new float[9];
                for (int axis = 0; axis < orientation.Length; axis++) orientation[axis] = reader.ReadSingle();
                Vector3 position = new(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                if (!float.IsFinite(position.X) || !float.IsFinite(position.Y) || !float.IsFinite(position.Z) ||
                    orientation.Any(value => !float.IsFinite(value)) || result.Any(frame => frame.Name == name))
                    throw new InvalidDataException("Invalid original coupler attachment.");
                result.Add(new(name, position, orientation));
            }
            if (names.Length == 0 || result.Count == names.Length) return result.ToArray();
            break;
        }
        throw new InvalidDataException("The original body lacks its complete requested attachment frames.");
    }
}

public static partial class AssetLoader
{
    internal static IReadOnlyList<PreparedLocalVehicle98> LoadPreparedVehicles98(string? state, string assets,
        List<MeshData> meshes, List<MaterialData> materials, Dictionary<string, TextureImage> textures,
        string? preparedDirectory = null) =>
        LoadPreparedVehicleSources98(state, assets, meshes, materials, textures, preparedDirectory, classicSteamComponent: false);

    internal static PreparedLocalVehicle98 LoadPreparedClassicSteamComponent98(string directory, string assets,
        List<MeshData> meshes, List<MaterialData> materials, Dictionary<string, TextureImage> textures) =>
        LoadPreparedVehicleSources98(null, assets, meshes, materials, textures, directory, classicSteamComponent: true).Single();

    private static IReadOnlyList<PreparedLocalVehicle98> LoadPreparedVehicleSources98(string? state, string assets,
        List<MeshData> meshes, List<MaterialData> materials, Dictionary<string, TextureImage> textures,
        string? preparedDirectory, bool classicSteamComponent)
    {
        var vehicles = new List<PreparedLocalVehicle98>();
        string[] candidates = preparedDirectory is null ? PreparedLocalVehicleStore98.Directories(state).ToArray() : [preparedDirectory];
        if (candidates.Length == 0) return vehicles;
        using var catalogue = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(assets, "catalog", "quickdrive_vehicle_templates.json")));
        var occupied = catalogue.RootElement.GetProperty("templates").EnumerateArray()
            .Select(row => row.GetProperty("kuid").GetString()!).ToHashSet(StringComparer.Ordinal);
        foreach (string directory in candidates)
        {
            try
            {
                using var document = PreparedLocalVehicleStore98.OpenPackage(directory, out var resource, out var manifestSha256, classicSteamComponent);
                string key = FormattableString.Invariant($"{resource.User}:{resource.Content}");
                if (occupied.Contains(key)) throw new InvalidDataException("Prepared vehicle duplicates an installed model.");
                var row = document.RootElement;
                string schema = PreparedLocalVehicleStore98.Text(row, "schema");
                bool garratt = schema == PreparedGarrattVehicle98.Schema;
                bool classicSteam = PreparedClassicSteamComponent98.HasSteamGeometry(schema);
                if (schema == PreparedClassicSteamComponent98.VehicleSchema)
                    _ = PreparedClassicSteamComponent98.ReadPlacement(directory, row, resource);
                var donor = garratt || classicSteam ? null : PreparedLocalVehicleStore98.ReadDonor(directory, row, resource);
                _ = PreparedLocalVehicleStore98.Read(Path.Combine(directory, "meshes.bin"), 64 * 1024 * 1024,
                    PreparedLocalVehicleStore98.Text(row, "meshesSha256"));
                var (localMeshes, _) = LoadCatalogMeshes(directory, "meshes.bin");
                var materialRows = row.GetProperty("materials");
                var localMaterials = ParseMaterials(materialRows);
                var textureOwners = localMaterials.Where(material => !classicSteam || material.Texture is not null ||
                        !material.Name.EndsWith("m.notex", StringComparison.OrdinalIgnoreCase))
                    .Concat(PreparedGarrattVehicle98.ReflectionMaps(row))
                    .Concat(PreparedVehicleMaterials98.NormalMaps(materialRows)).ToList();
                if (localMeshes.Any(mesh => (uint)mesh.MaterialId >= (uint)localMaterials.Count || mesh.Vertices.Any(v => !float.IsFinite(v))) ||
                    textureOwners.Any(material => !LocalTexturePath98(material.Texture)))
                    throw new InvalidDataException("Invalid prepared vehicle mesh or material binding.");
                var localImages = LoadTextures(directory, textureOwners.Where(material => !textures.ContainsKey(material.Texture!)).ToList(), "addons/");
                foreach (var (path, image) in localImages)
                    if (image.SourcePngSha256922 != Path.GetFileNameWithoutExtension(path))
                        throw new InvalidDataException("Prepared vehicle texture digest differs.");
                if (textureOwners.Any(material => !textures.ContainsKey(material.Texture!) && !localImages.ContainsKey(material.Texture!)))
                    throw new InvalidDataException("A prepared vehicle texture is missing.");

                var vehicle = BindPreparedVehicle98(directory, row, resource, manifestSha256, key, donor, localMeshes, meshes.Count);
                var cab = garratt ? LoadGarrattCab98(directory, row, key, meshes.Count + localMeshes.Count,
                    materials.Count + localMaterials.Count, textures, localImages) : null;
                var steamCab = schema == PreparedClassicSteamComponent98.VehicleSchema ?
                    ReadClassicSteamCab98(directory, row, key, meshes.Count + localMeshes.Count,
                        materials.Count + localMaterials.Count, textures, localImages) : null;
                if (preparedDirectory is not null && Directory.Exists(Path.Combine(directory, "cab-sidecar")) &&
                    cab is null && steamCab is null)
                    throw new InvalidDataException("Could not admit the prepared traincar cab sidecar.");
                var finishes = materialRows.EnumerateArray().Select(material =>
                    PreparedGarrattVehicle98.Finish(material, textures, localImages)).ToArray();
                var bump = PreparedVehicleMaterials98.BumpParts(directory, row, localMeshes, meshes.Count, textures, localImages);
                if (bump.Length != 0) vehicle = vehicle with { BumpParts98 = bump };
                foreach (var mesh in localMeshes)
                    meshes.Add(new MeshData { Name = mesh.Name, MaterialId = materials.Count + mesh.MaterialId,
                        Vertices = mesh.Vertices, Indices = mesh.Indices, AabbMin = mesh.AabbMin, AabbMax = mesh.AabbMax });
                foreach (var material in localMaterials)
                    materials.Add(new MaterialData { Id = materials.Count, Name = material.Name, Texture = material.Texture,
                        BaseColor = material.BaseColor, DoubleSided = material.DoubleSided,
                        InstalledSceneryFinish98 = finishes?[material.Id] });
                foreach (var (path, image) in localImages) textures.Add(path, image);
                if (cab is not null)
                {
                    meshes.AddRange(cab.Meshes);
                    materials.AddRange(cab.Materials);
                    foreach (var (path, image) in cab.NewTextures) textures.Add(path, image);
                    vehicle = vehicle with { Interior = cab.Interior, RenderAttachment = cab.Attachments,
                        GarrattCabSource98 = cab.Controls, GarrattCabSounds98 = cab.Sound };
                }
                if (steamCab is not null)
                {
                    meshes.AddRange(steamCab.Meshes);
                    materials.AddRange(steamCab.Materials);
                    foreach (var (path, image) in steamCab.Textures) textures.Add(path, image);
                    vehicle = vehicle with { Interior = steamCab.Interior, RenderAttachment = steamCab.Mount,
                        ClassicSteamCab98 = (steamCab.Controls, steamCab.ControlsSha256), ClassicSteamCabAudio98 = steamCab.Audio };
                }
                occupied.Add(key);
                vehicles.Add(vehicle);
            }
            catch (Exception error) when (PreparedLocalVehicleStore98.DataError(error))
            {
                if (preparedDirectory is not null)
                    throw new InvalidDataException("Prepared traincar validation failed: " + error.Message, error);
                Console.Error.WriteLine($"Prepared vehicle {Path.GetFileName(directory)}: {error.Message}");
            }
        }
        return vehicles;
    }

    private static PreparedLocalVehicle98 BindPreparedVehicle98(string directory, JsonElement row,
        SurveyorNativeKuid resource, string manifestSha256, string key, NativeTrainStockSource93? donor,
        List<MeshData> meshes, int meshBase)
    {
        var configPin = row.GetProperty("sources").GetProperty("body").GetProperty("members").GetProperty("config.chump");
        var config = new SurveyorNativeConfig(PreparedLocalVehicleStore98.Read(
            Path.Combine(directory, "original", "body", "config.chump"), 1024 * 1024,
            PreparedLocalVehicleStore98.Text(configPin, "sha256")));
        var fields = config.Fields;
        var queues = row.TryGetProperty("productQueues", out _)
            ? PreparedVehicleQueues98.Read(directory, row, config) : [];
        var inventory = PreparedVehicleQueues98.Inventory(queues);
        string schema = PreparedLocalVehicleStore98.Text(row, "schema");
        bool electric = schema == PreparedElectricVehicle98.Schema;
        bool garratt = schema == PreparedGarrattVehicle98.Schema;
        bool classicSteam = PreparedClassicSteamComponent98.HasSteamGeometry(schema);
        bool diesel = PreparedPassiveEngine98.IsBasicDiesel(row);
        bool powered = electric || garratt || classicSteam || diesel;
        ClassicSourceGroundTextures98.RawOrdinaryVehicle.ValidatePreparedShadows(directory, row, powered);
        if (diesel) PreparedPassiveEngine98.ValidateDieselBody(row, config);
        if (config.ReadText("kind") != "traincar" ||
            !PreparedFreshNativeStock98.OwnKuid(config, resource))
            throw new InvalidDataException("Prepared traincar differs from its exact original identity.");
        if (powered)
        {
            if (PreparedElectricVehicle98.Number(config, "engine") != 1 || !row.GetProperty("powered").GetBoolean())
                throw new InvalidDataException("The prepared locomotive must be powered by its original configuration.");
        }
        else if (fields.Any(field => field.Name is "enginesound" or "hornsound" or "script" or "class" or "interior" ||
                field.Name == "engine" && (field.Kind != 1 || field.Value.Length != 4 || field.Value.Any(value => value != 0))))
            throw new InvalidDataException("The prepared passive wagon has an unsupported driver or audio dependency.");
        string name = PreparedLocalVehicleStore98.Text(row, "name");
        var engineResource = PreparedLocalVehicleStore98.Kuid(row.GetProperty("enginespec"));
        if (config.ReadKuid("enginespec") != engineResource)
            throw new InvalidDataException("The prepared enginespec differs from the original wagon configuration.");
        string engineKey = FormattableString.Invariant($"{engineResource.User}:{engineResource.Content}");
        var steam = garratt ? PreparedGarrattVehicle98.Steam(directory, row) : null;
        bool hasProvider = row.TryGetProperty("engineProvider", out var engineProvider);
        if (hasProvider && (powered || !row.TryGetProperty("nativePlacement", out var enginePlacement) ||
            enginePlacement.GetString() != PreparedFreshNativeStock98.Placement || row.TryGetProperty("donor", out _)))
            throw new InvalidDataException("Prepared passive Engine requires donor-free passive placement.");
        var engine = diesel ? PreparedPassiveEngine98.Read(directory, row, engineResource, engineResource, diesel: true) :
            hasProvider ? PreparedPassiveEngine98.Read(directory, row, engineResource, PreparedLocalVehicleStore98.Kuid(engineProvider)) :
            steam?.Engine ?? (classicSteam ? PreparedClassicSteamComponent98.Engine(directory, row, engineResource) :
                electric ? PreparedElectricVehicle98.Engine(directory, row, engineResource) : TrainPhysicsCatalog.Engine(engineKey));
        float mass = PreparedLocalVehicleStore98.Number(row.GetProperty("massKg"));
        if (engine is null || engine.Sha256 != PreparedLocalVehicleStore98.Text(row, "engineConfigSha256") ||
            mass <= 0 || powered && mass != PreparedElectricVehicle98.Number(config, "mass"))
            throw new InvalidDataException("Prepared vehicle requires its exact authored enginespec and mass.");
        var dieselAudio = diesel ? PreparedDieselAudio98.Read(directory, row, config, key) : null;
        var hornAudio = diesel || electric && row.TryGetProperty("hornSound", out _)
            ? PreparedHornAudio98.Read(directory, row, config, key) : null;
        var numberedSteam = PreparedSteamRpmAudio98.Read(directory, row, config, engine?.Kind == "steam-engine");
        var spec = new VehiclePhysicsSpec { Name = name, Traincar = key, EngineKuid = engineKey,
            NumberedSteamAudio98 = numberedSteam,
            Engine = engine, PreparedSteam98 = steam, MassKg = mass, Powered = powered, Source = "prepared-local-vehicle",
            VerifiedNoEngineSoundSpec98 = !powered || (diesel && dieselAudio is null),
            OriginalDccDisabledByte = powered
                ? NativeDccVehicleSpecification.DisabledFromEngineTag(checked((int)PreparedElectricVehicle98.Number(config, "engine")))
                : null,
            OriginalRealEngineByte = powered ? (byte)(PreparedElectricVehicle98.Number(config, "real-engine", 1) != 0 ? 1 : 0) : null,
            TunnelCameraOffset98 = NativeDriverTunnelCamera98.ReadOffset(fields.FirstOrDefault(f => f.Name == "tunnelcamoffset")) };
        var parts = new List<ConsistPartData>();
        var occurrences = new List<VehicleAnimationCatalogue.Part>();
        var bogies = new List<VehicleAnimationCatalogue.Bogie>();
        var skeletons = new Dictionary<string, VehicleAnimationCatalogue.Model>(StringComparer.Ordinal);
        var clips = new Dictionary<string, NativeKinAnimation>(StringComparer.Ordinal);
        var lighting = new Dictionary<int, RailyardMaterialTerms>();
        var groundAttachments = new Dictionary<string, Vector3[]>(StringComparer.Ordinal);
        var bodyLevels = row.GetProperty("bodyLevels").EnumerateArray().ToArray();
        var bogeyRows = row.GetProperty("bogeys").EnumerateArray().ToArray();
        if (bodyLevels.Length == 0 || !classicSteam && bogeyRows.Length != (garratt ? 3 : 2))
            throw new InvalidDataException("Incomplete prepared vehicle geometry.");
        var classicBogieTable = classicSteam ? PreparedClassicSteamComponent98.BogieTable(config, bogeyRows.Length) : null;
        int MeshId(JsonElement part)
        {
            int index = part.GetProperty("meshId").GetInt32();
            if ((uint)index >= (uint)meshes.Count || meshes[index].Name != PreparedLocalVehicleStore98.Text(part, "mesh"))
                throw new InvalidDataException("Prepared vehicle mesh ordinal differs from its name.");
            return index;
        }
        var lod = bodyLevels.Length == 1 ? Array.Empty<PreparedVehicleLod98>() : bodyLevels.Select(level =>
            new PreparedVehicleLod98(PreparedLocalVehicleStore98.Number(level.GetProperty("threshold")),
                level.GetProperty("parts").EnumerateArray().Select(part => meshBase + MeshId(part)).ToArray())).ToArray();
        if (lod.Any(level => level.Threshold < 0 || level.Meshes.Length == 0) ||
            !lod.Select(level => level.Threshold).SequenceEqual(lod.Select(level => level.Threshold).Distinct().Order()))
            throw new InvalidDataException("Prepared vehicle LOD schedule is invalid.");
        Vector3 frontContact = PreparedLocalVehicleStore98.Vector(bogeyRows[0].GetProperty("attachmentGl"));
        Vector3 rearContact = PreparedLocalVehicleStore98.Vector(bogeyRows[1].GetProperty("attachmentGl"));
        float front = PreparedLocalVehicleStore98.Number(row.GetProperty("frontCouplerM"));
        float rear = PreparedLocalVehicleStore98.Number(row.GetProperty("rearCouplerM"));
        if (front <= 0 || rear <= 0) throw new InvalidDataException("Invalid prepared coupler offsets.");
        string bodyKey = "local:" + key + "/body";
        var high = bodyLevels[^1];
        string bodySha = PreparedLocalVehicleStore98.Text(high, "sourceMeshSha256");
        string sourceBody = PreparedLocalVehicleStore98.Text(high, "source");
        if (electric) sourceBody = sourceBody.Replace('\\', '/').ToLowerInvariant();
        if (classicSteam)
        {
            var sourceSlots = PartitionedFirstSaveWire98.Nested(config, "mesh-table");
            if (PartitionedFirstSaveWire98.Nested(sourceSlots, "default").ReadText("mesh").Replace('\\', '/').ToLowerInvariant() != sourceBody)
                throw new InvalidDataException("Classic steam component body differs from the original mesh slot.");
        }
        var couplers = PreparedLocalVehicleStore98.ReadCouplerFrames(directory, sourceBody, bodySha);
        if (front != -couplers.Single(frame => frame.Name == "a.limfront").Position.Y ||
            rear != couplers.Single(frame => frame.Name == "a.limback").Position.Y)
            throw new InvalidDataException("The prepared coupler offsets differ from the original attachment frames.");
        var bodyFrames = PreparedLocalVehicleStore98.ReadAttachmentFrames(directory, sourceBody, bodySha);
        bool scriptedElectricLamps = row.TryGetProperty("lamps", out var lampManifest);
        var alphaNumbers = electric ? PreparedVehicleNumbers98.Read(directory, row, config, meshes, meshBase) : null;
        var authoredElectricHeadlights = electric && !scriptedElectricLamps
            ? PreparedAuthoredElectricHeadlights98.Read(config, bodyFrames) : null;
        spec.PreparedBodyAttachments98 = bodyFrames.ToDictionary(frame => frame.Name,
            frame => NativeVehicleRenderPlacement.ToRender(frame.Position), StringComparer.Ordinal);
        skeletons.Add(bodyKey, new(sourceBody, bodySha, Array.Empty<VehicleAnimationCatalogue.Bone>(), bodyFrames));
        foreach (var part in high.GetProperty("parts").EnumerateArray())
        {
            int id = MeshId(part);
            var item = new ConsistPartData { MeshId = meshBase + id, Name = "body",
                OriginalContact0 = frontContact, OriginalContact1 = rearContact,
                OriginalCouplerFront = front, OriginalCouplerRear = rear };
            AddPart(item, part, id, -1, bodyKey);
        }
        for (int i = 0; i < bogeyRows.Length; i++)
        {
            var bogey = bogeyRows[i];
            string modelKey = "local:" + key + "/bogey/" + i;
            string meshName = PreparedLocalVehicleStore98.Text(bogey, "sourceMesh");
            string sha = PreparedLocalVehicleStore98.Text(bogey, "sourceMeshSha256");
            var clipNode = bogey.GetProperty("animation");
            string? clipName = clipNode.GetString();
            if (clipName is not null && !string.Equals(clipName, "anim.kin", StringComparison.Ordinal))
                throw new InvalidDataException("Invalid prepared bogey KIN path.");
            string sourceDirectory = electric || garratt ? PreparedLocalVehicleStore98.Text(bogey, "sourceDirectory") : "bogey-" + i;
            if (garratt ? sourceDirectory != "bogey-" + i : !classicSteam && sourceDirectory is not ("bogey-0" or "bogey-1"))
                throw new InvalidDataException("Invalid prepared bogey source folder.");
            string truckDirectory = Path.Combine(directory, "original", sourceDirectory);
            if (electric)
                PreparedElectricVehicle98.ValidateBogieProvider(directory, row, bogey, config, i, sourceDirectory, meshName, sha);
            float cycle = PreparedLocalVehicleStore98.Number(bogey.GetProperty("animationDistanceM"));
            if (classicBogieTable is not null)
                PreparedClassicSteamComponent98.ValidateBogie(directory, row, bogey, classicBogieTable, i, sourceDirectory, meshName, sha, clipName is not null);
            NativeKinAnimation? clip = null;
            if (clipName is null)
            {
                if (electric || garratt || !classicSteam && cycle != 0 || bogey.GetProperty("animationFrames").GetInt32() != 0 ||
                    bogey.GetProperty("animationSha256").ValueKind != JsonValueKind.Null || File.Exists(Path.Combine(truckDirectory, "anim.kin")))
                    throw new InvalidDataException("The static truck has contradictory original animation data.");
            }
            else
            {
                string clipSha = PreparedLocalVehicleStore98.Text(bogey, "animationSha256");
                clip = NativeKinAnimation.Read(PreparedLocalVehicleStore98.Read(
                    Path.Combine(truckDirectory, clipName), 16 * 1024 * 1024, clipSha), clipSha);
                if (clip.FrameCount != bogey.GetProperty("animationFrames").GetInt32() || cycle <= 0 ||
                    (garratt || classicSteam) && clip.FramesPerSecond != PreparedLocalVehicleStore98.Number(bogey.GetProperty("animationFps")))
                    throw new InvalidDataException("Prepared bogey animation extent differs.");
                clips.Add(modelKey, clip);
            }
            var bones = new List<VehicleAnimationCatalogue.Bone>();
            foreach (var entry in bogey.GetProperty("bones").EnumerateArray())
            {
                string bone = PreparedLocalVehicleStore98.Text(entry, "name");
                int parent = entry.GetProperty("parent").GetInt32();
                float[] q = entry.GetProperty("quaternion").EnumerateArray().Select(PreparedLocalVehicleStore98.Number).ToArray();
                if (q.Length != 4 || !q.Any(value => value != 0) || parent < -1 || parent >= bones.Count ||
                    bones.Any(b => b.Name == bone))
                    throw new InvalidDataException("Prepared bogey bone hierarchy is invalid.");
                bones.Add(new(bone, parent, PreparedLocalVehicleStore98.Vector(entry.GetProperty("translation")), new(q[0], q[1], q[2], q[3])));
            }
            var sourceParts = bogey.GetProperty("parts").EnumerateArray().ToArray();
            PreparedGarrattRearInfluences98? rearInfluences = null;
            if (garratt && i == 1)
            {
                if (bones.Count != 0 || sourceParts.Any(part => part.GetProperty("parent").ValueKind != JsonValueKind.Null))
                    throw new InvalidDataException("The Garratt tender unexpectedly supplies modern rigid bindings.");
                rearInfluences = PreparedGarrattRearInfluences98.Read(directory, sourceDirectory, meshName, sha, modelKey,
                    sourceParts.Select(MeshId).ToArray(), meshes, clip!);
                bones.AddRange(rearInfluences.Bones);
            }
            else if (electric && clip is not null && bones.Count == 0)
            {
                byte[] original = PreparedElectricVehicle98.ReadMember(directory, row, sourceDirectory, meshName,
                    ClassicStaticIm98.MaximumMemberBytes);
                rearInfluences = PreparedGarrattRearInfluences98.ReadClassic(original, meshName, sha, modelKey,
                    sourceParts.Select(MeshId).ToArray(), meshes, clip);
                bones.AddRange(rearInfluences.Bones);
            }
            skeletons.Add(modelKey, new(meshName, sha, bones, Array.Empty<VehicleAnimationCatalogue.Attachment>()));
            var rotation = bogey.GetProperty("orientationTrainz").EnumerateArray().Select(PreparedLocalVehicleStore98.Number).ToArray();
            var local = VehicleBoneCatalogue.ToRenderMatrix(Vector3.Zero, rotation);
            bool fullFrame = local.M12 != 0 || local.M21 != 0 || local.M23 != 0 || local.M32 != 0 || local.M22 != 1;
            bool fresh = row.TryGetProperty("nativePlacement", out var placement) &&
                (placement.GetString() == PreparedFreshNativeStock98.Placement ||
                 electric && placement.GetString() == PreparedElectricNativeStock98.Placement &&
                 bogey.TryGetProperty("reversed", out var electricReversal) && electricReversal.ValueKind != JsonValueKind.Null);
            if (!garratt && fullFrame && !fresh && !classicSteam)
                throw new NotSupportedException("This wagon's legacy donor has a non-yaw attachment.");
            // The track owner uses the authored reversal token. The parked
            // Railyard uses the full original static attachment frame.
            float yaw = garratt || classicSteam ? bogey.GetProperty("reversed").GetByte() * 180f :
                MathHelper.RadiansToDegrees(MathF.Atan2(local.M31, local.M33));
            if (!garratt && !classicSteam && bogey.TryGetProperty("reversed", out var declaredReversal) &&
                declaredReversal.ValueKind != JsonValueKind.Null)
            {
                var table = PartitionedFirstSaveWire98.Nested(config, "bogeys");
                var original = PartitionedFirstSaveWire98.Nested(table, FormattableString.Invariant($"{(table.Fields.Count == 1 ? 0 : i)}"));
                byte reversed = declaredReversal.GetByte();
                string bogeyField = original.Fields.Any(field => field.Name == "bogey-kuid") ? "bogey-kuid" : "bogey";
                if (!fresh || reversed > 1 || PreparedElectricVehicle98.Number(original, "reversed", -1) != reversed ||
                    electric && original.ReadKuid(bogeyField) != PreparedLocalVehicleStore98.Kuid(bogey.GetProperty("requested")))
                    throw new InvalidDataException("Prepared bogey reversal differs from its authored TrainCar declaration.");
                yaw = reversed * 180f;
            }
            Matrix4? previewMount = garratt ? PreparedGarrattVehicle98.BogieMount(bogey, i,
                bodyFrames.Single(frame => frame.Name == PreparedGarrattVehicle98.BogieAttachments[i]), directory, row) : null;
            var attachment = PreparedLocalVehicleStore98.Vector(bogey.GetProperty("attachmentGl"));
            if (!garratt && (fresh || classicSteam))
            {
                var frame = bodyFrames.Single(value => value.Name == FormattableString.Invariant($"a.bog{i}"));
                if (!frame.Orientation.Select(BitConverter.SingleToUInt32Bits)
                        .SequenceEqual(rotation.Select(BitConverter.SingleToUInt32Bits)) ||
                    new Vector3(frame.Position.X, frame.Position.Z, -frame.Position.Y) != attachment ||
                    local.M31 == 0 && local.M33 == 0)
                    throw new InvalidDataException("Prepared bogey mount differs from its original TrainCar frame.");
                if (fullFrame || classicSteam) previewMount = VehicleBoneCatalogue.ToRenderMatrix(frame.Position, frame.Orientation);
            }
            var indices = new List<int>();
            var ground = bogey.GetProperty("groundTrainz").EnumerateArray()
                .Select(PreparedLocalVehicleStore98.Vector).ToArray();
            foreach (var part in sourceParts)
            {
                int id = MeshId(part);
                string? parent = part.GetProperty("parent").GetString();
                VehicleBoneBinding? binding = rearInfluences?.Parts[indices.Count];
                if (parent is not null)
                {
                    if (!bones.Any(b => b.Name == parent) || clip is not null && !clip.Bones.Any(b => b.Name == parent))
                        throw new InvalidDataException("Prepared bogey mesh references an unknown bone.");
                    var rest = part.GetProperty("restTrainz");
                    var t = PreparedLocalVehicleStore98.Vector(rest.GetProperty("position"));
                    var r = rest.GetProperty("rotation").EnumerateArray().SelectMany(v => v.EnumerateArray())
                        .Select(PreparedLocalVehicleStore98.Number).ToArray();
                    binding = new(parent, meshName, sha, modelKey, t, r, VehicleBoneCatalogue.ToRenderMatrix(t, r));
                }
                var item = new ConsistPartData { MeshId = meshBase + id, Name = $"bogey{i}_{indices.Count}", IsBogey = true,
                    Offset = garratt || classicSteam ? attachment : i == 0 ? frontContact : rearContact,
                    YawDeg = yaw, PreviewMount98 = previewMount,
                    BoneBinding = binding, BoneMatrix = binding?.RenderRestMatrix ?? Matrix4.Identity };
                indices.Add(parts.Count);
                AddPart(item, part, id, i, modelKey);
                if (!groundAttachments.TryAdd(meshes[id].Name, ground) &&
                    !groundAttachments[meshes[id].Name].SequenceEqual(ground))
                    throw new InvalidDataException("Shared prepared bogey has different wheel reference positions.");
            }
            bogies.Add(new(i, PreparedLocalVehicleStore98.Kuid(bogey.GetProperty("source")).ToString(),
                clip is null ? null : modelKey, bogey.GetProperty("directDrive").GetByte(), cycle, indices));
        }
        var slots = new List<VehicleMeshSlotCatalogue.Slot>();
        if (electric || garratt)
        {
            var panto = row.GetProperty("pantograph");
            var pantoConfig = PreparedElectricVehicle98.ReadConfig(directory, row, "pantograph");
            if (config.ReadKuid("pantograph") != PreparedLocalVehicleStore98.Kuid(panto.GetProperty("kuid")) ||
                config.ReadKuid("pantograph") != pantoConfig.ReadKuid("kuid") || pantoConfig.ReadText("kind") != "pantograph")
                throw new InvalidDataException("Prepared pantograph identity differs from the source traincar.");
            string mesh = PreparedLocalVehicleStore98.Text(panto, "sourceMesh");
            string meshSha = PreparedLocalVehicleStore98.Text(panto, "sourceMeshSha256");
            byte[] originalPantograph = PreparedElectricVehicle98.ReadMember(directory, row, "pantograph", mesh, 64 * 1024 * 1024);
            if (PreparedLocalVehicleStore98.Hash(originalPantograph) != meshSha)
                throw new InvalidDataException("Prepared pantograph source model differs.");
            if (electric && !scriptedElectricLamps && mesh.EndsWith(".pm", StringComparison.OrdinalIgnoreCase))
                ClassicProgressiveMesh98.RequireModel(originalPantograph, mesh);
            string animation = PreparedLocalVehicleStore98.Text(panto, "animation");
            string clipSha = PreparedLocalVehicleStore98.Text(panto, "animationSha256");
            var clip = NativeKinAnimation.Read(PreparedElectricVehicle98.ReadMember(directory, row, "pantograph", animation,
                16 * 1024 * 1024), clipSha);
            if (clip.FrameCount != panto.GetProperty("animationFrames").GetInt32() ||
                clip.FramesPerSecond != PreparedLocalVehicleStore98.Number(panto.GetProperty("animationFps")))
                throw new InvalidDataException("Prepared pantograph animation extent differs.");
            string model = "local:" + key + "/pantograph";
            var bones = PreparedElectricVehicle98.Bones(panto.GetProperty("bones"), clip);
            clips.Add(model, clip);
            skeletons.Add(model, new(mesh, meshSha, bones, []));
            var indices = new List<int>();
            foreach (var part in panto.GetProperty("parts").EnumerateArray())
            {
                int id = MeshId(part);
                string? parent = part.GetProperty("parent").GetString();
                VehicleBoneBinding? binding = null;
                if (parent is not null)
                {
                    if (!bones.Any(bone => bone.Name == parent))
                        throw new InvalidDataException("A pantograph part has no authored parent bone.");
                    var rest = part.GetProperty("restTrainz");
                    var position = PreparedLocalVehicleStore98.Vector(rest.GetProperty("position"));
                    var orientation = rest.GetProperty("rotation").EnumerateArray().SelectMany(axis => axis.EnumerateArray())
                        .Select(PreparedLocalVehicleStore98.Number).ToArray();
                    binding = new(parent, mesh, meshSha, model, position, orientation,
                        VehicleBoneCatalogue.ToRenderMatrix(position, orientation));
                }
                var item = new ConsistPartData { MeshId = meshBase + id, Name = "pantograph_" + indices.Count,
                    BoneBinding = binding, BoneMatrix = binding?.RenderRestMatrix ?? Matrix4.Identity };
                indices.Add(parts.Count);
                AddPart(item, part, id, -1, model);
            }
            if (indices.Count == 0) throw new InvalidDataException("Prepared pantograph has no drawable parts.");
            // ANG1 0x5cb970 starts at a.pant0 and stops at the first missing frame or at two.
            var mounts = bodyFrames.Where(frame => frame.Name is "a.pant0" or "a.pant1")
                .OrderBy(frame => frame.Name, StringComparer.Ordinal).ToArray();
            if (mounts.Length == 0 || mounts[0].Name != "a.pant0")
                throw new InvalidDataException("Prepared pantograph requires its original first attachment frame.");
            foreach (var mount in mounts)
                slots.Add(new("pantograph:" + mount.Name, model, model, indices, true, 0,
                    VehicleBoneCatalogue.ToRenderMatrix(mount.Position, mount.Orientation), []));
        }
        var spanOwner = new TrainVehicle { Name = name, SourceParts = parts, Spec = spec, Length = 0, Reversed = false };
        var spans = NativeProductionVehicleInputs.Spans(spanOwner);
        var shape = Bounds();
        var cargo = new List<VehicleAnimationCatalogue.InstanceCargo98>();
        foreach (var queue in queues)
        {
            if (queue.Cargo is not { } choices) continue;
            string modelRoot = "local:" + key + "/product-queue/" + queue.Name;
            var variantParts = new List<IReadOnlyList<int>>(choices.Count);
            foreach (var mesh in choices)
            {
                string model = choices.Count == 1 ? modelRoot : $"{modelRoot}/variant-{variantParts.Count + 1}";
                skeletons.Add(model, new(mesh.Source, mesh.Sha256, [], []));
                var partOrdinals = new List<int>();
                foreach (var part in mesh.Parts.EnumerateArray())
                {
                    int id = MeshId(part);
                    partOrdinals.Add(parts.Count);
                    var item = new ConsistPartData { MeshId = meshBase + id, Name = model + "/" + partOrdinals.Count,
                        QueueInstanceCargo98 = true };
                    AddPart(item, part, id, -1, model);
                }
                variantParts.Add(partOrdinals.AsReadOnly());
            }
            var points = queue.AttachmentPoints ??
                throw new InvalidDataException("Prepared instance Product has no validated body attachment points.");
            var transforms = points.Select(point =>
            {
                var frame = bodyFrames.Single(frame => frame.Name == point);
                return VehicleBoneCatalogue.ToRenderMatrix(frame.Position, frame.Orientation);
            }).ToArray();
            cargo.Add(new(queue.Name, Array.AsReadOnly(points), Array.AsReadOnly(transforms),
                variantParts.AsReadOnly()));
        }
        var template = new QuickDriveVehicleTemplate(key, name, spec, parts, spans) { PreparedResource98 = resource };
        (CabControlSources.Interior Source, string Digest)? electricCabControls = null;
        var electricCab = electric ? PreparedElectricVehicle98.Cab(directory, row, config, meshBase, meshes, out electricCabControls) : null;
        return new(resource, manifestSha256, template, donor, new(key, occurrences, bogies) { InstanceCargo = cargo.AsReadOnly() },
            skeletons, clips, lod, lighting, shape, groundAttachments, PreparedLocalVehicleStore98.Text(row, "origin"),
            PreparedLocalVehicleStore98.Text(row, "company"), PreparedLocalVehicleStore98.Text(row, "description"))
        {
            MeshSlots = slots.ToArray(),
            PreparedProducts98 = inventory,
            FreshInstanceCargo98 = queues.Any(queue => queue.PendingInitialCount != 0)
                ? new System.Collections.ObjectModel.ReadOnlyDictionary<string,uint>(
                    queues.Where(queue => queue.PendingInitialCount != 0)
                        .ToDictionary(queue => queue.Name, queue => queue.PendingInitialCount, StringComparer.Ordinal))
                : null,
            AttachmentLod98 = garratt ? PreparedGarrattVehicle98.AttachmentLod(row, parts, bogies) : null,
            Interior = electricCab,
            ClassicElectricCab98 = electricCabControls,
            ClassicElectricCabAudio98 = electricCabControls is { } controls
                ? ReadClassicElectricCabAudio98(directory, row, controls.Source) : null,
            RenderAttachment = electric ? PreparedElectricVehicle98.CabMounts(directory, config, key, sourceBody, bodySha) : null,
            AlphaNumbers98 = alphaNumbers,
            ElectricAudio = electric ? PreparedElectricAudio98.Read(directory, row, config) : null,
            DieselAudio = dieselAudio,
            HornAudio = hornAudio,
            GarrattAudio = garratt ? PreparedGarrattAudio98.Read(directory, row, config) : null,
            ElectricLamps98 = electric && scriptedElectricLamps ? PreparedElectricLamps98.Load(directory, lampManifest) : null,
            AuthoredElectricHeadlights98 = authoredElectricHeadlights,
        };

        void AddPart(ConsistPartData item, JsonElement part, int id, int bogey, string model)
        {
            var terms = part.GetProperty("railyard");
            var materialTerms = new RailyardMaterialTerms(
                PreparedLocalVehicleStore98.Vector(terms.GetProperty("ambient")),
                PreparedLocalVehicleStore98.Vector(terms.GetProperty("diffuse")),
                PreparedLocalVehicleStore98.Vector(terms.GetProperty("emissive")),
                PreparedLocalVehicleStore98.Vector(terms.GetProperty("specular")),
                PreparedLocalVehicleStore98.Number(terms.GetProperty("shininess")),
                PreparedLocalVehicleStore98.Number(terms.GetProperty("opacity")));
            if (!lighting.TryAdd(item.MeshId, materialTerms) && lighting[item.MeshId] != materialTerms)
                throw new InvalidDataException("A shared prepared mesh has conflicting material terms.");
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            hash.AppendData(MemoryMarshal.AsBytes(meshes[id].Vertices.AsSpan()));
            hash.AppendData(MemoryMarshal.AsBytes(meshes[id].Indices.AsSpan()));
            occurrences.Add(new(parts.Count, item.MeshId, item.Name, item.IsBogey, bogey,
                model, item.BoneBinding?.Parent, Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant()));
            parts.Add(item);
        }

        NativeTrainCarShapeSpecification.Profile Bounds()
        {
            // Catalogue-derived rest envelope for the imported vehicle. Stock
            // continues to use its separate original generated bounds cache.
            var minimum = new System.Numerics.Vector3(float.PositiveInfinity);
            var maximum = new System.Numerics.Vector3(float.NegativeInfinity);
            foreach (var part in parts.Take(parts.Count - (slots.Count == 0 ? 0 : slots[0].Parts.Count)))
            {
                var mount = part.PreviewMount98 ?? (Matrix4.CreateRotationY(MathHelper.DegreesToRadians(part.YawDeg)) *
                    Matrix4.CreateTranslation(part.Offset));
                var world = part.BoneMatrix * mount;
                var vertices = meshes[part.MeshId - meshBase].Vertices;
                for (int i = 0; i < vertices.Length; i += MeshData.VertexStrideFloats)
                {
                    var point = Vector3.TransformPosition(new(vertices[i], vertices[i + 1], vertices[i + 2]), world);
                    var source = new System.Numerics.Vector3(point.X, -point.Z, point.Y);
                    minimum = System.Numerics.Vector3.Min(minimum, source);
                    maximum = System.Numerics.Vector3.Max(maximum, source);
                }
            }
            if (!(minimum.X < maximum.X && minimum.Y < maximum.Y && minimum.Z < maximum.Z))
                throw new InvalidDataException("The prepared vehicle has a degenerate rest envelope.");
            return new(key, minimum, maximum, (minimum + maximum) * .5f) { Provenance = "prepared-original-model-envelope" };
        }
    }
}
