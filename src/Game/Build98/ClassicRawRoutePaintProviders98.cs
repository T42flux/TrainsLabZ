using System.Buffers.Binary;
using System.Text.Json;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

internal static partial class ClassicRawRouteNative98
{
    internal sealed record RoutePaint98(string Texture, byte[] Png, string Name, int? BaseMaterial, object? Source,
        string? MaterialName = null);
    private const string ClassicGridWire98 = "-25:1115:127";
    private const string ClassicGridStock98 = "-1:6270:127";
    private const string ClassicGridRgbaSha256 = "d54da73fe0a38fd09d1dc310eaf8807117505a0eb61d10a137c28a77b29d41a8";
    private const string LocalPaintPrefix = "addons/textures/";
    internal const string PaintManifest98 = "external-ground-catalogue/manifest.json";

    internal static IReadOnlyDictionary<string, byte[]> ProjectPaintProviders(string stock, NativePair pair, Terrain98 terrain,
        IReadOnlyDictionary<string, Dictionary<string, byte[]>> sources, CancellationToken cancellation)
    {
        var installed = InstalledPaint(stock);
        string Binding(string key) =>
            key == ClassicGridWire98 && !installed.ContainsKey(key) && !sources.ContainsKey(key) &&
            installed.TryGetValue(ClassicGridStock98, out var grid) && grid.BaseMaterial.HasValue
                ? ClassicGridStock98 : key;
        var missing = terrain.PaintResources.Keys.Where(key => !installed.ContainsKey(Binding(key)) && !sources.ContainsKey(key)).ToArray();
        if (missing.Length != 0)
            throw new InvalidDataException("Missing exact Classic paint providers: " + string.Join(", ", missing));
        var files = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        var bindings = new Dictionary<string, string>(StringComparer.Ordinal);
        var rows = new List<object>();
        var dimensions = new SortedSet<(int Width, int Height)>();
        foreach (string key in terrain.PaintResources.Keys)
        {
            cancellation.ThrowIfCancellationRequested();
            string binding = Binding(key);
            RoutePaint98 paint = installed.TryGetValue(binding, out var stockEntry)
                ? stockEntry with { Png = ReadRouteResource(stock, stockEntry.BaseMaterial is null
                    ? "catalog/surveyor-paint98/" + stockEntry.Texture["addons/".Length..]
                    : "catalog/" + stockEntry.Texture, 64 * 1024 * 1024) }
                : ClassicSourceGroundTextures98.ConvertRawRoutePaint98(key, sources[key], cancellation);
            string digest = NativeBytes.Hash(paint.Png);
            if (paint.BaseMaterial is null)
            {
                if (paint.Texture != LocalPaintPrefix + digest + ".png")
                    throw new InvalidDataException("A local Classic paint PNG differs from its declared digest: " + key);
                files.TryAdd("external-ground-catalogue/" + paint.Texture["addons/".Length..], paint.Png);
            }
            var size = ReadPaintDimensions(paint.Png);
            dimensions.Add(size);
            var image = new { texture = paint.Texture, dimensions = new[] { size.Width, size.Height }, bytes = paint.Png.Length, sha256 = digest };
            if (binding != key)
            {
                VerifyClassicGridPaint98(paint, size);
                rows.Add(new { wireKuid = key, bindingKuid = binding, bindingReason = "classic-grid-stock-fallback",
                    name = paint.MaterialName, diffuse = image, baseMaterialId = paint.BaseMaterial });
            }
            else
                rows.Add(paint.Source is null
                    ? new { wireKuid = key, bindingKuid = key, name = paint.Name, diffuse = image, baseMaterialId = paint.BaseMaterial }
                    : new { wireKuid = key, bindingKuid = key, name = paint.Name, diffuse = image, variants = new Dictionary<string, object>(),
                        selector = (object?)null, cdp = paint.Source, decodedTextures = new Dictionary<string, object> { [paint.Texture] = image } });
            bindings.Add(key, paint.Texture);
        }
        if (dimensions.Count > 2)
            throw new NotSupportedException("Classic route paint uses more than two supported image sizes.");
        var tile = ProjectPaintAtlas(pair.Ground, bindings, cancellation);
        string gnd = NativeBytes.Hash(pair.Route.Files["mapfile.gnd"]);
        files.Add(PaintManifest98, Compact(new
        {
            schema = "trainzlab-external-route-ground/1", routeKuid = pair.Route.Key.ToString(), sourceGndSha256 = gnd,
            sourceHashes = new Dictionary<string, string> { ["mapfile.gnd"] = gnd },
            vertexCount = checked(terrain.Boards.Length * BoardVertices),
            ground = new { file = "ground.bin", layersFile = "ground_layers.bin", palette = tile.Textures },
            sizes = dimensions.Select(size => new[] { size.Width, size.Height }).ToArray(), entries = rows,
            tileFiles = new Dictionary<string, object>
            {
                ["ground.bin"] = Pin(tile.Ground), ["ground_layers.bin"] = Pin(tile.Layers),
            }
        }));
        files.Add("external-ground-catalogue/ground.bin", tile.Ground);
        files.Add("external-ground-catalogue/ground_layers.bin", tile.Layers);
        return files;

        static object Pin(byte[] bytes) => new { bytes = bytes.Length, sha256 = NativeBytes.Hash(bytes) };
    }

    private static Dictionary<string, RoutePaint98> InstalledPaint(string stock)
    {
        using var route = JsonDocument.Parse(ReadRouteResource(stock, "maps/new-route/manifest.json", 1024 * 1024));
        using var materials = JsonDocument.Parse(ReadRouteResource(stock, "catalog/manifest.json", 32 * 1024 * 1024));
        using var supplemental = JsonDocument.Parse(ReadRouteResource(stock, "catalog/surveyor-paint98/manifest.json", 4 * 1024 * 1024));
        var rows = new Dictionary<string, RoutePaint98>(StringComparer.Ordinal);
        foreach (var row in route.RootElement.GetProperty("ground").GetProperty("availablePalette97f1").EnumerateArray())
        {
            string identity = Identity(row);
            int id = row.GetProperty("materialId").GetInt32();
            string texture = row.GetProperty("texture").GetString()!;
            var catalogue = materials.RootElement.GetProperty("materials");
            if ((uint)id >= (uint)catalogue.GetArrayLength() || catalogue[id].GetProperty("texture").GetString() != texture ||
                !texture.StartsWith("textures/tex_", StringComparison.Ordinal) || !texture.EndsWith(".png", StringComparison.Ordinal) ||
                !texture["textures/tex_".Length..^4].All(char.IsAsciiDigit))
                throw new InvalidDataException("Invalid exact installed Classic paint material: " + identity);
            // Resource metadata is cheap to enumerate. Only used images will
            // be read by the per-route provider, not every stock paint file.
            string? materialName = identity == ClassicGridStock98 &&
                catalogue[id].TryGetProperty("name", out var named) && named.ValueKind == JsonValueKind.String
                    ? named.GetString() : null;
            rows.Add(identity, new(texture, [], identity, id, null, materialName));
        }
        foreach (var row in supplemental.RootElement.GetProperty("entries").EnumerateArray())
            if (row.TryGetProperty("texture", out var value) && value.GetString() is { Length: > 0 } texture)
            {
                string identity = Identity(row);
                if (!texture.StartsWith(LocalPaintPrefix, StringComparison.Ordinal) || texture.Length != LocalPaintPrefix.Length + 68 ||
                    !texture.EndsWith(".png", StringComparison.Ordinal) ||
                    !texture[LocalPaintPrefix.Length..^4].All(digit => digit is >= 'a' and <= 'f' or >= '0' and <= '9'))
                    throw new InvalidDataException("Invalid exact supplemental Classic paint material: " + identity);
                rows.TryAdd(identity, new(texture, [], identity, null, null));
            }
        return rows;

        static string Identity(JsonElement row) =>
            new SurveyorNativeKuid(row.GetProperty("content").GetUInt32(), row.GetProperty("packed").GetUInt32()).ToString();
    }

    private static void VerifyClassicGridPaint98(RoutePaint98 paint, (int Width, int Height) size)
    {
        if (paint.MaterialName != "ground.6270_grid" || size != (128, 128))
            throw new InvalidDataException("Installed Classic Grid differs from the verified stock paint.");
        var rgba = StbImageSharp.ImageResult.FromMemory(paint.Png, StbImageSharp.ColorComponents.RedGreenBlueAlpha);
        if ((rgba.Width, rgba.Height) != size || NativeBytes.Hash(rgba.Data) != ClassicGridRgbaSha256)
            throw new InvalidDataException("Installed Classic Grid pixels differ from the verified stock paint.");
    }

    private static (int Width, int Height) ReadPaintDimensions(byte[] png)
    {
        if (png.Length < 33 || !png.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }) ||
            !png.AsSpan(12, 4).SequenceEqual("IHDR"u8))
            throw new InvalidDataException("A Classic paint texture is not a prepared PNG.");
        int width = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16, 4));
        int height = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20, 4));
        if (width is < 1 or > 4096 || height is < 1 or > 4096)
            throw new InvalidDataException("A Classic paint texture has an unsupported image extent.");
        return (width, height);
    }
}

public static partial class ClassicSourceGroundTextures98
{
    internal static ClassicRawRouteNative98.RoutePaint98 ConvertRawRoutePaint98(string expected,
        Dictionary<string, byte[]> input, CancellationToken cancellation)
    {
        var members = new Dictionary<string, byte[]>(input, StringComparer.OrdinalIgnoreCase);
        bool binary = members.TryGetValue("config.chump", out var config);
        if (binary == members.ContainsKey("config.txt") || !binary && !members.TryGetValue("config.txt", out config))
            throw new InvalidDataException("A Classic route paint provider must contain exactly one original config.");
        var parsed = binary ? BinaryConfig(config!) : TextConfig(config!);
        var key = OwnerKuid(parsed.GetValueOrDefault("kuid"), null);
        if (key.ToString() != expected || Dependencies(parsed, "kuid-table").Length != 0)
            throw new InvalidDataException("A Classic route paint provider has a different identity or requires further assets.");
        var package = ConvertOwner(members, key, null, cancellation);
        string descriptor = package.Names.Single(name => name.EndsWith("/asset.json", StringComparison.Ordinal));
        using var metadata = JsonDocument.Parse(package.OpenMember(descriptor)!);
        string texture = metadata.RootElement.GetProperty("materials")[0].GetProperty("texture").GetString()!;
        using var image = package.OpenMember(texture["addons/".Length..])!;
        using var png = new MemoryStream();
        image.CopyTo(png);
        string digest = NativeBytes.Hash(config!);
        return new(texture, png.ToArray(), metadata.RootElement.GetProperty("name").GetString()!, null,
            new { path = "paint-" + expected.Replace(':', '-'), sha256 = digest, configSha256 = digest });
    }
}
