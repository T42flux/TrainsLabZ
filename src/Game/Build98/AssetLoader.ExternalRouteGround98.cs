using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Engine;

namespace TrainzLab.Assets;

public static partial class AssetLoader
{
    private static GroundData? LoadExternalRouteGround98(string directory, JsonElement map,
        int terrainVertices, List<MaterialData> materials, Dictionary<string, TextureImage> textures)
    {
        if (!map.TryGetProperty("externalGroundCatalogue98", out var declaration))
            return null;

        string manifestPath = Path.Combine(directory, "manifest.json");
        UserSessionRegistry93.NoLinks(manifestPath);
        using var stream = File.OpenRead(manifestPath);
        if (stream.Length is < 1 or > 512 * 1024)
            throw new InvalidDataException("External ground manifest exceeds its permitted size.");
        var bytes = new byte[checked((int)stream.Length)];
        stream.ReadExactly(bytes);
        if (Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant() != declaration.GetProperty("manifestSha256").GetString())
            throw new InvalidDataException("External ground manifest fingerprint differs.");

        using var document = JsonDocument.Parse(bytes);
        var root = document.RootElement;
        var sourceRoute = map.GetProperty("sourceRoute");
        string? route = sourceRoute.ValueKind == JsonValueKind.Object
            ? sourceRoute.GetProperty("kuid").GetString() : sourceRoute.GetString();
        if (root.GetProperty("schema").GetString() != "trainzlab-external-route-ground/1" ||
            root.GetProperty("routeKuid").GetString() != route ||
            root.GetProperty("sourceGndSha256").GetString() != declaration.GetProperty("sourceGndSha256").GetString() ||
            root.GetProperty("vertexCount").GetInt32() != terrainVertices)
            throw new InvalidDataException("External paint belongs to another route, ground source or terrain mesh.");

        var ground = root.GetProperty("ground");
        if (map.TryGetProperty("ground", out _) ||
            ground.GetProperty("file").GetString() != "ground.bin" ||
            ground.GetProperty("layersFile").GetString() != "ground_layers.bin")
            throw new InvalidDataException("External route paint has a conflicting legacy ground or member path.");
        var tileFiles = root.GetProperty("tileFiles");
        RequireTile("ground.bin", 32 * 1024 * 1024);
        RequireTile("ground_layers.bin", 64 * 1024 * 1024);

        var palette = ground.GetProperty("palette").EnumerateArray().ToArray();
        var entries = root.GetProperty("entries").EnumerateArray().ToArray();
        if (palette.Length != entries.Length || entries.Length is < 1 or > 250)
            throw new InvalidDataException("External ground palette does not match its resource bindings.");

        var seenWires = new HashSet<string>(StringComparer.Ordinal);
        var indicesByPath = new Dictionary<string, int>(StringComparer.Ordinal);
        var pendingMaterials = new List<MaterialData>();
        var pendingTextures = new Dictionary<string, (int Width, int Height, string Digest)>(StringComparer.Ordinal);
        var paletteMaterials = new int[entries.Length];
        for (int i = 0; i < entries.Length; i++)
        {
            var entry = entries[i];
            string wire = entry.GetProperty("wireKuid").GetString()!;
            string? binding = entry.TryGetProperty("bindingKuid", out var bound) && bound.ValueKind == JsonValueKind.String
                ? bound.GetString() : null;
            bool gridFallback = wire == "-25:1115:127" && binding == "-1:6270:127";
            bool hasReason = entry.TryGetProperty("bindingReason", out var reason);
            if (gridFallback != hasReason || (hasReason &&
                (reason.ValueKind != JsonValueKind.String || reason.GetString() != "classic-grid-stock-fallback")))
                throw new InvalidDataException("Invalid Classic Grid paint binding reason.");
            var image = entry.GetProperty("diffuse");
            string texture = image.GetProperty("texture").GetString()!;
            string digest = image.GetProperty("sha256").GetString()!;
            int[] dimensions = image.GetProperty("dimensions").EnumerateArray().Select(value => value.GetInt32()).ToArray();
            int maxBytes = image.GetProperty("bytes").GetInt32();
            if (!seenWires.Add(wire) || wire.Length is < 5 or > 32 ||
                texture != palette[i].GetString() || dimensions.Length != 2 ||
                dimensions.Any(value => value is < 1 or > 4096) || maxBytes is < 1 or > 64 * 1024 * 1024)
                throw new InvalidDataException("Malformed external route paint entry.");

            if (entry.TryGetProperty("baseMaterialId", out var baseId) && baseId.ValueKind == JsonValueKind.Number)
            {
                int material = baseId.GetInt32();
                if ((uint)material >= (uint)materials.Count || materials[material].Texture != texture ||
                    (gridFallback && materials[material].Name != "ground.6270_grid") ||
                    !textures.TryGetValue(texture, out var installed) ||
                    installed.SourcePngSha256922 != digest ||
                    installed.Width != dimensions[0] || installed.Height != dimensions[1])
                    throw new InvalidDataException($"External paint's installed material differs: {wire}.");
                paletteMaterials[i] = material;
                continue;
            }

            if (gridFallback)
                throw new InvalidDataException("Classic Grid fallback requires the installed stock material.");
            const string texturePrefix = "addons/textures/";
            if (!LocalTexturePath98(texture) ||
                texture != texturePrefix + digest + ".png" || digest.Length != 64 ||
                digest.Any(c => c is not (>= '0' and <= '9') and not (>= 'a' and <= 'f')))
                throw new InvalidDataException("Unsupported external paint PNG path.");
            var descriptor = (dimensions[0], dimensions[1], digest);
            if (!indicesByPath.TryGetValue(texture, out int index))
            {
                index = checked(materials.Count + pendingMaterials.Count);
                indicesByPath.Add(texture, index);
                pendingTextures.Add(texture, descriptor);
                pendingMaterials.Add(new MaterialData { Id = index, Name = entry.GetProperty("name").GetString()!, Texture = texture });
                string path = Path.Combine(directory, texture["addons/".Length..]);
                if (UserSessionSourceCoordinator93.HashFile(path, maxBytes) != digest)
                    throw new InvalidDataException($"External paint's diffuse image differs: {wire}.");
            }
            else if (pendingTextures[texture] != descriptor)
                throw new InvalidDataException("External paint assigns different descriptors to one image.");
            paletteMaterials[i] = index;
        }

        var merged = new Dictionary<string, TextureImage>(textures, StringComparer.Ordinal);
        foreach (var (path, image) in LoadTextures(directory, pendingMaterials, "addons/"))
        {
            var expected = pendingTextures[path];
            if (image.Width != expected.Width || image.Height != expected.Height || image.SourcePngSha256922 != expected.Digest)
                throw new InvalidDataException("External paint image admission differs from its descriptor.");
            if (!merged.TryAdd(path, image) && merged[path].SourcePngSha256922 != expected.Digest)
                throw new InvalidDataException("External paint image conflicts with an installed path.");
        }
        var prepared = LoadGround(directory, ground, terrainVertices, merged, deferLayers97f11: true,
            externalPaletteMaterials98: paletteMaterials);
        if (prepared.Palette.Select(path => (merged[path].Width, merged[path].Height)).Distinct().Count() > 2)
            throw new InvalidDataException("External paint requires more than two texture sizes.");
        materials.AddRange(pendingMaterials);
        foreach (var (path, image) in merged)
            textures.TryAdd(path, image);
        return prepared;

        void RequireTile(string name, int limit)
        {
            var source = tileFiles.GetProperty(name);
            string file = Path.Combine(directory, name);
            int size = source.GetProperty("bytes").GetInt32();
            if (size is < 1 || size > limit ||
                UserSessionSourceCoordinator93.HashFile(file, size) != source.GetProperty("sha256").GetString())
                throw new InvalidDataException($"External paint bank differs: {name}.");
        }
    }
}
