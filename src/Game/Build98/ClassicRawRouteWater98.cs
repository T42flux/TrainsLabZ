using System.Text.Json;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

internal static partial class ClassicRawRouteNative98
{
    internal sealed record RawWater98(byte[] Source, byte[] Opacity, string SourceGndSha, int CellCount, string MaterialKuid);
    private sealed record WaterMaterial98(JsonElement Asset, JsonElement Settings, byte[] Opacity);
    private const string WaterSchema = "source-water/1";
    internal const string WaterOpacity98 = "water_opacity.png";

    internal static RawWater98 ProjectInstalledWater(string stock, NativePair pair, CancellationToken cancellation)
    {
        var raw = pair.Route.Files["mapfile.gnd"];
        int header = 8 + pair.Ground.Sections.Count * 20;
        int firstBoard = pair.Ground.Sections.Min(section => section.VertexOffset);
        uint head = NativeBytes.U32(raw, header);
        bool mobile = head == uint.MaxValue && NativeBytes.U32(raw, header + 4) == 1;
        int colorOffset = mobile ? header + 28 + pair.LightingWords.Length * 104 + 16 : firstBoard - 56;
        if (colorOffset < header || colorOffset + 24 > firstBoard)
            throw new InvalidDataException("Original Classic water header overlaps the terrain sections.");
        var key = new SurveyorNativeKuid(NativeBytes.U32(raw, colorOffset + 16), NativeBytes.U32(raw, colorOffset + 20));
        if (pair.Route.Water is { } declared && declared != key || !mobile && pair.Route.Water != key)
            throw new InvalidDataException("Classic map config and GND declare different water materials.");
        double[] color = Enumerable.Range(0, 4).Select(index => (double)NativeBytes.F32(raw, colorOffset + index * 4)).ToArray();
        if (color.Any(channel => !double.IsFinite(channel) || channel is < 0 or > 1))
            throw new InvalidDataException("Original Classic water color is invalid.");
        var cells = new List<object>();
        var seen = new HashSet<(int, int, int, int)>();
        foreach (var section in pair.Ground.Sections)
        {
            cancellation.ThrowIfCancellationRequested();
            foreach (var tile in pair.Ground.WaterAt(section.X, section.Y))
            {
                float height = BitConverter.UInt32BitsToSingle(tile.HeightBits);
                if (tile.X >= 36 || tile.Y >= 36 || !float.IsFinite(height) ||
                    !seen.Add((section.X, section.Y, tile.X, tile.Y)))
                    throw new InvalidDataException("Original Classic water has an invalid or repeated cell.");
                cells.Add(new { boardH = section.X, boardV = section.Y, h = tile.X, v = tile.Y, height = (double)height });
            }
        }
        var material = ReadInstalledWaterMaterial(stock, key, cancellation);
        string sourceSha = NativeBytes.Hash(raw);
        byte[] bank = Compact(new
        {
            schema = WaterSchema, sourceSha256 = sourceSha, gndVersion = raw[3], colorOffset, color,
            kuid = new long[] { key.User, key.Content, key.Version }, tileMetres = 20, boardMetres = 720,
            cellCount = cells.Count, cells, asset = material.Asset, settings = material.Settings, opacityFile = WaterOpacity98
        });
        return new(bank, material.Opacity, sourceSha, cells.Count, key.ToString());
    }

    private static WaterMaterial98 ReadInstalledWaterMaterial(string stock, SurveyorNativeKuid key, CancellationToken cancellation)
    {
        using var registry = JsonDocument.Parse(ReadRouteResource(stock, "manifest.json", 8 * 1024 * 1024));
        WaterMaterial98? material = null;
        foreach (var row in registry.RootElement.GetProperty("maps").EnumerateArray())
        {
            cancellation.ThrowIfCancellationRequested();
            string manifestName = row.GetProperty("path").GetString()!;
            using var manifest = JsonDocument.Parse(ReadRouteResource(stock, manifestName, 1024 * 1024));
            if (!manifest.RootElement.TryGetProperty("water", out var contract)) continue;
            string folder = manifestName[..(manifestName.LastIndexOf('/') + 1)];
            using var bank = JsonDocument.Parse(ReadRouteResource(stock, folder + contract.GetProperty("file").GetString(), 32 * 1024 * 1024));
            JsonElement document = bank.RootElement;
            if (!document.TryGetProperty("kuid", out var keys) || keys.GetArrayLength() != 3 ||
                keys[0].GetInt32() != key.User || keys[1].GetUInt32() != key.Content || keys[2].GetUInt32() != key.Version ||
                !document.TryGetProperty("asset", out var asset))
                continue;
            if (document.GetProperty("schema").GetString() != WaterSchema || contract.GetProperty("schema").GetString() != WaterSchema ||
                contract.GetProperty("sourceSha256").GetString() != document.GetProperty("sourceSha256").GetString() ||
                asset.GetProperty("configSha256").GetString() is not { Length: 64 } revision ||
                !revision.All(digit => digit is >= '0' and <= '9' or >= 'a' and <= 'f'))
                throw new InvalidDataException("Installed Classic water declaration has an invalid source seal: " + manifestName);
            var settings = document.GetProperty("settings");
            byte[] opacity = ReadRouteResource(stock, folder + document.GetProperty("opacityFile").GetString(), 16 * 1024 * 1024);
            // Validate the PNG extent here, then let the ordinary receiver
            // decode its existing material when the scene is resolved.
            if (opacity.Length < 33 || !opacity.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }) ||
                !opacity.AsSpan(12, 4).SequenceEqual("IHDR"u8) ||
                System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(opacity.AsSpan(16, 4)) != asset.GetProperty("width").GetInt32() ||
                System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(opacity.AsSpan(20, 4)) != asset.GetProperty("height").GetInt32())
                throw new InvalidDataException("Installed Classic water opacity differs from its declaration: " + manifestName);
            var candidate = new WaterMaterial98(asset.Clone(), settings.Clone(), opacity);
            if (material is not null &&
                (material.Asset.GetProperty("configSha256").GetString() != revision ||
                    !material.Opacity.AsSpan().SequenceEqual(opacity) ||
                    !System.Text.Json.Nodes.JsonNode.DeepEquals(System.Text.Json.Nodes.JsonNode.Parse(material.Settings.GetRawText()),
                        System.Text.Json.Nodes.JsonNode.Parse(candidate.Settings.GetRawText()))))
                throw new InvalidDataException("Conflicting installed Classic water materials for " + key);
            material ??= candidate;
        }
        return material ?? throw new InvalidDataException("Missing exact installed Classic water material " + key);
    }

    private static byte[] ReadRouteResource(string root, string relative, int limit)
    {
        if (relative.Split('/').Any(part => part is "" or "." or ".." || part.Contains(':') || part.Contains('\\') ||
                part.EndsWith(' ') || part.EndsWith('.') || part.Any(char.IsControl)))
            throw new InvalidDataException("Invalid installed Classic route resource " + relative);
        string source = Path.Combine(root, relative);
        UserSessionRegistry93.NoLinks(source);
        using var stream = File.OpenRead(source);
        if (stream.Length is < 1 || stream.Length > limit)
            throw new InvalidDataException("Installed Classic route resource exceeds its bounds " + relative);
        var bytes = new byte[(int)stream.Length];
        stream.ReadExactly(bytes);
        return bytes;
    }
}
