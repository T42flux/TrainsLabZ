using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Engine;

namespace TrainzLab.Assets;

public static partial class AssetLoader
{
    private static Dictionary<string, TextureImage>? LoadExternalRouteSplines98(string mapDirectory,
        string catalogue, JsonElement map, List<MaterialData> materials, List<MeshData> meshes,
        Dictionary<string, SplineAssetInfo> splines)
    {
        if (!map.TryGetProperty("externalSplineCatalogue98", out var declaration))
            return null;

        string directory = Path.Combine(mapDirectory, "external-spline-catalogue");
        string manifestPath = Path.Combine(directory, "manifest.json");
        string? expected = declaration.GetProperty("manifestSha256").GetString();
        UserSessionRegistry93.NoLinks(manifestPath);
        using var stream = File.OpenRead(manifestPath);
        if (stream.Length > 64 * 1024)
            throw new InvalidDataException("External route spline catalogue manifest is too large.");
        var manifest = new byte[checked((int)stream.Length)];
        stream.ReadExactly(manifest);
        if (Convert.ToHexString(SHA256.HashData(manifest)).ToLowerInvariant() != expected)
            throw new InvalidDataException("External route spline catalogue manifest has changed.");

        using var document = JsonDocument.Parse(manifest);
        var root = document.RootElement;
        var sourceRoute = map.GetProperty("sourceRoute");
        string? route = sourceRoute.ValueKind == JsonValueKind.Object
            ? sourceRoute.GetProperty("kuid").GetString() : sourceRoute.GetString();
        if (root.GetProperty("schema").GetString() != "trainzlab-external-spline-catalogue/1" ||
            root.GetProperty("routeKuid").GetString() != route ||
            root.GetProperty("trackSha256").GetString() != UserSessionSourceCoordinator93.HashFile(
                Path.Combine(mapDirectory, "authored_route.trk"), 64 * 1024 * 1024))
            throw new InvalidDataException("External spline catalogue belongs to a different route or track bank.");

        var members = root.GetProperty("members");
        RequireMember("materials.json", 2 * 1024 * 1024);
        RequireMember("meshes.bin", 64 * 1024 * 1024);
        RequireMember("spline_assets.json", 2 * 1024 * 1024);
        const string grounding = "source_spline_grounded.v1.json";
        if (members.TryGetProperty(grounding, out _))
            RequireMember(grounding, 64 * 1024);
        else if (File.Exists(Path.Combine(directory, grounding)))
            throw new InvalidDataException("External road grounding is absent from the catalogue manifest.");
        foreach (string optional in new[] { "textures.json", "gloss.json", "source_chunky_track.v1.json" })
            if (File.Exists(Path.Combine(directory, optional)))
                throw new InvalidDataException($"Unsupported external route spline catalogue member: {optional}.");

        // The portable reader reuses the original RGBA texture hash contract and
        // remaps local material and mesh IDs onto the current base catalogue.
        var images = new Dictionary<string, TextureImage>(StringComparer.Ordinal);
        int offset = LoadPortableCatalogueGeometry98(catalogue, directory, materials, meshes, images, out int count);
        foreach (var (key, asset) in LoadSplineAssets(catalogue, count, materials, directory, offset))
            if (!splines.TryAdd(key, asset))
                throw new InvalidDataException($"External spline would replace an existing catalogue key: {key}.");
        return images;

        void RequireMember(string name, int maxSize)
        {
            if (UserSessionSourceCoordinator93.HashFile(Path.Combine(directory, name), maxSize) !=
                members.GetProperty(name).GetString())
                throw new InvalidDataException($"External route spline catalogue member has changed: {name}.");
        }
    }
}
