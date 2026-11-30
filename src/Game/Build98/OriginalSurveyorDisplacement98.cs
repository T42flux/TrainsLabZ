#if TRAINZLAB_SURVEYOR_90S1
using System.Security.Cryptography;
using System.Text.Json;
using StbImageSharp;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

internal sealed class OriginalSurveyorDisplacement98(string id, string texturePath, string sha256)
{
    private const int Side = 256;
    private byte[]? _pixels;
    internal string Id { get; } = id;
    internal string TexturePath { get; } = texturePath;

    private sealed record Entry(string Id, string Name, string File, string Sha256);
    private sealed record Catalogue(string Schema, Entry[] Maps);
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    internal static IEnumerable<SurveyorDisplacement96> Load(string assets)
    {
        string root = Path.Combine(assets, "effects", "surveyor-displacement");
        string manifest = Path.Combine(root, "catalog.json");
        if (!File.Exists(manifest)) return Array.Empty<SurveyorDisplacement96>();
        var catalogue = JsonSerializer.Deserialize<Catalogue>(File.ReadAllBytes(manifest), Json);
        if (catalogue?.Schema != "trainzlab-surveyor-displacement/1" || catalogue.Maps is not { Length: 14 })
            throw new InvalidDataException("Invalid original Surveyor displacement catalogue.");
        var maps = new List<SurveyorDisplacement96>(catalogue.Maps.Length);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in catalogue.Maps)
        {
            if (!ids.Add(entry.Id) || string.IsNullOrWhiteSpace(entry.Name) ||
                entry.File != Path.GetFileName(entry.File) || !entry.File.EndsWith(".png", StringComparison.Ordinal) ||
                entry.Sha256.Length != 64)
                throw new InvalidDataException("Invalid original Surveyor displacement entry.");
            maps.Add(new SurveyorDisplacement96
            {
                Name = entry.Name,
                Width = Side,
                Height = Side,
                Original98 = new(entry.Id, Path.Combine(root, entry.File), entry.Sha256)
            });
        }
        return maps;
    }

    internal byte[] ReadIntensity()
    {
        if (_pixels is not null) return _pixels;
        byte[] bytes = File.ReadAllBytes(TexturePath);
        if (!Convert.ToHexString(SHA256.HashData(bytes)).Equals(sha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Original Surveyor displacement texture hash differs: " + Id);
        var image = ImageResult.FromMemory(bytes, ColorComponents.Grey);
        if (image.Width != Side || image.Height != Side || image.Data.Length != Side * Side)
            throw new InvalidDataException("Original Surveyor displacement texture dimensions differ: " + Id);
        return _pixels = image.Data;
    }

    internal static float HeightAt(ReadOnlySpan<byte> pixels, float east, float north, float direction, float scale)
    {
        // ANG1 0x102c80–0x102d74. DROT has an authored four-step increment.
        // U and V are east and north fractions of the selected terrain rectangle.
        int step = ((int)MathF.Round(direction / 4f)) & 3;
        (float u, float v) = step switch
        {
            1 => (north, east),
            2 => (east, 1f - north),
            3 => (1f - north, 1f - east),
            _ => (1f - east, north)
        };
        int x = (int)(u * (Side - 1)), y = (int)(v * (Side - 1));
        // ANG1 0x102db0 averages RGB; these authenticated palettes use
        // identical components. DAPP supplies zero bias and absolute mode.
        return Math.Clamp(0f + (pixels[y * Side + x] - 128) * scale, -3000f, 3000f);
    }
}
#endif
