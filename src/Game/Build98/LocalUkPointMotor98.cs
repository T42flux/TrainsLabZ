using System.Security.Cryptography;
using System.Text.Json;
using OpenTK.Mathematics;

namespace TrainzLab.Assets
{
    public static partial class AssetLoader
    {
        internal sealed record LocalPointMotorPart98(MeshData Mesh, MaterialData Material, TextureImage Texture);

        internal static LocalPointMotorPart98[] ReadLocalUkPointMotor98(string directory)
        {
            byte[] manifest = File.ReadAllBytes(Path.Combine(directory, "manifest.json"));
            const string expectedManifest = "01dd4be54db1e3a996f2dae4d3862a160f191f0c15add1cc4e45fda390370a28";
            if (!Convert.ToHexString(SHA256.HashData(manifest)).Equals(expectedManifest, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Local UK Point Motor catalogue manifest differs.");
            using var document = JsonDocument.Parse(manifest);
            var root = document.RootElement;
            foreach (var entry in root.GetProperty("payloadSha256").EnumerateObject())
            {
                var path = Path.Combine(directory, entry.Name);
                using var input = File.OpenRead(path);
                if (!Convert.ToHexString(SHA256.HashData(input)).Equals(entry.Value.GetString(), StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException($"Local UK Point Motor payload differs: {entry.Name}");
            }
            var materials = ParseMaterials(root.GetProperty("materials"));
            string meshFile = root.GetProperty("meshes").GetString()!;
            var payload = root.GetProperty("payloadSha256");
            var (meshes, _) = LoadCatalogMeshes(directory, meshFile, retainIdentity: true);
            if (meshes.Count != 3 || materials.Count != 3 ||
                !string.Equals(LoadedMeshDigest98(meshes, Path.Combine(directory, meshFile)),
                    payload.GetProperty(meshFile).GetString(), StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Decoded UK Point Motor mesh catalogue differs.");
            var textures = LoadTextures(directory, materials);
            foreach (var (name, texture) in textures)
                if (!string.Equals(texture.SourcePngSha256922, payload.GetProperty(name).GetString(), StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Decoded UK Point Motor texture differs: " + name);
            return meshes.Select(mesh => new LocalPointMotorPart98(mesh, materials[mesh.MaterialId],
                textures[materials[mesh.MaterialId].Texture!])).ToArray();
        }
    }
}

namespace TrainzLab.Engine
{
    using TrainzLab.Assets;

    public sealed partial class Scene
    {
        private HashSet<int>? AddLocalUkPointMotorBatches98(SceneAssets assets, float[] yaws, bool sourceFacing, bool stream)
        {
            if (!OperatingSystem.IsWindows() || EditorLoad94 || SurveyorScenery is not null || !sourceFacing ||
                assets.MapId != NativeRouteContent111.Rosworth || assets.NativeCompletion93 is not null ||
                assets.NativeRemainingPlan93 is not null ||
                Environment.GetEnvironmentVariable("TRAINZLAB_LOCAL_UK_POINT_MOTOR98") is not { Length: > 0 } directory)
                return null;

            Dictionary<int, Matrix4> transforms;
            AssetLoader.LocalPointMotorPart98[] parts;
            try
            {
                transforms = ReadLocalUkPointMotorTransforms98(assets, yaws);
                parts = AssetLoader.ReadLocalUkPointMotor98(directory);
            }
            catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
            {
                Console.WriteLine("local UK Point Motor: using QR fallback, " + error.Message);
                return null;
            }

            var models = transforms.Values.ToArray();
            foreach (var part in parts)
            {
                var texture = new Texture(part.Texture, deferGpuUpload: true);
                _textures.Add(texture);
                if (!stream) texture.EnsureGpuUpload();
                var mesh = part.Mesh;
                var material = new SceneMaterial
                {
                    Id = Materials.Count, Name = mesh.Name, Texture = texture,
                    BaseColor = part.Material.BaseColor, DoubleSided = part.Material.DoubleSided,
                };
                Materials.Add(material);
                var min = new Vector3[models.Length];
                var max = new Vector3[models.Length];
                for (int i = 0; i < models.Length; i++)
                    (min[i], max[i]) = TransformAabb(mesh.AabbMin, mesh.AabbMax, models[i]);
                SceneryBatches.Add(new SceneryBatch
                {
                    Mesh = new InstancedMesh(mesh.Vertices, mesh.Indices, MeshData.VertexStrideFloats, models.Length, stream),
                    Material = material, Models = models, WorldMin = min, WorldMax = max, MeshName = mesh.Name,
                });
            }
            Console.WriteLine($"local UK Point Motor: {models.Length} original placements, {parts.Length} source material batches");
            return transforms.Keys.ToHashSet();
        }

        private static Dictionary<int, Matrix4> ReadLocalUkPointMotorTransforms98(SceneAssets assets, float[] yaws)
        {
            string map = Path.Combine(assets.AssetsDir, "maps", assets.MapId);
            byte[] source = File.ReadAllBytes(Path.Combine(map, "source_attachments.json"));
            const string expectedSource = "9e9bb032aab15a5aa897affbed5e1e856f6b5ea9c5829f7c8ea0c3217a68675e";
            if (!Convert.ToHexString(SHA256.HashData(source)).Equals(expectedSource, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Rosworth point motor source attachments differ.");
            using var document = JsonDocument.Parse(source);
            var transforms = new Dictionary<int, Matrix4>();
            foreach (var row in document.RootElement.GetProperty("instances").EnumerateArray())
            {
                if (row.GetProperty("tag").GetString() != "bOnj" || row.GetProperty("kuid").GetString() != "67906:24166")
                    continue;
                if (row.GetProperty("renderAssetKuid").GetString() != "46415:28155" ||
                    row.GetProperty("replacementAuthorization").GetString() != "explicit-user-authorized-existing-port-motor")
                    throw new InvalidDataException("Rosworth point motor replacement admission differs.");
                var position = row.GetProperty("resolvedPosition");
                int index = row.GetProperty("placementIndices")[0].GetInt32();
                var original = assets.Placements[index];
                if (original.MeshId != 298 || !original.SourceAttached || original.Name != row.GetProperty("assetName").GetString())
                    throw new InvalidDataException("Rosworth point motor original render slot differs.");
                var neutral = new Vector3(position[0].GetSingle(), position[1].GetSingle(), position[2].GetSingle());
                var transform = Matrix4.CreateRotationY(MathHelper.DegreesToRadians(yaws[index])) * Matrix4.CreateTranslation(neutral);
                transforms.Add(index, transform);
            }
            if (transforms.Count != 95)
                throw new InvalidDataException("Rosworth point motor population differs.");
            return transforms;
        }
    }
}
