using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

internal enum WorldFinishMode { Reflective = 1, Gloss = 2, ClassicDirectSpecular = 3 }

internal sealed record WorldMaterialFinish97f12(
    WorldFinishMode Mode, TextureImage? Map, float Amount, Vector4 SpecularAndPower)
{
    public static Dictionary<int, WorldMaterialFinish97f12> Load(SceneAssets assets)
        => Load(assets.AssetsDir, assets.Meshes, assets.Materials);

    public static Dictionary<int, WorldMaterialFinish97f12> Load(string? assetsDir,
        IReadOnlyList<MeshData> meshes, IReadOnlyList<MaterialData> materials, bool includeWorldOverlay = true)
    {
        var result = new Dictionary<int, WorldMaterialFinish97f12>();
        foreach (var material in materials)
            if (material.InstalledSceneryFinish98 is { } finish)
                result.Add(material.Id, finish);
        if (string.IsNullOrEmpty(assetsDir)) return result;
        string catalog = Path.Combine(assetsDir, "catalog");
        var maps = new Dictionary<string, TextureImage>(StringComparer.Ordinal);
        Read("railyard-materials74.json", "trainzlab-original-railyard-materials/2");
        if (includeWorldOverlay)
        {
            Read("world-materials97f12/manifest.json", "trainzlab-original-world-materials/1");
            Read("world-materials98/manifest.json", "trainzlab-original-world-materials/1");
        }
        return result;

        void Read(string file, string schema)
        {
            string path = Path.Combine(catalog, file);
            if (!File.Exists(path)) return;
            using var document = JsonDocument.Parse(File.ReadAllBytes(path));
            if (document.RootElement.GetProperty("schema").GetString() != schema)
                throw new InvalidDataException("Unsupported original material finish: " + file);
            foreach (var row in document.RootElement.GetProperty("parts").EnumerateArray())
            {
                string name = row.GetProperty("material").GetString()!;
                WorldFinishMode mode;
                if (name.EndsWith("m.reflect", StringComparison.OrdinalIgnoreCase)) mode = WorldFinishMode.Reflective;
                else if (name.EndsWith("m.gloss", StringComparison.OrdinalIgnoreCase)) mode = WorldFinishMode.Gloss;
                else continue;

                int meshId = row.GetProperty("meshId").GetInt32();
                if ((uint)meshId >= meshes.Count)
                    throw new InvalidDataException("Original material finish mesh is missing: " + name);
                int id = meshes[meshId].MaterialId;
                if ((uint)id >= materials.Count || materials[id].Name != name)
                    throw new InvalidDataException("Original material finish identity differs: " + name);

                Vector4 specularAndPower = Vector4.Zero;
                // Older overlay rows for imported stock carry the map without MATL terms.
                if (row.TryGetProperty("terms", out var terms))
                {
                    var specular = terms.GetProperty("specular");
                    // Original MATL reader 0x2d9d60 supplies RGB and specPower verbatim.
                    specularAndPower = new Vector4(specular[0].GetSingle(), specular[1].GetSingle(),
                        specular[2].GetSingle(), terms.GetProperty("shininess").GetSingle());
                }
                var finish = new WorldMaterialFinish97f12(mode, null, 0, specularAndPower);
                foreach (var binding in row.GetProperty("textures").EnumerateArray())
                {
                    if (binding.GetProperty("type").GetInt32() != 9 ||
                        !binding.TryGetProperty("runtimePath", out var runtimePath)) continue;
                    string relative = runtimePath.GetString()!;
                    string hash = binding.GetProperty("pngSha256").GetString()!;
                    int width = binding.GetProperty("width").GetInt32();
                    int height = binding.GetProperty("height").GetInt32();
                    if (!maps.TryGetValue(relative, out var map))
                    {
                        map = new TextureImage
                        {
                            Path = relative, Width = width, Height = height, Rgba = Array.Empty<byte>(),
                            SourcePngPath922 = Path.Combine(catalog, relative), SourcePngSha256922 = hash,
                        };
                        map.ReleaseReconstructiblePixels922();
                        maps.Add(relative, map);
                    }
                    if (map.Width != width || map.Height != height || map.SourcePngSha256922 != hash)
                        throw new InvalidDataException("Conflicting environment map identity: " + relative);

                    var mappedFinish = new WorldMaterialFinish97f12(
                        mode, map, binding.GetProperty("amount").GetSingle(), specularAndPower);
                    if (finish.Map is not null && finish != mappedFinish)
                        throw new InvalidDataException("Conflicting original reflection maps: " + name);
                    finish = mappedFinish;
                }
                if (result.TryGetValue(id, out var prior))
                {
                    if (prior.Mode != finish.Mode ||
                        (prior.SpecularAndPower != Vector4.Zero && finish.SpecularAndPower != Vector4.Zero &&
                            prior.SpecularAndPower != finish.SpecularAndPower) ||
                        (prior.Map is not null && finish.Map is not null &&
                            (prior.Map != finish.Map || prior.Amount != finish.Amount)))
                        throw new InvalidDataException("Conflicting original material finishes: " + name);
                    finish = new WorldMaterialFinish97f12(mode, prior.Map ?? finish.Map,
                        prior.Map is not null ? prior.Amount : finish.Amount,
                        prior.SpecularAndPower != Vector4.Zero ? prior.SpecularAndPower : finish.SpecularAndPower);
                }
                result[id] = finish;
            }
        }
    }
}
