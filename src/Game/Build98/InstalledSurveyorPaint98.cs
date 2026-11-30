using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

public static partial class AssetLoader
{
    private static void LoadInstalledSurveyorPaint98(string assets, LocalKuidAddons98 loaded,
        List<MaterialData> materials, Dictionary<string, TextureImage> textures, GroundData? ground)
    {
        if (ground is null || ground.Palette.Count == 0) return;
        string root = Path.Combine(assets, "catalog", "surveyor-paint98");
        string package = assets;
        if (Directory.GetParent(Path.TrimEndingDirectorySeparator(assets)) is { Name: "surveyor-contexts", Parent: { } parent })
        {
            package = parent.FullName;
            root = Path.Combine(package, "catalog", "surveyor-paint98");
        }
        string manifest = Path.Combine(root, "manifest.json");
        if (!File.Exists(manifest)) return;

        using var document = JsonDocument.Parse(File.ReadAllBytes(manifest));
        var source = document.RootElement;
        if (source.GetProperty("schema").GetString() != "trainzlab-installed-surveyor-paint/1")
            throw new InvalidDataException("Unsupported installed Surveyor paint pack.");
        var first = textures[ground.Palette[0]];
        var prepared = (BlankRouteGround97f1.Available(assets, "new-route") ??
            (package == assets ? null : BlankRouteGround97f1.Available(package, "new-route")) ?? [])
            .Where(row => (uint)row.MaterialId < (uint)materials.Count &&
                materials[row.MaterialId].Texture == row.Texture &&
                textures.TryGetValue(row.Texture, out var image) && image.Width == first.Width && image.Height == first.Height)
            .Select(row => new SurveyorNativeKuid(row.Content, row.Packed)).ToHashSet();
        var names = new Dictionary<SurveyorNativeKuid, string>();
        var pending = new List<(SurveyorNativeKuid Key, string Name, string Texture)>();
        foreach (var row in source.GetProperty("entries").EnumerateArray())
        {
            var key = new SurveyorNativeKuid(row.GetProperty("content").GetUInt32(), row.GetProperty("packed").GetUInt32());
            string name = row.GetProperty("name").GetString() ?? "";
            if (key.IsNullResource97f11 || string.IsNullOrWhiteSpace(name) || !names.TryAdd(key, name))
                throw new InvalidDataException("Invalid installed paint identity " + key);
            if (!row.TryGetProperty("texture", out var value)) continue;
            string? texture = value.GetString();
            if (!LocalTexturePath98(texture))
                throw new InvalidDataException("Invalid installed paint texture for " + key);
            if (!prepared.Contains(key) && !loaded.Ground.ContainsKey(key) &&
                first.Width == row.GetProperty("width").GetInt32() && first.Height == row.GetProperty("height").GetInt32())
                pending.Add((key, name, texture!));
        }

        var missing = pending.Where(row => !textures.ContainsKey(row.Texture))
            .DistinctBy(row => row.Texture)
            .Select((row, index) => new MaterialData { Id = index, Name = row.Name, Texture = row.Texture }).ToList();
        var images = LoadTextures(root, missing, "addons/");
        foreach (var (texture, image) in images)
            if (image.Width != first.Width || image.Height != first.Height ||
                Path.GetFileNameWithoutExtension(texture) != image.SourcePngSha256922)
                throw new InvalidDataException("Installed paint image does not match its package identity: " + texture);

        var materialByTexture = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var (key, name, texture) in pending)
        {
            if (!materialByTexture.TryGetValue(texture, out int materialId))
            {
                materialId = materials.Count;
                materials.Add(new MaterialData { Id = materialId, Name = name, Texture = texture, BaseColor = Vector4.One });
                materialByTexture.Add(texture, materialId);
            }
            loaded.Ground.Add(key, new(key.ToString(), texture, materialId, key.Content, key.PackedUser));
        }
        foreach (var (texture, image) in images) textures.Add(texture, image);
        foreach (var (key, name) in names) loaded.GroundNames.TryAdd(key, name);
    }
}
