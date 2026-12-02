using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.TrainAuthoring;

namespace TrainzLab.Assets;

internal sealed record PreparedClassicSteamCab98(CabCatalogue Interior, VehicleRenderAttachments.Vehicle Mount,
    CabControlSources.Interior Controls, string ControlsSha256, MeshData[] Meshes, MaterialData[] Materials,
    Dictionary<string, TextureImage> Textures, PreparedClassicCabAudio98? Audio);

internal sealed record PreparedClassicCabAudio98(CabSoundSources.Interior Source, string Digest,
    IReadOnlyDictionary<string, byte[]> Waves);

public static partial class AssetLoader
{
    private static PreparedClassicSteamCab98? ReadClassicSteamCab98(string directory, JsonElement vehicle,
        string key, int meshBase, int materialBase, IReadOnlyDictionary<string, TextureImage> textures,
        IReadOnlyDictionary<string, TextureImage> bodyTextures)
    {
        if (!vehicle.TryGetProperty("classicCabSha256", out var cabSha)) return null;
        string root = Path.Combine(directory, "cab-sidecar");
        using var document = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(Path.Combine(root, "cab.json"),
            4 * 1024 * 1024, cabSha.GetString()!));
        var cabRow = document.RootElement;
        string Text(JsonElement owner, string name) => PreparedLocalVehicleStore98.Text(owner, name);
        byte[] Read(string name, int maximum)
        {
            string path = Path.GetFullPath(Path.Combine(root, name));
            if (!path.StartsWith(Path.GetFullPath(root) + Path.DirectorySeparatorChar, StringComparison.Ordinal))
                throw new InvalidDataException("Classic steam cab member leaves its sidecar.");
            return PreparedLocalVehicleStore98.Read(path, maximum, Text(cabRow.GetProperty("files"), name));
        }
        byte[] configBytes = Read("original/interior/config.chump", 1024 * 1024);
        string configHash = PreparedLocalVehicleStore98.Hash(configBytes);
        var body = PreparedElectricVehicle98.ReadConfig(directory, vehicle, "body");
        var source = new SurveyorNativeConfig(configBytes);
        var request = body.ReadKuid("interior");
        var provider = PreparedLocalVehicleStore98.Kuid(cabRow.GetProperty("provider"));
        if (Text(cabRow, "schema") != "trainzlab-classic-steam-cab/1" ||
            request != PreparedLocalVehicleStore98.Kuid(cabRow.GetProperty("requested")) ||
            request.User != provider.User || request.Content != provider.Content || provider.Version < request.Version ||
            !PreparedFreshNativeStock98.OwnKuid(source, provider) || source.ReadText("kind") != "interior")
            throw new InvalidDataException("Classic steam cab differs from the traincar's requested source interior.");

        using var catalogue = JsonDocument.Parse(Read("cab_catalogue.json", 4 * 1024 * 1024));
        var asset = catalogue.RootElement.GetProperty("asset");
        string interior = FormattableString.Invariant($"{provider.User}:{provider.Content}");
        if (Text(asset, "kuid") != interior || Text(asset, "configSha256") != configHash ||
            PreparedLocalVehicleStore98.Kuid(asset.GetProperty("physicalKuid")) != provider)
            throw new InvalidDataException("Classic steam cab catalogue has a different physical interior.");
        var defaultMesh = PartitionedFirstSaveWire98.Nested(PartitionedFirstSaveWire98.Nested(source, "mesh-table"), "default");
        string main = Text(asset, "mainMesh");
        if (main != defaultMesh.ReadText("mesh").Replace('\\', '/').ToLowerInvariant())
            throw new InvalidDataException("Classic steam cab has a different original main mesh.");
        _ = Read("original/interior/" + main, 64 * 1024 * 1024);
        byte[] controlsBytes = Read("cab_control_sources.json", 4 * 1024 * 1024);
        var controlsMetadata = CabControlSources.ReadPrepared98(controlsBytes, root);
        var controls = controlsMetadata.Interiors.Values.Single();
        if (controls.Kuid != interior || controls.ConfigSha256 != configHash ||
            controls.Script != source.ReadText("script") || controls.ClassName != source.ReadText("class"))
            throw new InvalidDataException("Classic steam controls differ from the authored interior config.");
        var cab = CabCatalogue.ReadPrepared98(catalogue.RootElement, controls, meshBase);
        string authoredCamera = "camera" + PreparedElectricVehicle98.Number(source, "cameradefault").ToString(CultureInfo.InvariantCulture);
        var camera = PartitionedFirstSaveWire98.Nested(source, "cameralist").Fields.Single(field => field.Name == authoredCamera);
        if (camera.Kind != 2 || camera.Value.Length is not (12 or 16 or 20))
            throw new InvalidDataException("Unsupported Classic steam cab camera source.");
        float Number(int offset) => BinaryPrimitives.ReadSingleLittleEndian(camera.Value.AsSpan(offset));
        if (cab.CameraEntry != authoredCamera || cab.EyeLocal != new Vector3(Number(0), Number(8), -Number(4)) ||
            cab.CameraYawRad != (camera.Value.Length >= 16 ? Number(12) : 0f) ||
            cab.CameraPitchRad != (camera.Value.Length == 20 ? Number(16) : 0f))
            throw new InvalidDataException("The Classic steam cab camera differs from its original words.");

        _ = Read("meshes.bin", 64 * 1024 * 1024);
        var (localMeshes, _) = LoadCatalogMeshes(root, "meshes.bin");
        using var mainMaterials = JsonDocument.Parse(Read("cab_materials.json", 4 * 1024 * 1024));
        var rows = mainMaterials.RootElement.GetProperty("materials");
        var localMaterials = ParseMaterials(rows);
        var needed = localMaterials.Where(material => material.Texture is not null)
            .Concat(PreparedGarrattVehicle98.ReflectionMaps(mainMaterials.RootElement)).ToList();
        if (localMeshes.Any(mesh => (uint)mesh.MaterialId >= (uint)localMaterials.Count || mesh.Vertices.Any(v => !float.IsFinite(v))) ||
            cab.Parts.Any(part => (uint)(part.MeshId - meshBase) >= (uint)localMeshes.Count ||
                localMeshes[part.MeshId - meshBase].Name != part.Name) || needed.Any(material => !LocalTexturePath98(material.Texture)))
            throw new InvalidDataException("Invalid Classic steam cab geometry or material binding.");
        var newImages = LoadTextures(root, needed.Where(material => !textures.ContainsKey(material.Texture!) &&
            !bodyTextures.ContainsKey(material.Texture!)).ToList(), "addons/");
        foreach (var (path, image) in newImages)
            if (image.SourcePngSha256922 != Path.GetFileNameWithoutExtension(path))
                throw new InvalidDataException("Classic steam cab texture differs from its digest.");
        var known = new Dictionary<string, TextureImage>(StringComparer.Ordinal);
        foreach (var material in needed)
        {
            string path = material.Texture!;
            if (!newImages.TryGetValue(path, out var image) && !bodyTextures.TryGetValue(path, out image) &&
                !textures.TryGetValue(path, out image))
                throw new InvalidDataException("Missing unambiguous Classic steam cab source texture.");
            known.TryAdd(path, image);
        }
        var meshes = localMeshes.Select(mesh => new MeshData { Name = mesh.Name, MaterialId = materialBase + mesh.MaterialId,
            Vertices = mesh.Vertices, Indices = mesh.Indices, AabbMin = mesh.AabbMin, AabbMax = mesh.AabbMax }).ToArray();
        var materials = localMaterials.Select(material => new MaterialData { Id = materialBase + material.Id,
            Name = material.Name, Texture = material.Texture, BaseColor = material.BaseColor, DoubleSided = material.DoubleSided,
            InstalledSceneryFinish98 = PreparedGarrattVehicle98.Finish(rows[material.Id], known, newImages) }).ToArray();
        var bodyLevel = vehicle.GetProperty("bodyLevels").EnumerateArray().Last();
        var attachment = PreparedElectricVehicle98.CabMounts(directory, body, key, Text(bodyLevel, "source"),
            Text(bodyLevel, "sourceMeshSha256"));
        if (!attachment.Frames.ContainsKey("a.cabfront"))
            throw new InvalidDataException("Classic steam body does not have its authored front cab mount.");
        var mounted = controls with { PartControls = controls.PartControls.ToDictionary(part => part.Key + meshBase, part => part.Value) };
        const string sound = "original/interior/sound/";
        var files = cabRow.GetProperty("files");
        string audioDisposition = Text(cabRow, "controlAudio");
        if (audioDisposition == "source-not-supplied")
        {
            if (files.EnumerateObject().Any(entry => entry.Name.StartsWith(sound, StringComparison.Ordinal)))
                throw new InvalidDataException("The unavailable Classic cab audio declaration contains sound members.");
            return new(cab, attachment, mounted, controlsMetadata.Sha256, meshes, materials, newImages, null);
        }
        if (audioDisposition != "source-pinned")
            throw new InvalidDataException("Unknown Classic cab control-audio declaration.");
        var audio = ReadClassicCabAudio98(provider, interior, configHash, sound,
            member => files.TryGetProperty(member, out var hash) ? hash.GetString() : null, Read);
        return new(cab, attachment, mounted, controlsMetadata.Sha256, meshes, materials, newImages, audio);
    }

    private static PreparedClassicCabAudio98? ReadClassicElectricCabAudio98(string directory, JsonElement row,
        CabControlSources.Interior controls)
    {
        var original = row.GetProperty("sources").GetProperty("interior");
        var members = original.GetProperty("members");
        const string sound = "sound/";
        if (!members.TryGetProperty(sound + "cabin.txt", out _)) return null;
        var provider = PreparedLocalVehicleStore98.Kuid(original.GetProperty("kuid"));
        return ReadClassicCabAudio98(provider, controls.Kuid, controls.ConfigSha256, sound,
            member => members.TryGetProperty(member, out var hash) ? PreparedLocalVehicleStore98.Text(hash, "sha256") : null,
            (member, maximum) => PreparedElectricVehicle98.ReadMember(directory, row, "interior", member, maximum));
    }

    private static PreparedClassicCabAudio98 ReadClassicCabAudio98(SurveyorNativeKuid provider, string interior,
        string configHash, string sound, Func<string, string?> pin, Func<string, int, byte[]> read)
    {
        byte[] table = read(sound + "cabin.txt", 128 * 1024);
        var audioRows = new List<CabSoundSources.Row>();
        var samples = new Dictionary<string, CabSoundSources.Sample>(StringComparer.Ordinal);
        var waves = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (string line in new UTF8Encoding(false, true).GetString(table).TrimStart('\uFEFF').Split('\n'))
        {
            var tokens = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            // ANG1 reads up to three fields from each physical line with %s %s %s.
            if (tokens.Length < 3) continue;
            if (tokens[2].IndexOfAny(['/', '\\', ':']) >= 0)
                throw new InvalidDataException("Classic interior cabin.txt sound must refer to a local member.");
            string member = sound + tokens[2].ToLowerInvariant();
            string id = FormattableString.Invariant($"cab-local:{provider}:{tokens[2].ToLowerInvariant()}");
            audioRows.Add(new(tokens[0], tokens[1], id));
            if (samples.ContainsKey(id)) continue;
            string? hash = pin(member);
            if (!tokens[2].EndsWith(".wav", StringComparison.OrdinalIgnoreCase) || hash is null)
            {
                samples.Add(id, new(id, true, null, null));
                continue;
            }
            waves.Add(id, read(member, 16 * 1024 * 1024));
            samples.Add(id, new(id, false, member, hash));
        }
        return new(new(interior, configHash, audioRows, samples), PreparedLocalVehicleStore98.Hash(table), waves);
    }
}
