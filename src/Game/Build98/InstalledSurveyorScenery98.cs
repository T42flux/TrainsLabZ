using System.Security.Cryptography;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.ManagedS1;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

public static partial class AssetLoader
{
    private static void LoadInstalledSurveyorScenery98(string assets, LocalKuidAddons98 loaded,
        List<MaterialData> materials, List<MeshData> meshes, Dictionary<string, TextureImage> textures)
    {
        string root = Path.Combine(assets, "catalog", "surveyor-scenery98");
        if (!File.Exists(Path.Combine(root, "manifest.json")) &&
            Directory.GetParent(Path.TrimEndingDirectorySeparator(assets)) is { Name: "surveyor-contexts", Parent: { } package })
            root = Path.Combine(package.FullName, "catalog", "surveyor-scenery98");
        string manifest = Path.Combine(root, "manifest.json");
        if (!File.Exists(manifest)) return;

        using var document = JsonDocument.Parse(File.ReadAllBytes(manifest));
        var source = document.RootElement;
        if (source.GetProperty("schema").GetString() != "trainzlab-installed-surveyor-scenery/1")
            throw new InvalidDataException("Unsupported installed Surveyor scenery pack.");
        using (var stream = File.OpenRead(Path.Combine(root, "meshes.bin")))
            if (!Convert.ToHexString(SHA256.HashData(stream)).Equals(source.GetProperty("meshSha256").GetString(),
                    StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Surveyor scenery mesh bytes differ from the installed pack.");
        var localMaterials = ParseMaterials(source.GetProperty("materials"));
        var (localMeshes, _) = LoadCatalogMeshes(root, "meshes.bin");
        if (localMaterials.Count == 0 || localMaterials.Any(material => !LocalTexturePath98(material.Texture)) ||
            localMeshes.Count == 0 || localMeshes.Any(mesh => (uint)mesh.MaterialId >= (uint)localMaterials.Count))
            throw new InvalidDataException("Invalid Surveyor scenery mesh or material reference.");

        var entries = new Dictionary<SurveyorNativeKuid, SurveyorGlobalPalette97f10.Entry>();
#if TRAINZLAB_SURVEYOR_90S1
        var nightParts = new Dictionary<SurveyorNativeKuid, HashSet<int>>();
#endif
        foreach (var row in source.GetProperty("entries").EnumerateArray())
        {
            var id = row.GetProperty("kuid");
            if (id.GetArrayLength() != 3) throw new InvalidDataException("Expected a complete scenery KUID.");
            int user = id[0].GetInt32();
            uint version = id[2].GetUInt32();
            if (user is < -16777216 or > 16777215 || version > 127)
                throw new InvalidDataException("Scenery KUID is outside native bounds.");
            var key = new SurveyorNativeKuid(id[1].GetUInt32(), (unchecked((uint)user) & 0x1FFFFFF) | (version << 25));
            float yaw = row.GetProperty("rotationRadians").GetSingle();
            int[] parts = row.GetProperty("meshes").EnumerateArray().Select(part => part.GetInt32()).ToArray();
            if (key.IsNullResource97f11 || !float.IsFinite(yaw) || yaw < 0 || parts.Length == 0 ||
                parts.Any(part => (uint)part >= (uint)localMeshes.Count))
                throw new InvalidDataException("Invalid installed scenery asset: " + key);
#if TRAINZLAB_SURVEYOR_90S1
            if (row.TryGetProperty("nightMeshes", out var night))
            {
                var declared = night.EnumerateArray().Select(part => part.GetInt32()).ToHashSet();
                if (declared.Count == 0 || declared.Count >= parts.Length || !declared.IsSubsetOf(parts))
                    throw new InvalidDataException("Invalid installed scenery night parts.");
                nightParts.Add(key, declared.Select(part => meshes.Count + part).ToHashSet());
            }
#endif
            entries.Add(key, new(key, row.GetProperty("name").GetString() ?? key.ToString(),
                BitConverter.SingleToUInt32Bits(yaw), parts.Select(part => meshes.Count + part).ToArray()));
        }
        var images = LoadTextures(root, localMaterials.Where(material => !textures.ContainsKey(material.Texture!)).ToList(), "addons/");
        foreach (var (key, image) in images)
            if (Path.GetFileNameWithoutExtension(key) != image.SourcePngSha256922)
                throw new InvalidDataException("Surveyor scenery texture bytes differ from their installed identity: " + key);

        var finishes = new Dictionary<int, WorldMaterialFinish97f12>();
        if (source.TryGetProperty("finishes", out var originalFinishes))
            foreach (var row in originalFinishes.EnumerateArray())
            {
                int index = row.GetProperty("materialId").GetInt32();
                if ((uint)index >= (uint)localMaterials.Count ||
                    !localMaterials[index].Name.EndsWith("m.reflect", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Invalid installed reflective material identity.");
                string texture = localMaterials[index].Texture!;
                TextureImage map = images.TryGetValue(texture, out var addedImage) ? addedImage : textures[texture];
                var specular = row.GetProperty("specular");
                if (specular.GetArrayLength() != 3)
                    throw new InvalidDataException("Invalid installed reflective specular colour.");
                var terms = new Vector4(specular[0].GetSingle(), specular[1].GetSingle(),
                    specular[2].GetSingle(), row.GetProperty("shininess").GetSingle());
                float amount = row.GetProperty("amount").GetSingle();
                if (!float.IsFinite(amount) || !float.IsFinite(terms.X) || !float.IsFinite(terms.Y) ||
                    !float.IsFinite(terms.Z) || !float.IsFinite(terms.W) ||
                    !finishes.TryAdd(index, new(WorldFinishMode.Reflective, map, amount, terms)))
                    throw new InvalidDataException("Invalid installed reflective material terms.");
            }

        foreach (var mesh in localMeshes)
            meshes.Add(new MeshData
            {
                Name = mesh.Name, MaterialId = materials.Count + mesh.MaterialId, Vertices = mesh.Vertices,
                Indices = mesh.Indices, AabbMin = mesh.AabbMin, AabbMax = mesh.AabbMax
            });
        foreach (var material in localMaterials)
            materials.Add(new MaterialData
            {
                Id = materials.Count, Name = material.Name, Texture = material.Texture,
                BaseColor = material.BaseColor, DoubleSided = material.DoubleSided,
                InstalledSceneryFinish98 = finishes.GetValueOrDefault(material.Id)
            });
        foreach (var (key, image) in images) textures.Add(key, image);
        foreach (var (key, entry) in entries)
        {
            if (!loaded.Scenery.TryAdd(key, entry)) continue;
#if TRAINZLAB_SURVEYOR_90S1
            if (nightParts.TryGetValue(key, out var night))
            {
                var parts = entry.Meshes.Select(mesh => (mesh, meshes[mesh], Matrix4.Identity)).ToArray();
                var animations = entry.Meshes.Select(mesh => new SurveyorSceneryPart97f11(night.Contains(mesh),
                    Matrix4.Identity, null, 0, false)).ToArray();
                var resource = SurveyorS1Resource.FromScenePrototype97(key, entry.Name, entry.YawStep, parts, animations);
                resource.BindAnimatedParts97f11(animations);
                loaded.NightScenery98.Add(key, resource);
            }
#endif
        }
    }
}
