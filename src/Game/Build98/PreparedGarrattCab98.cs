using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

internal sealed record PreparedGarrattCab98(CabCatalogue Interior, VehicleRenderAttachments.Vehicle Attachments,
    CabControlSources.Interior Controls, IReadOnlyList<MeshData> Meshes, IReadOnlyList<MaterialData> Materials,
    IReadOnlyDictionary<string, TextureImage> NewTextures, GarrattCabNamedSound98 Sound)
{
    internal const string ManifestName = "cab.json";
    internal const string CabSha256 = "e73e991eee754ba667b66fcf99a8707a943bc9c5c6e582fec90aa426df154f88";
    internal const string ConfigSha256 = "3f0db33e0bcba653dc5731018cf639aea3ef1135d743ace959779d266d4eb916";
    internal const string ScriptSha256 = "5a00d3cf509e2f32a301a6e0ec3e04988f23cc4922c3b4341c361e7a8ea5e48e";
    internal const string ClassName = "SteamCabinwithFireman";
    internal const string InteriorKuid = "44700:55422";
}

public static partial class AssetLoader
{
    private static PreparedGarrattCab98? LoadGarrattCab98(string directory, JsonElement bodyManifest,
        string vehicleKey, int meshBase, int materialBase, IReadOnlyDictionary<string, TextureImage> textures,
        IReadOnlyDictionary<string, TextureImage> bodyTextures)
    {
        string root = Path.Combine(directory, "cab-sidecar");
        string manifestPath = Path.Combine(root, PreparedGarrattCab98.ManifestName);
        if (!File.Exists(manifestPath)) return null;
        try
        {
            using var document = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(manifestPath,
                256 * 1024, PreparedGarrattCab98.CabSha256));
            var row = document.RootElement;
            var source = row.GetProperty("source");
            string member = PreparedLocalVehicleStore98.Text(row, "mesh");
            string original = Path.Combine(root, "original", "interior");
            var config = new SurveyorNativeConfig(PreparedLocalVehicleStore98.Read(Path.Combine(original, "config.chump"),
                64 * 1024, PreparedGarrattCab98.ConfigSha256));
            var body = PreparedElectricVehicle98.ReadConfig(directory, bodyManifest, "body");
            if (PreparedLocalVehicleStore98.Text(row, "schema") != "trainzlab-garratt-cab-preparation/1" ||
                body.ReadKuid("kuid") != PreparedLocalVehicleStore98.Kuid(row.GetProperty("body")) ||
                body.ReadKuid("interior") != PreparedLocalVehicleStore98.Kuid(row.GetProperty("requestedCab")) ||
                config.ReadKuid("kuid") != PreparedLocalVehicleStore98.Kuid(row.GetProperty("cab")) ||
                config.ReadText("kind") != "interior" || config.ReadText("class") != PreparedGarrattCab98.ClassName ||
                config.ReadText("script") != "steamcabinfireman" || PreparedElectricVehicle98.Number(config, "cameradefault") != 0)
                throw new InvalidDataException("The exact TS12 Garratt interior or its source link changed.");
            _ = PreparedLocalVehicleStore98.Read(Path.Combine(original, "steamcabinfireman.gs"),
                64 * 1024, PreparedGarrattCab98.ScriptSha256);
            _ = PreparedLocalVehicleStore98.Read(Path.Combine(original, member), 4 * 1024 * 1024,
                PreparedLocalVehicleStore98.Text(row, "sourceMeshSha256"));
            _ = PreparedLocalVehicleStore98.Read(Path.Combine(root, "meshes.bin"), 4 * 1024 * 1024,
                PreparedLocalVehicleStore98.Text(row, "meshesSha256"));
            var (localMeshes, _) = LoadCatalogMeshes(root, "meshes.bin");
            var materialRows = row.GetProperty("materials");
            var localMaterials = ParseMaterials(materialRows);
            var needed = localMaterials.Concat(PreparedGarrattVehicle98.ReflectionMaps(row)).ToArray();
            if (localMeshes.Any(mesh => (uint)mesh.MaterialId >= (uint)localMaterials.Count || mesh.Vertices.Any(v => !float.IsFinite(v))) ||
                needed.Any(material => !LocalTexturePath98(material.Texture)))
                throw new InvalidDataException("Invalid Garratt cab mesh or material binding.");
            var images = LoadTextures(root, needed.Where(material => !textures.ContainsKey(material.Texture!) &&
                !bodyTextures.ContainsKey(material.Texture!)).ToList(), "addons/");
            foreach (var (path, image) in images)
                if (image.SourcePngSha256922 != Path.GetFileNameWithoutExtension(path))
                    throw new InvalidDataException("Garratt cab texture digest differs.");
            var known = new Dictionary<string, TextureImage>(StringComparer.Ordinal);
            foreach (var material in needed)
            {
                string path = material.Texture!;
                if (images.TryGetValue(path, out var image) || bodyTextures.TryGetValue(path, out image) ||
                    textures.TryGetValue(path, out image)) known.TryAdd(path, image);
                else throw new InvalidDataException("The Garratt cab is missing its authored texture.");
            }

            var meshes = localMeshes.Select(mesh => new MeshData { Name = mesh.Name, MaterialId = materialBase + mesh.MaterialId,
                Vertices = mesh.Vertices, Indices = mesh.Indices, AabbMin = mesh.AabbMin, AabbMax = mesh.AabbMax }).ToArray();
            var materials = localMaterials.Select(material => new MaterialData { Id = materialBase + material.Id,
                Name = material.Name, Texture = material.Texture, BaseColor = material.BaseColor, DoubleSided = material.DoubleSided,
                InstalledSceneryFinish98 = PreparedGarrattVehicle98.Finish(materialRows[material.Id], known, images) }).ToArray();
            var parts = new List<CabPartData>();
            var partControls = new Dictionary<int, string>();
            foreach (var part in row.GetProperty("parts").EnumerateArray())
            {
                int mesh = part.GetProperty("meshId").GetInt32();
                string name = PreparedLocalVehicleStore98.Text(part, "mesh");
                float opacity = PreparedLocalVehicleStore98.Number(part.GetProperty("railyard").GetProperty("opacity"));
                if ((uint)mesh >= meshes.Length || meshes[mesh].Name != name || opacity is < 0 or > 1 ||
                    part.GetProperty("parent").ValueKind != JsonValueKind.Null)
                    throw new InvalidDataException("Garratt cab mesh part differs from its original static slot.");
                parts.Add(new CabPartData { MeshId = meshBase + mesh, Name = name, Source = member, Local = Matrix4.Identity,
                    Material = materials[meshes[mesh].MaterialId - materialBase].Name, Opacity = opacity });
                partControls.Add(meshBase + mesh, "default");
            }
            if (parts.Count != 14 || row.GetProperty("defaultCamera").GetInt32() != 0)
                throw new InvalidDataException("Garratt cab has a different authored slot or camera extent.");
            var camera = row.GetProperty("cameraTrainz").EnumerateArray().Select(PreparedLocalVehicleStore98.Number).ToArray();
            if (camera.Length != 5) throw new InvalidDataException("Invalid original Garratt camera.");
            var cab = new CabCatalogue
            {
                AssetKuid = PreparedGarrattCab98.InteriorKuid, AssetKind = "interior", AssetFilename = member,
                SourceArchive = PreparedLocalVehicleStore98.Text(source, "archive"),
                SourceArchiveSha256 = PreparedLocalVehicleStore98.Text(source, "archiveSha256"), SourceDir = ARCHIVE_PATH,
                SourceEntryCount = source.GetProperty("members").EnumerateObject().Count(), MainMesh = member,
                CameraEntry = "camera0", EyeLocal = new(camera[0], camera[2], -camera[1]),
                CameraYawRad = camera[3], CameraPitchRad = camera[4], Parts = parts,
                AttachmentPointCount = row.GetProperty("attachmentCount").GetInt32(), UnresolvedTextureCount = 0,
                VertexCount = meshes.Sum(mesh => mesh.VertexCount), TriangleCount = meshes.Sum(mesh => mesh.TriangleCount)
            };
            var bodyLevels = bodyManifest.GetProperty("bodyLevels");
            var high = bodyLevels[bodyLevels.GetArrayLength() - 1];
            var mounts = PreparedElectricVehicle98.CabMounts(directory, body, vehicleKey,
                PreparedLocalVehicleStore98.Text(high, "source"), PreparedLocalVehicleStore98.Text(high, "sourceMeshSha256"));
            if (!mounts.Frames.ContainsKey("a.cabfront") || !mounts.Frames.ContainsKey("a.cabback"))
                throw new InvalidDataException("The Garratt source body has incomplete cab mounting frames.");
            var controls = new CabControlSources.Interior(cab.AssetKuid, "steamcabinfireman", PreparedGarrattCab98.ClassName,
                new Dictionary<string, CabControlSources.Control>(StringComparer.Ordinal), partControls, PreparedGarrattCab98.ConfigSha256);
            var sound = GarrattCabNamedSound98.Read(original, source.GetProperty("members"));
            return new(cab, mounts, controls, meshes, materials, images, sound);
        }
        catch (Exception error) when (PreparedLocalVehicleStore98.DataError(error))
        {
            Console.Error.WriteLine($"Prepared Garratt cab: {error.Message}");
            return null;
        }
    }

    private const string ARCHIVE_PATH = "hash-94/kuid2 44700 55422 3";
}
