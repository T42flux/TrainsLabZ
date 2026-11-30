using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text.Json;
using OpenTK.Mathematics;
using StbImageSharp;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

internal static class EnvironmentAssets97f11
{
    internal sealed record Source(string File, string Sha256);
    internal sealed record Sky(string Id, string Name, Source Normal, Source Storm, Source Night);
    internal sealed record Water(string Id, string Name, Source OpacityTexture,
        float[] Color, float[] Uv, float[] Scroll, float Opacity, float Period,
        float WorldSize, float Frequency, float PerlinSpeed, int Octaves,
        float NormalScale, float MaxHeight, Source? Animation)
    {
        internal Vector2 Scale => new(Uv[0], Uv[1]);
        internal Vector2 Velocity => new(Scroll[0], Scroll[1]);
    }
    internal sealed record Dial(Source Knob, Source Surround, Source Shine, Source Swatch,
        Source Notch, Source MarkOff, Source MarkOn);
    internal sealed record Catalogue(string Schema, Sky[] Skies, Water[] Waters, Dial? LightingDial);
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };
    private static readonly ConcurrentDictionary<string, Catalogue> Catalogues = new(StringComparer.Ordinal);

    internal static Catalogue Load(string assets)
        => Catalogues.GetOrAdd(Path.GetFullPath(assets), static root =>
        {
            var path = Path.Combine(root, "effects", "surveyor-environment", "catalog.json");
            var catalogue = JsonSerializer.Deserialize<Catalogue>(File.ReadAllBytes(path), Json)
                ?? throw new InvalidDataException("The original Surveyor environment catalogue is empty.");
            if (catalogue.Schema != "trainzlab-surveyor-environment/1" ||
                catalogue.Skies.Length == 0 || catalogue.Waters.Length == 0 ||
                catalogue.Skies.Select(s => s.Id).Distinct(StringComparer.Ordinal).Count() != catalogue.Skies.Length ||
                catalogue.Waters.Select(w => w.Id).Distinct(StringComparer.Ordinal).Count() != catalogue.Waters.Length)
                throw new InvalidDataException("Invalid original Surveyor environment catalogue.");
            return catalogue;
        });

    internal static string WaterReplacement(string? kuid) => kuid switch
    {
        "-1:8009" or "-1:110015" or "-1:101293" => "-1:6353",
        "-1:100671" => "-1:6354",
        null => "-1:6342",
        _ => kuid,
    };

    internal static string PathOf(string assets, Source source)
    {
        if (source.File.Split('/').Any(p => p is "" or "." or "..") ||
            source.File.Contains('\\') || Path.IsPathRooted(source.File))
            throw new InvalidDataException("Invalid original Surveyor environment resource path.");
        return Path.Combine(assets, "effects", "surveyor-environment", source.File);
    }

    internal static byte[] Read(string assets, Source source)
    {
        var data = File.ReadAllBytes(PathOf(assets, source));
        if (!Convert.ToHexString(SHA256.HashData(data)).Equals(source.Sha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Original Surveyor environment resource hash differs: " + source.File);
        return data;
    }

    internal static Texture Texture(string assets, Source source)
    {
        var decoded = ImageResult.FromMemory(Read(assets, source), ColorComponents.RedGreenBlueAlpha);
        return new Texture(new TextureImage
        {
            Path = PathOf(assets, source), Width = decoded.Width, Height = decoded.Height,
            HasAlpha = true, Rgba = decoded.Data,
        });
    }
}
