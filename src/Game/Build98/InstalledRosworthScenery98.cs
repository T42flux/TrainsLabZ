#if TRAINZLAB_SURVEYOR_90S1
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Engine;

namespace TrainzLab.Assets;

public static partial class AssetLoader
{
    private static void LoadRosworthCatalogueContext98(string assets, LocalKuidAddons98 loaded,
        List<MaterialData> materials, List<MeshData> meshes, Dictionary<string, TextureImage> textures,
        Dictionary<string, SplineAssetInfo> splines)
    {
        string current = Path.GetFullPath(assets);
        var parent = Directory.GetParent(Path.TrimEndingDirectorySeparator(current));
        if (parent is not { Name: "surveyor-contexts", Parent: { } package }) return;
        string catalogue = Path.Combine(package.FullName, "catalog");
        string root = Path.Combine(catalogue, "surveyor-rosworth-scenery98");
        if (!File.Exists(Path.Combine(root, "materials.json"))) return;
        loaded.RosworthMeshOffset98 = LoadPortableCatalogueGeometry98(catalogue, root, materials, meshes, textures, out int count);
        foreach (var (key, spline) in LoadSplineAssets(catalogue, count, materials, root, loaded.RosworthMeshOffset98))
            splines.TryAdd(key, spline);
        string scenery = Path.Combine(catalogue, "surveyor-context-scenery98");
        if (File.Exists(Path.Combine(scenery, "materials.json")))
            loaded.ContextSceneryMeshOffset98 = LoadPortableCatalogueGeometry98(catalogue, scenery, materials, meshes, textures, out _);
    }

    private static int LoadPortableCatalogueGeometry98(string catalogue, string root, List<MaterialData> materials,
        List<MeshData> meshes, Dictionary<string, TextureImage> textures, out int count) =>
        ReadPortableCatalogueGeometry98(catalogue, root, materials, meshes, textures, out count, readClassicLighting: false);

    private static int ReadPortableCatalogueGeometry98(string catalogue, string root, List<MaterialData> materials,
        List<MeshData> meshes, Dictionary<string, TextureImage> textures, out int count, bool readClassicLighting)
    {
        string manifest = Path.Combine(root, "materials.json");
        using var document = JsonDocument.Parse(File.ReadAllBytes(manifest));
        string textureManifest = Path.Combine(root, "textures.json");
        using var sources = File.Exists(textureManifest) ? JsonDocument.Parse(File.ReadAllBytes(textureManifest)) : null;
        var materialTable = document.RootElement;
        if (materialTable.ValueKind == JsonValueKind.Object)
            materialTable = materialTable.GetProperty("materials");
        var local = ParseMaterials(materialTable);
        var lighting = readClassicLighting ? ClassicSceneryLighting98.ReadRows(materialTable, local, "track") : null;
        var authoredFinishes = ReadClassicMeshFinishes98(materialTable, local);
        var (parts, _) = LoadCatalogMeshes(root, "meshes.bin");
        if (local.Count == 0 || parts.Count == 0 ||
            parts.Any(mesh => (uint)mesh.MaterialId >= (uint)local.Count))
            throw new InvalidDataException("Invalid Rosworth Surveyor catalogue geometry.");

        string glossPath = Path.Combine(root, "gloss.json");
        using var gloss = File.Exists(glossPath) ? JsonDocument.Parse(File.ReadAllBytes(glossPath)) : null;
        var finishes = new Dictionary<int, (string Map, float Amount, Vector4 Terms)>();
        if (gloss is not null)
            foreach (var row in gloss.RootElement.EnumerateArray())
            {
                int id = row.GetProperty("materialId").GetInt32();
                string map = row.GetProperty("map").GetString()!;
                var specular = row.GetProperty("specular");
                if ((uint)id >= (uint)local.Count || local[id].Name != row.GetProperty("name").GetString() ||
                    !local[id].Name.EndsWith("m.gloss", StringComparison.OrdinalIgnoreCase) ||
                    specular.GetArrayLength() != 3)
                    throw new InvalidDataException("Invalid original portable gloss material identity.");
                var terms = new Vector4(specular[0].GetSingle(), specular[1].GetSingle(),
                    specular[2].GetSingle(), row.GetProperty("shininess").GetSingle());
                float amount = row.GetProperty("amount").GetSingle();
                if (!float.IsFinite(terms.X) || !float.IsFinite(terms.Y) || !float.IsFinite(terms.Z) ||
                    !float.IsFinite(terms.W) || !float.IsFinite(amount) || authoredFinishes.ContainsKey(id) ||
                    !finishes.TryAdd(id, (map, amount, terms)))
                    throw new InvalidDataException("Invalid original portable gloss material terms.");
            }
        foreach (string texture in local.Select(material => material.Texture!)
            .Concat(finishes.Values.Select(finish => finish.Map))
            .Concat(authoredFinishes.Values.Select(finish => finish.Map)).Distinct(StringComparer.Ordinal))
        {
            if (!LocalTexturePath98(texture))
                throw new InvalidDataException("Invalid Rosworth Surveyor catalogue texture key.");
            if (textures.ContainsKey(texture)) continue;
            string relative = sources is null ? texture["addons/".Length..] :
                sources.RootElement.GetProperty(texture).GetString()!;
            if (!relative.StartsWith("textures/", StringComparison.Ordinal) ||
                relative["textures/".Length..] != Path.GetFileName(relative) ||
                !relative.EndsWith(".png", StringComparison.Ordinal))
                throw new InvalidDataException("Invalid Rosworth Surveyor texture source.");
            string file = Path.Combine(sources is null ? root : catalogue, relative);
            var image = AdmitTexture924(texture, file);
            if (Path.GetFileNameWithoutExtension(texture) != image.Sha256)
                throw new InvalidDataException("Rosworth Surveyor texture differs from its source.");
            var decoded = new TextureImage
            {
                Path = texture, Width = image.Width, Height = image.Height, Rgba = [],
                HasAlpha = image.HasAlpha, SourcePngPath922 = file, SourcePngSha256922 = image.Sha256
            };
            decoded.ReleaseReconstructiblePixels922();
            textures.Add(texture, decoded);
        }

        int meshOffset = meshes.Count;
        int materialOffset = materials.Count;
        foreach (var mesh in parts)
            meshes.Add(new MeshData
            {
                Name = mesh.Name, MaterialId = materialOffset + mesh.MaterialId,
                Vertices = mesh.Vertices, Indices = mesh.Indices, AabbMin = mesh.AabbMin, AabbMax = mesh.AabbMax
            });
        foreach (var material in local)
            materials.Add(new MaterialData
            {
                Id = materials.Count, Name = material.Name, Texture = material.Texture,
                BaseColor = material.BaseColor, DoubleSided = material.DoubleSided,
                UnlitAlphaSurface98 = material.UnlitAlphaSurface98,
                ClassicLighting98 = lighting is not null && lighting.TryGetValue(material.Id, out var terms) ? terms : null,
                InstalledSceneryFinish98 = authoredFinishes.TryGetValue(material.Id, out var authored)
                    ? authored.Bind(textures[authored.Map])
                    : finishes.TryGetValue(material.Id, out var finish)
                        ? new(WorldFinishMode.Gloss, textures[finish.Map], finish.Amount, finish.Terms) : null
            });

        count = parts.Count;
        return meshOffset;
    }
}
#endif
