using System.Text.Json;

namespace TrainzLab.Assets;

/// <summary>The shared original model catalogue without a route or simulation.
/// Railyard previews use the very same mesh/material decoder as normal play.</summary>
public sealed record VisualCatalog(string AssetsDir, string CatalogDir,
    List<MeshData> Meshes, List<MaterialData> Materials, List<string> Strings)
{
    internal Dictionary<string, TextureImage> PreparedTextures98 { get; } = new(StringComparer.Ordinal);
}

public static partial class AssetLoader
{
    public static VisualCatalog LoadVisualCatalog(string assetsDir)
    {
        string root = Path.GetFullPath(assetsDir);
        using var manifest = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(root, "manifest.json")));
        string path = Path.GetFullPath(Path.Combine(root, manifest.RootElement.GetProperty("catalog").GetString()!));
        if (!path.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Visual catalogue escapes the assets directory.");
        string dir = Path.GetDirectoryName(path)!;
        using var catalog = JsonDocument.Parse(File.ReadAllBytes(path));
        var materials = ParseMaterials(catalog.RootElement.GetProperty("materials"));
        var (meshes, strings) = LoadCatalogMeshes(dir, catalog.RootElement.GetProperty("meshes").GetString()!);
        foreach (var mesh in meshes)
            if (mesh.MaterialId < 0 || mesh.MaterialId >= materials.Count || mesh.Name.Length == 0)
                throw new InvalidDataException("Invalid visual catalogue mesh identity: " + mesh.Name);
        return new(root, dir, meshes, materials, strings);
    }

    public static Dictionary<string, TextureImage> LoadVisualTextures(VisualCatalog catalog,
        IEnumerable<int> materialIds)
    {
        var materials = materialIds.Distinct().Select(id => catalog.Materials[id]).ToList();
        var images = LoadTextures(catalog.CatalogDir, materials.Where(material =>
            material.Texture is null || !catalog.PreparedTextures98.ContainsKey(material.Texture)).ToList());
        foreach (var material in materials)
            if (material.Texture is { } path && catalog.PreparedTextures98.TryGetValue(path, out var image))
                images.TryAdd(path, image);
        return images;
    }
}
