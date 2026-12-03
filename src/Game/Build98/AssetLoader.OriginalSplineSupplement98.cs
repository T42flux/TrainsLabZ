using System.Text.Json;

namespace TrainzLab.Assets;

public static partial class AssetLoader
{
    internal const string OriginalSplineSupplement98 = "surveyor-splines98";

    internal static string? OriginalSplineSupplementDirectory98(string catalog)
    {
        string local = Path.Combine(catalog, OriginalSplineSupplement98);
        if (File.Exists(Path.Combine(local, "manifest.json"))) return local;

        // The alternate British context has independent stock IDs. Its
        // supplement can use the identical package stored under the main root.
        if (Directory.GetParent(catalog) is not { } context ||
            BuiltInSurveyorInstallation98(context.FullName) is not { } installation)
            return null;
        string shared = Path.Combine(installation, "catalog", OriginalSplineSupplement98);
        return File.Exists(Path.Combine(shared, "manifest.json")) ? shared : null;
    }

    internal static string? BuiltInSurveyorInstallation98(string assets)
    {
        var context = new DirectoryInfo(assets);
        return context is { Name: "british-builtin", Parent: { Name: "surveyor-contexts", Parent: { } installation } }
            ? installation.FullName : null;
    }

    private static void LoadOriginalSplineSupplement98(string catalog, List<MaterialData> materials,
        List<MeshData> meshes, Dictionary<string, TextureImage> textures,
        Dictionary<string, SplineAssetInfo> splines)
    {
        if (OriginalSplineSupplementDirectory98(catalog) is not { } directory) return;
        string manifest = Path.Combine(directory, "manifest.json");
        string packageCatalog = Path.GetDirectoryName(directory)!;

        using var document = JsonDocument.Parse(File.ReadAllBytes(manifest));
        var addedMaterials = ParseMaterials(document.RootElement.GetProperty("materials"));
        var (addedMeshes, _) = LoadCatalogMeshes(directory, "meshes.bin");
        if (addedMeshes.Any(mesh => (uint)mesh.MaterialId >= (uint)addedMaterials.Count))
            throw new InvalidDataException("Original spline supplement has an invalid material reference.");

        int materialStart = materials.Count;
        foreach (var material in addedMaterials)
            materials.Add(new()
            {
                Id = materials.Count, Name = material.Name, Texture = material.Texture,
                BaseColor = material.BaseColor, DoubleSided = material.DoubleSided
            });

        var addedSplines = LoadSplineAssets(packageCatalog, addedMeshes.Count, materials, directory, meshes.Count);
        var pending = materials.Skip(materialStart).ToList();
        string texturePrefix = OriginalSplineSupplement98 + "/textures/";
        if (pending.Any(m => m.Texture is not { } texture ||
            !texture.StartsWith(texturePrefix, StringComparison.Ordinal) ||
            texture.Length != texturePrefix.Length + 64 + 4 ||
            !texture.EndsWith(".png", StringComparison.Ordinal) ||
            texture.AsSpan(texturePrefix.Length, 64).IndexOfAnyExcept("0123456789abcdef") >= 0))
            throw new InvalidDataException("Original spline supplement has an invalid texture path.");
        pending.RemoveAll(material => textures.ContainsKey(material.Texture!));
        foreach (var (name, image) in LoadTextures(packageCatalog, pending))
        {
            if (image.SourcePngSha256922 != Path.GetFileNameWithoutExtension(name))
                throw new InvalidDataException("Original spline supplement texture digest differs.");
            textures.Add(name, image);
        }

        foreach (var mesh in addedMeshes)
            meshes.Add(new()
            {
                Name = mesh.Name, MaterialId = materialStart + mesh.MaterialId,
                Vertices = mesh.Vertices, Indices = mesh.Indices,
                AabbMin = mesh.AabbMin, AabbMax = mesh.AabbMax
            });
        foreach (var (key, spline) in addedSplines)
            splines.TryAdd(key, spline);
    }
}
